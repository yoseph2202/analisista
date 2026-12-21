using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Analisista.Core.Soporte;

/// <summary>Opciones para generar un ticket. Lo que no se fija, lo decide la semilla.</summary>
public sealed class OpcionesTicket
{
    public string? Equipo;              // red, impresora, pc
    public string? Lugar;               // lugar físico (impresora_datos...)
    public List<string>? Fallas;        // fallas exactas (pruebas y tutoriales)
    public int DificultadMax = 3;
    public double ProbDoble = 0.25;     // probabilidad de dos fallas simultáneas
    public IReadOnlyCollection<string> LugaresOcupados = Array.Empty<string>();
    /// <summary>Áreas ya conocidas por el jugador: habilitan los equipos que tienen "area" en el catálogo.</summary>
    public IReadOnlyCollection<string> Areas = Array.Empty<string>();
    public int Dia = 1;
    public double Minuto;
    public int Numero = 1;
}

/// <summary>Efectos del árbol de habilidades (Fase 8) sobre el motor. Por defecto no cambian nada.</summary>
public sealed class Modificadores
{
    /// <summary>Multiplica el tiempo objetivo de los tickets nuevos.</summary>
    public double Plazo = 1;
    /// <summary>Multiplica la demora de los pedidos de repuestos.</summary>
    public double DemoraPedidos = 1;
    /// <summary>Si es 0 o más, un repuesto se pide solo cuando su stock llega a ese número (-1 = nunca).</summary>
    public int Reponer = -1;
    public static readonly Modificadores Ninguno = new();
}

public sealed record ResultadoAccion(bool Ok, string Mensaje, string? Advertencia = null, bool FaltaRepuesto = false);
public sealed record Verificacion(bool Funciona, List<string> Problemas, List<string> FallasResueltas, List<string> FallasPendientes);
public sealed record ResultadoCierre(bool Cerrado, bool Funciona, string Mensaje, int Xp, int Puntos);

/// <summary>
/// Motor procedural de incidentes (Fase 7.3). Genera tickets a partir del catálogo con una semilla reproducible,
/// aplica las acciones del jugador sobre el estado simulado del equipo, verifica con el simulador si de verdad
/// funciona y cierra el ticket (o lo deja para reabrirse si quedó a medias).
/// </summary>
public sealed class MotorIncidentes
{
    public Catalogo Cat { get; }
    readonly Dictionary<string, ISimulador> _sims;

    /// <summary>Efectos de las habilidades del jugador; el juego lo conecta con la partida.</summary>
    public Func<Modificadores> Mods { get; set; } = () => Modificadores.Ninguno;

    public MotorIncidentes(Catalogo cat)
    {
        Cat = cat;
        _sims = new ISimulador[] { new SimRed(), new SimImpresora(), new SimPc(), new SimSeguridad(), new SimCodigo(), new SimServidor(), new SimSO() }.ToDictionary(s => s.Tipo);
        foreach (var k in cat.Equipos.Keys)
            if (!_sims.ContainsKey(k)) throw new FormatException($"No hay simulador para el equipo «{k}»");
    }

    public ISimulador Sim(string equipo) => _sims[equipo];

    // ---------- generación ----------

    public static int SemillaDe(int partida, int numero) => unchecked(partida * 7919 + numero * 104729 + 17) & 0x7fffffff;

    /// <summary>Lugares físicos donde puede atenderse un tipo de equipo.</summary>
    public IEnumerable<string> LugaresDe(string equipo) =>
        equipo == "impresora" ? Cat.Impresoras.Select(i => i.Lugar) : new[] { Cat.Equipos[equipo].Lugar ?? equipo };

    /// <summary>Crea un ticket nuevo. Devuelve null si no hay un equipo libre para el tipo pedido.</summary>
    public Ticket? Generar(int semilla, OpcionesTicket op)
    {
        var rnd = new Random(semilla);
        T Uno<T>(IList<T> l) => l[rnd.Next(l.Count)];

        // 1. tipo de equipo y lugar físico libre
        var tipos = op.Equipo is not null ? new List<string> { op.Equipo }
            : Cat.Equipos.Where(x => x.Value.Area is null || op.Areas.Contains(x.Value.Area)).Select(x => x.Key).OrderBy(k => k).ToList();
        tipos = tipos.Where(t => LugaresDe(t).Any(l => !op.LugaresOcupados.Contains(l) || op.Lugar == l)).ToList();
        if (op.Fallas is { Count: > 0 }) tipos = new List<string> { Cat.Falla(op.Fallas[0]).Equipo };
        if (tipos.Count == 0) return null;
        var tipo = Uno(tipos);
        var def = Cat.Equipos[tipo];
        var lugar = op.Lugar ?? Uno(LugaresDe(tipo).Where(l => !op.LugaresOcupados.Contains(l)).DefaultIfEmpty(LugaresDe(tipo).First()).ToList());

        // 2. estado sano con variantes elegidas por la semilla
        var e = new EstadoEquipo();
        foreach (var (k, opciones) in def.Variantes.OrderBy(v => v.Key)) e["var." + k] = Uno(opciones);
        foreach (var (k, v) in def.Estado) e[k] = e.Sustituir(v);
        var sim = _sims[tipo];
        sim.Preparar(e);

        // 3. fallas (una o dos, compatibles)
        var elegidas = new List<FallaDef>();
        if (op.Fallas is { Count: > 0 }) elegidas.AddRange(op.Fallas.Select(Cat.Falla));
        else
        {
            var posibles = Cat.Fallas.Where(f => f.Equipo == tipo && f.Dificultad <= op.DificultadMax && e.CumpleTodo(f.Requiere, sim)).ToList();
            if (posibles.Count == 0) return null;
            elegidas.Add(Uno(posibles));
            if (rnd.NextDouble() < op.ProbDoble)
            {
                var claves = elegidas[0].Aplicar.Keys.ToHashSet();
                var compatibles = posibles.Where(f => f.Grupo != elegidas[0].Grupo && !f.Aplicar.Keys.Any(claves.Contains) && f.Dificultad + elegidas[0].Dificultad <= op.DificultadMax + 2).ToList();
                if (compatibles.Count > 0) elegidas.Add(Uno(compatibles));
            }
        }
        foreach (var f in elegidas) Aplicar(f, e, rnd);
        sim.Preparar(e);

        // 4. quién lo pide, prioridad, plazo y recompensa
        var empleados = Cat.Empleados;
        if (tipo == "impresora" && Cat.Impresoras.FirstOrDefault(i => i.Lugar == lugar) is { } imp)
        {
            var delArea = empleados.Where(x => x.Departamento == imp.Departamento).ToList();
            if (delArea.Count > 0) empleados = delArea;
        }
        var quien = Uno(empleados);
        if (tipo == "seguridad") e["usr.nombre"] = SimSeguridad.UsuarioDe(quien.Nombre);
        var severidad = elegidas.Max(f => f.Severidad) + (elegidas.Any(f => f.Alcance == "area") ? 1 : 0) + (quien.Departamento == "Gerencia" ? 1 : 0) + (elegidas.Count > 1 ? 1 : 0);
        var prioridad = severidad switch { <= 1 => "baja", 2 => "media", 3 => "alta", _ => "critica" };
        var sintomas = Uno(elegidas[0].Sintomas);
        if (elegidas.Count > 1) sintomas += " Además: " + char.ToLower(Uno(elegidas[1].Sintomas)[0]) + Uno(elegidas[1].Sintomas)[1..];
        var t = new Ticket
        {
            Id = $"HD-{op.Numero:0000}",
            Solicitante = quien.Nombre, Departamento = quien.Departamento, Puesto = quien.Ubicacion,
            Lugar = lugar, Equipo = tipo, Especialidad = def.Especialidad,
            EquipoNombre = tipo switch
            {
                "impresora" => Cat.Impresoras.FirstOrDefault(i => i.Lugar == lugar)?.Nombre ?? def.Nombre,
                "pc" => $"{def.Nombre} {e["pc.nombre"]}",
                "seguridad" => $"Cuenta {e["usr.nombre"]} · {e["pc.nombre"]} (consola del SOC)",
                "codigo" => $"{SimCodigo.Archivo} (Python + SQLite)",
                "servidor" => $"Servidor Linux {SimServidor.Host}",
                "so" => $"Sistema de {e["pc.nombre"]} (asistencia remota)",
                _ => $"Red de oficina · {e["pc.nombre"]}",
            },
            Ubicacion = tipo == "impresora" ? Cat.Impresoras.FirstOrDefault(i => i.Lugar == lugar)?.Ubicacion ?? "" : def.Ubicacion ?? "",
            Sintomas = sintomas, Prioridad = prioridad, ObjetivoMin = (int)Math.Round((Cat.Prioridades.GetValueOrDefault(prioridad)?.ObjetivoMin ?? 120) * Math.Max(1, Mods().Plazo)),
            Fallas = elegidas.Select(f => f.Id).ToList(), Dispositivo = e, Semilla = semilla, CreadoDia = op.Dia, CreadoMin = op.Minuto,
            Recompensa = new RecompensaDef { Xp = elegidas.Sum(f => f.Recompensa.Xp), Puntos = elegidas.Sum(f => f.Recompensa.Puntos) },
        };
        t.Anotar(op.Dia, op.Minuto, "sistema", $"Ticket creado por {quien.Nombre} ({quien.Departamento}).");
        return t;
    }

    /// <summary>Aplica una falla al estado: listas = elegir un valor; {variable} se reemplaza.</summary>
    void Aplicar(FallaDef f, EstadoEquipo e, Random rnd)
    {
        foreach (var (k, v) in f.Aplicar)
        {
            var valor = v.ValueKind == JsonValueKind.Array ? v[rnd.Next(v.GetArrayLength())].GetString() ?? "" : v.GetString() ?? "";
            e[k] = e.Sustituir(valor);
        }
    }

    // ---------- acciones del jugador ----------

    public IEnumerable<AccionDef> Acciones(string equipo) => Cat.Acciones.Where(a => a.Equipo == equipo);

    /// <summary>Nombre legible de una acción con sus parámetros (para el historial y los botones).</summary>
    public string Describir(AccionDef a, EstadoEquipo e, IReadOnlyDictionary<string, string>? p = null) => e.Sustituir(a.Nombre, p);

    /// <summary>
    /// El jugador hace una acción sobre el equipo del ticket. Cambia el estado simulado, gasta repuestos, anota el
    /// historial y mueve el ticket (asignado → en reparación, o escalado).
    /// </summary>
    public ResultadoAccion Ejecutar(Ticket t, string accionId, IReadOnlyDictionary<string, string>? parametros, DatosSoporte? s, int dia, double minuto)
    {
        var a = Cat.Accion(accionId);
        if (a.Equipo != t.Equipo) return new(false, "Esa acción no corresponde a este equipo.");
        if (t.Estado == EstadoTicket.Resuelto) return new(false, "El ticket ya está resuelto.");
        var e = t.Dispositivo;
        var sim = _sims[t.Equipo];
        var p = new Dictionary<string, string>();
        foreach (var (k, v) in parametros ?? new Dictionary<string, string>()) p[k] = e.Sustituir(v.Trim());

        // parámetros válidos
        foreach (var nombre in a.Parametros.Keys)
        {
            if (!p.TryGetValue(nombre, out var valor) || valor == "") return new(false, $"Falta indicar «{nombre}».");
            var ops = a.Opciones(nombre);
            if (ops is not null && !ops.Contains(valor)) return new(false, $"«{valor}» no es una opción válida.");
            switch (a.TipoLibre(nombre))
            {
                case "ip" when !Ip.Valida(valor): return new(false, $"«{valor}» no es una dirección IP válida (ejemplo: 192.168.1.20).");
                case "ip": p[nombre] = Ip.Normal(valor); break;
                case "numero" when !int.TryParse(valor, out _): return new(false, $"«{valor}» no es un número.");
            }
        }
        if (a.Parametros.ContainsKey("mascara") && !Ip.MascaraValida(p["mascara"])) return new(false, $"«{p["mascara"]}» no es una máscara válida (ejemplo: 255.255.255.0).");

        // requisitos (puertas abiertas, tapa abierta...)
        foreach (var (k, cond) in a.Requiere)
            if (!e.Cumple(k, cond, sim)) return new(false, Falta(k, cond, e));

        // repuesto
        if (a.Consume is not null && s is not null && s.Stock(a.Consume) <= 0)
            return new(false, $"No queda «{Cat.Repuestos.GetValueOrDefault(a.Consume)?.Nombre ?? a.Consume}» en el almacén. Pídelo desde el Help Desk.", null, true);

        if (t.Estado == EstadoTicket.Nuevo) t.Cambiar(EstadoTicket.Asignado, dia, minuto, "lo tomaste tú");
        var advertencia = a.AdvertirSi.Count > 0 && e.CumpleTodo(a.AdvertirSi, sim)
            ? "¡Cuidado! Trabajaste dentro de la computadora con el cable de corriente puesto. Desenchúfala siempre antes de tocar una pieza."
            : null;

        var antes = e.Copia();
        foreach (var (k, v) in a.Efectos) e[k] = e.Sustituir(v, p);
        var msg = a.Especial is null ? "" : sim.Especial(a.Especial, e, p);
        sim.Despues(e);
        if (a.Consume is not null && s is not null) s.Inventario[a.Consume] = s.Stock(a.Consume) - 1;
        var nombreAccion = Describir(a, antes, p);
        if (msg == "") msg = "Hecho: " + char.ToLower(nombreAccion[0]) + nombreAccion[1..] + ".";

        if (a.Diagnostico) t.Diagnosticos++;
        else
        {
            t.Acciones++;
            var cambio = !antes.V.OrderBy(x => x.Key).SequenceEqual(e.V.OrderBy(x => x.Key));
            // reparación que no tocó ninguna causa (por ejemplo cambiar una pieza sana): se cuenta, no se castiga
            if (a.Consume is not null && !t.Fallas.Any(f => ToqueLaCausa(Cat.Falla(f), antes, e))) t.Incorrectas++;
            if (t.Estado is EstadoTicket.Asignado or EstadoTicket.EnDiagnostico or EstadoTicket.Reabierto or EstadoTicket.Pendiente && cambio)
                t.Cambiar(EstadoTicket.EnReparacion, dia, minuto);
        }
        t.Anotar(dia, minuto, a.Diagnostico ? "diagnostico" : "accion", nombreAccion + (msg.StartsWith("Hecho") ? "" : " → " + msg));
        if (advertencia is not null) t.Anotar(dia, minuto, "advertencia", advertencia);

        if (a.Especial == "escalar")
        {
            t.Cambiar(EstadoTicket.Escalado, dia, minuto, "reportado al proveedor");
            var (d2, m2) = Jornada.Sumar(dia, minuto, a.EsperaMin);
            t.Esperas.Add(new Espera { Dia = d2, Minuto = m2, Tipo = "escalado", Efectos = new Dictionary<string, string>(a.EfectosAlVolver), Texto = "El proveedor avisa que resolvió la avería en la zona." });
        }
        return new(true, msg, advertencia);
    }

    static bool ToqueLaCausa(FallaDef f, EstadoEquipo antes, EstadoEquipo despues) =>
        f.Aplicar.Keys.Concat(f.ResueltoSi.Keys).Any(k => antes[k] != despues[k]);

    static string Falta(string clave, string cond, EstadoEquipo e) => (clave, cond) switch
    {
        ("imp.puerta", "abierta") => "Primero abre la puerta delantera.",
        ("imp.bandeja", "abierta") => "Primero saca la bandeja de papel.",
        ("imp.toner.estado", "ausente") => "Primero saca el cartucho que está puesto.",
        ("imp.toner.estado", "!ausente") => "No hay ningún cartucho puesto.",
        ("imp.toner.estado", "sello") => "Este cartucho no tiene cinta de sellado.",
        ("imp.toner.guardado", "!") => "No tienes ningún cartucho en la mano.",
        ("pc.tapa", "abierta") => "Primero quita la tapa lateral.",
        ("pc.disipador", "puesto") => "El disipador ya está quitado.",
        ("pc.disipador", "quitado") => "Primero quita el disipador.",
        ("@pc_bios", _) => "No se puede entrar a la BIOS: la computadora no llega a dar imagen.",
        ("pc.spooler", "iniciado") => "El servicio de cola de impresión está detenido.",
        ("pc.disco", "!danado") => "El disco está muerto: no se puede clonar.",
        ("correo.estado", "bandeja") => "Ese correo ya no está en las bandejas.",
        ("so.svc.update", "detenido") => "Primero detén el servicio de actualizaciones: con el servicio corriendo, la caché está en uso.",
        ("usr.cuenta", "bloqueada") => "La cuenta no está bloqueada.",
        _ => "Todavía no se puede hacer eso.",
    };

    /// <summary>Usar una herramienta de diagnóstico (ping, panel, POST...). Solo observa: se anota en el historial.</summary>
    public void AnotarDiagnostico(Ticket t, string que, int dia, double minuto)
    {
        if (t.Estado == EstadoTicket.Resuelto) return;
        if (t.Estado == EstadoTicket.Nuevo) t.Cambiar(EstadoTicket.Asignado, dia, minuto, "lo tomaste tú");
        if (t.Estado is EstadoTicket.Asignado or EstadoTicket.Reabierto) t.Cambiar(EstadoTicket.EnDiagnostico, dia, minuto);
        t.Diagnosticos++;
        // no repetir la misma línea seguida (por ejemplo, varios ping iguales)
        if (t.Historial.LastOrDefault() is { Tipo: "diagnostico" } u && u.Texto == que) return;
        t.Anotar(dia, minuto, "diagnostico", que);
    }

    // ---------- verificar y cerrar ----------

    public Verificacion Verificar(Ticket t)
    {
        var sim = _sims[t.Equipo];
        var problemas = sim.Problemas(t.Dispositivo);
        var resueltas = new List<string>();
        var pendientes = new List<string>();
        foreach (var id in t.Fallas)
            (t.Dispositivo.CumpleTodo(Cat.Falla(id).ResueltoSi, sim) ? resueltas : pendientes).Add(id);
        return new(problemas.Count == 0, problemas, resueltas, pendientes);
    }

    /// <summary>
    /// Cerrar el ticket. Si el equipo funciona: se resuelve y da recompensa. Si no: en modo aprendizaje se explica
    /// qué falta y el ticket sigue abierto; en modo normal se cierra igual, pero quien lo pidió lo reabrirá.
    /// </summary>
    public ResultadoCierre Cerrar(Ticket t, DatosSoporte s, int dia, double minuto, bool forzar = false)
    {
        if (t.Estado == EstadoTicket.Resuelto) return new(false, true, "El ticket ya estaba resuelto.", 0, 0);
        var v = Verificar(t);
        t.Diagnostico = Informe(t, v);
        if (!v.Funciona && s.Aprendizaje && !forzar)
            return new(false, false, "Todavía no funciona: " + v.Problemas[0] + (v.FallasResueltas.Count > 0 ? " (Ya arreglaste una parte: vas bien.)" : ""), 0, 0);
        if (t.Estado == EstadoTicket.Nuevo) t.Cambiar(EstadoTicket.Asignado, dia, minuto);
        t.Cambiar(EstadoTicket.Resuelto, dia, minuto, v.Funciona ? "el equipo funciona" : "cerrado sin comprobar que funcione");
        t.ResueltoMin = t.Transcurrido(dia, minuto);
        if (!v.Funciona)
        {
            var (d2, m2) = Jornada.Sumar(dia, minuto, 12 + t.Semilla % 10);
            t.Esperas.Add(new Espera { Dia = d2, Minuto = m2, Tipo = "reapertura", Texto = $"{t.Solicitante}: «Sigue fallando. {v.Problemas[0]}»" });
            return new(true, false, "Cerraste el ticket, pero el equipo todavía falla. Es probable que lo reabran.", 0, 0);
        }
        t.Cerrado = true;
        var aTiempo = s.Aprendizaje || t.Transcurrido(dia, minuto) <= t.ObjetivoMin;
        var xp = t.Recompensa.Xp;
        var puntos = t.Recompensa.Puntos;
        if (!s.Aprendizaje && aTiempo) { xp += xp / 4; puntos += puntos / 4; }   // bono por cumplir el plazo
        if (t.Reaperturas > 0) { xp = xp * 3 / 4; puntos = puntos * 3 / 4; }   // sin castigo fuerte: solo se gana un poco menos
        t.GanadoXp = xp;
        t.GanadoPuntos = puntos;
        s.Xp[t.Especialidad] = s.Xp.GetValueOrDefault(t.Especialidad) + xp;
        s.Puntos += puntos;
        s.Reputacion[t.Departamento] = Math.Min(100, s.Rep(t.Departamento) + (aTiempo ? 3 : 1));
        t.Anotar(dia, minuto, "sistema", $"Resuelto. +{xp} XP de {Cat.Especialidades.GetValueOrDefault(t.Especialidad, t.Especialidad)}, +{puntos} puntos.");
        return new(true, true, aTiempo ? "¡Resuelto! El equipo funciona." : "Resuelto, aunque fuera del plazo objetivo.", xp, puntos);
    }

    /// <summary>Resultado del diagnóstico que queda en el ticket.</summary>
    public string Informe(Ticket t, Verificacion v)
    {
        var l = new List<string>();
        foreach (var id in t.Fallas)
        {
            var f = Cat.Falla(id);
            l.Add((v.FallasResueltas.Contains(id) ? "✔ " : "✘ ") + f.Titulo + ": " + f.Causa);
        }
        if (!v.Funciona) l.Add("Pendiente: " + string.Join(" ", v.Problemas));
        if (t.Incorrectas > 0) l.Add($"Piezas cambiadas sin necesidad: {t.Incorrectas}.");
        return string.Join("\n", l);
    }

    /// <summary>Pide un repuesto. Si es para un ticket, el ticket queda pendiente hasta que llegue.</summary>
    public Pedido Pedir(DatosSoporte s, string item, int dia, double minuto, Ticket? t = null)
    {
        var demora = Cat.Repuestos.GetValueOrDefault(item)?.DemoraMin ?? 30;
        if (s.Aprendizaje) demora = Math.Max(5, demora / 3);
        var f = Mods().DemoraPedidos;
        if (f < 1) demora = Math.Max(3, (int)Math.Round(demora * Math.Max(0.1, f)));
        var (d2, m2) = Jornada.Sumar(dia, minuto, demora);
        var p = new Pedido { Item = item, LlegaDia = d2, LlegaMin = m2, Ticket = t?.Id };
        s.Pedidos.Add(p);
        if (t is not null && t.Abierto)
        {
            t.Cambiar(EstadoTicket.Pendiente, dia, minuto, $"esperando {Cat.Repuestos.GetValueOrDefault(item)?.Nombre ?? item}");
            t.Anotar(dia, minuto, "nota", $"Pediste {Cat.Repuestos.GetValueOrDefault(item)?.Nombre ?? item}. Llega en unos {demora} minutos.");
        }
        return p;
    }

    /// <summary>Para pruebas: aplica la solución de referencia de cada falla. Devuelve los mensajes de error, si hubo.</summary>
    public List<string> ResolverConReferencia(Ticket t, DatosSoporte? s = null)
    {
        // Con dos fallas el orden importa (por ejemplo, a la BIOS no se entra sin imagen): se repite lo que no se
        // pudo hacer después de arreglar lo demás, como haría una persona.
        var errores = new List<string>();
        var faltan = t.Fallas.ToList();
        for (var vuelta = 0; vuelta < 3 && faltan.Count > 0; vuelta++)
        {
            errores.Clear();
            var siguen = new List<string>();
            foreach (var id in faltan)
                if (!AplicarSolucion(t, id, s, errores)) siguen.Add(id);
            faltan = siguen;
        }
        // un paso puede "funcionar" pero no servir por otra falla (renovar la IP con el router colgado): se repite
        if (errores.Count == 0 && t.Fallas.Count > 1 && !Verificar(t).Funciona)
            foreach (var id in t.Fallas) AplicarSolucion(t, id, s, errores);
        return errores;
    }

    bool AplicarSolucion(Ticket t, string id, DatosSoporte? s, List<string> errores)
    {
        var ok = true;
            foreach (var paso in Cat.Falla(id).Solucion)
            {
                var r = Ejecutar(t, paso.Accion, paso.Parametros, s, t.CreadoDia, t.CreadoMin);
                if (!r.Ok) { errores.Add($"{id}/{paso.Accion}: {r.Mensaje}"); ok = false; }
                // lo escalado se resuelve de inmediato en la prueba (no hay que esperar al proveedor)
                foreach (var esp in t.Esperas.Where(x => x.Tipo == "escalado").ToList())
                {
                    foreach (var (k, v) in esp.Efectos) t.Dispositivo[k] = v;
                    t.Esperas.Remove(esp);
                    t.Cambiar(EstadoTicket.EnReparacion, t.CreadoDia, t.CreadoMin, "el proveedor resolvió");
                }
            }
        return ok;
    }
}
