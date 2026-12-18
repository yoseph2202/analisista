using System.Collections.Generic;
using System.Linq;
using Analisista.Core;
using Analisista.Core.Soporte;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Fase 7 (departamentos del piso 4): Valeria abre los casos de Desarrollo y Andrés los de Ciberseguridad,
/// la reunión diaria del equipo en la sala de reuniones, y la gerente Elena con los indicadores reales de la
/// partida y los ascensos. Nada castiga: la reunión es opcional y la evaluación solo aconseja.
/// </summary>
public partial class Main
{
    /// <summary>Destino de la flecha por algo de los departamentos (reunión del día o ascenso pendiente).</summary>
    string? GuiaDepto
    {
        get
        {
            var s = Juego.I.E.Soporte;
            if (s is not { VioIntro: true } || Guia is not null) return null;
            if (ReunionPendiente(s)) return "reunion";
            if (AscensoPendiente(s)) return "elena";
            if (RemotoPendiente(s) && !s.Abiertos.Any()) return "patricia";
            return null;
        }
    }

    static bool ReunionPendiente(DatosSoporte s) => s.Dia >= 2 && s.ReunionDia < s.Dia && s.Minuto < 120;
    static bool AscensoPendiente(DatosSoporte s) => s.NivelGeneral > s.NivelFelicitado;
    static bool RemotoPendiente(DatosSoporte s) => !s.Areas.Contains("so") && s.Tickets.Any(t => t.Cerrado);
    bool _avisoAscenso, _avisoRemoto;

    /// <summary>Se llama cuando cambia algo de la mesa de ayuda: avisa un ascenso una sola vez.</summary>
    void RevisarDepartamentos()
    {
        var s = Juego.I.E.Soporte;
        if (s is null) return;
        if (AscensoPendiente(s) && !_avisoAscenso)
        {
            _avisoAscenso = true;
            var cargo = DatosSoporte.Niveles[s.NivelGeneral].nombre;
            if (Pc.Abierto) Pc.Avisar("¡Subiste de nivel!", $"Ya eres {cargo}. Elena, la gerente, quiere verte en el piso 4.");
            else Hud.Notificar("¡Subiste de nivel!", $"Ya eres {cargo}. Elena, la gerente, quiere verte en el piso 4.");
        }
        if (RemotoPendiente(s) && !_avisoRemoto && !s.Abiertos.Any())
        {
            _avisoRemoto = true;
            Hud.Notificar("Patricia quiere hablar contigo", "Tiene algo nuevo para ti en soporte técnico: la asistencia remota.");
        }
        PintarIndicadores();
        PintarReunion();
    }

    bool UsarDepartamentos(string clave)
    {
        var n = Juego.I.NombreJugador;
        var s = Juego.I.E.Soporte;
        var activa = Mesa.Activa && s is not null;
        switch (clave)
        {
            case "valeria" when activa && !s!.Areas.Contains("desarrollo"):
                Decir(new[]
                {
                    new Linea("valeria", $"¡Hola, {n}! Soy Valeria, líder de desarrollo. Patricia me contó que ya atiendes la mesa de ayuda."),
                    new Linea("valeria", "Nosotros mantenemos los programas internos. Uno muy usado es reporte_metas.py: lee las metas de un CSV con pandas, consulta las ventas en SQLite y calcula el avance por región."),
                    new Linea("valeria", "Cuando falla, no se adivina: se lee el error de abajo hacia arriba, se mira la línea que indica y se corren las pruebas."),
                    new Linea("valeria", "Justo hoy se cayó. Siéntate en el puesto libre de aquí al lado y arréglalo. Desde ahora también te llegarán casos de código al Help Desk."),
                }, "valeria", () => AbrirArea("desarrollo", "cod_import", "dev_puesto"));
                return true;
            case "valeria" when activa:
                Decir(new[] { new Linea("valeria", Consejo(s!, "codigo", "Un buen programador lee el error completo antes de tocar el código. Y cuando lo arregla, corre las pruebas.")) }, "valeria", null);
                return true;
            case "andres" when activa && !s!.Areas.Contains("seguridad"):
                Decir(new[]
                {
                    new Linea("andres", $"Hola, {n}. Andrés, del SOC. Aquí vigilamos correos falsos, inicios de sesión raros y el firewall."),
                    new Linea("andres", "La consola de turno tiene todo: el correo sospechoso, la cuenta de la persona, las reglas del firewall y el antivirus de su PC."),
                    new Linea("andres", "Regla de oro: primero entender qué pasó (cabeceras, registro de inicios de sesión, alertas) y recién después actuar. Bloquear lo que no es también rompe cosas."),
                    new Linea("andres", "Ahora mismo llegó un correo de phishing a varias personas. Atiéndelo en la consola de turno. Desde hoy te llegan casos de seguridad."),
                }, "andres", () => AbrirArea("seguridad", "seg_phishing", "soc_consola"));
                return true;
            case "andres" when activa:
                Decir(new[] { new Linea("andres", Consejo(s!, "seguridad", "Ante la duda, no hagas clic y revisa las cabeceras. Y activa siempre la verificación en dos pasos.")) }, "andres", null);
                return true;
            case "julio" when activa && !s!.Areas.Contains("servidores"):
                Decir(new[]
                {
                    new Linea("julio", $"{n}, ¿tienes un minuto? Además de la red, aquí cuidamos el servidor Linux del rack A4: carpetas compartidas, intranet y la base de datos de reportes."),
                    new Linea("julio", "En un servidor no se adivina: systemctl --failed para ver qué servicio no corre, df -h para el disco, top para la CPU, y journalctl para leer el porqué."),
                    new Linea("julio", "Y justo ahora nadie puede abrir la carpeta compartida. Conéctate al servidor del rack A4 y revísalo. Desde hoy te llegan casos de servidores."),
                }, "julio", () => AbrirArea("servidores", "srv_samba_detenido", "servidor_linux"));
                return true;
            case "patricia" when activa && RemotoPendiente(s!):
                Decir(new[]
                {
                    new Linea("patricia", $"¡Buen trabajo con ese ticket, {n}! Te cuento algo más: muchos casos no son de hardware sino del sistema de la PC."),
                    new Linea("patricia", "Disco lleno, arranque lento, actualizaciones trabadas, un perfil que no carga... Eso lo atendemos sin movernos, por asistencia remota."),
                    new Linea("patricia", "El puesto libre de aquí al lado, el de «Asistencia remota», se conecta a la PC de la persona. Primero mira su escritorio y el visor de eventos; después arreglas."),
                    new Linea("patricia", "Y una regla: nunca le des permisos de administrador a nadie para que instale algo. Para eso está el portal de software."),
                    new Linea("patricia", "Justo ahora alguien no puede guardar: dice que su disco está lleno. Atiéndelo desde el puesto remoto."),
                }, "patricia", () => AbrirArea("so", "so_disco_lleno", "puesto_remoto"));
                return true;
            case "puesto_remoto" when activa && Mesa.TicketEn("puesto_remoto") is null:
                Decir(new[] { new Linea("yo", s!.Areas.Contains("so") ? "No hay ninguna PC esperando asistencia remota. Cuando alguien tenga un problema con su sistema, llegará al Help Desk." : "El puesto de asistencia remota. Patricia sabrá cuándo empezar a usarlo.") }, null, null);
                return true;
            case "servidor_linux" when activa && Mesa.TicketEn("servidor_linux") is null:
                Decir(new[] { new Linea("yo", s!.Areas.Contains("servidores") ? "El servidor está sano: todos los servicios en verde. Cuando falle algo, el caso llega al Help Desk." : "El servidor Linux del rack A4. Julio sabrá si hay algo que revisar.") }, null, null);
                return true;
            case "dev_puesto" when activa && Mesa.TicketEn("dev_puesto") is null:
                Decir(new[] { new Linea("yo", s!.Areas.Contains("desarrollo") ? "El script de reportes funciona bien por ahora. Cuando falle, el caso llega al Help Desk." : "Un puesto libre de Desarrollo. Valeria sabrá si hay algo que hacer aquí.") }, null, null);
                return true;
            case "soc_consola" when activa && Mesa.TicketEn("soc_consola") is null:
                Decir(new[] { new Linea("yo", s!.Areas.Contains("seguridad") ? "La consola de turno no tiene alertas para mí. Cuando llegue un caso de seguridad, aparecerá en el Help Desk." : "La consola de turno del SOC. Andrés sabrá si hay algo que revisar.") }, null, null);
                return true;
            case "reunion" when activa && ReunionPendiente(s!):
                ReunionDiaria(s!);
                return true;
            case "reunion" when activa:
                Decir(new[] { new Linea("yo", s!.Dia < 2 ? "Las reuniones diarias empiezan mañana a primera hora, aquí mismo." : s.ReunionDia == s.Dia ? "La reunión de hoy ya pasó. Mañana a primera hora hay otra." : "La reunión diaria es a primera hora; hoy ya se la perdieron. No pasa nada.") }, null, null);
                return true;
            case "indicadores" when activa:
                PintarIndicadores();
                Decir(new[] { new Linea("yo", Indicadores(s!).Replace("\n", " · ")) }, null, null);
                return true;
            case "milagros" when activa:
                Decir(new[] { new Linea("milagros", PedidosTexto(s!, true)) }, "milagros", null);
                return true;
            case "inventario" when activa:
                Decir(new[] { new Linea("yo", PedidosTexto(s!, false)) }, null, null);
                return true;
            case "elena" when activa && AscensoPendiente(s!):
                Ascenso(s!);
                return true;
            case "elena" when activa && s!.Evaluaciones.Count > 0:
                Evaluacion(s!);
                return true;
        }
        return false;
    }

    /// <summary>Habilita un área nueva y crea su primer caso (fácil, con guía de primera vez).</summary>
    void AbrirArea(string area, string falla, string lugar)
    {
        var s = MesaAyuda.Datos;
        if (!s.Areas.Contains(area)) s.Areas.Add(area);
        var t = Mesa.TicketEn(lugar) ?? Jornada.NuevoTicket(s, MesaAyuda.Motor, new OpcionesTicket { Fallas = new() { falla }, Lugar = lugar });
        Mesa.Guardar();
        if (t is not null) { GuiaTicket = t.Lugar; Hud.Notificar($"Nuevo ticket {t.Id}", $"{t.Solicitante}: {t.Sintomas}"); }
        ActualizarObjetivo();
    }

    static string Consejo(DatosSoporte s, string equipo, string general)
    {
        var abiertos = s.Abiertos.Count(t => t.Equipo == equipo);
        var hechos = s.Tickets.Count(t => t.Equipo == equipo && t.Cerrado);
        return abiertos > 0 ? $"Tienes {abiertos} caso(s) de mi área abierto(s) en el Help Desk. {general}"
            : hechos > 0 ? $"Ya resolviste {hechos} caso(s) de mi área. ¡Bien! {general}" : general;
    }

    /// <summary>Reunión diaria: resumen de ayer, lo pendiente de hoy y un consejo. Da unos puntos, nunca quita.</summary>
    void ReunionDiaria(DatosSoporte s)
    {
        var n = Juego.I.NombreJugador;
        var ayer = s.Evaluaciones.LastOrDefault();
        var abiertos = s.Abiertos.OrderByDescending(t => MesaAyuda.Orden(t.Prioridad)).ToList();
        var lineas = new List<Linea>
        {
            new("elena", $"Buenos días a todos. Empecemos la reunión diaria del día {s.Dia}: qué hicimos ayer, qué haremos hoy y qué nos traba."),
            new("elena", ayer is null ? "Ayer fue un día tranquilo." : $"Ayer: {ayer.Resueltos} ticket(s) resuelto(s), {ayer.ATiempo} a tiempo y {ayer.Reabiertos} reabierto(s). {ayer.Nota}"),
            new("elena", abiertos.Count == 0 ? $"{n}, no tienes tickets abiertos. Si llega algo, ya sabes: prioridad alta primero."
                : $"{n}, tienes {abiertos.Count} ticket(s) abierto(s). Empieza por {abiertos[0].Id} ({MesaAyuda.Prioridad(abiertos[0].Prioridad).ToLower()}): {abiertos[0].EquipoNombre}."),
        };
        var peor = s.Reputacion.Where(r => r.Value < 50).OrderBy(r => r.Value).FirstOrDefault();
        if (peor.Key is not null) lineas.Add(new("elena", $"{peor.Key} está algo molesto ({peor.Value}/100 de satisfacción). Atiéndelos con especial cuidado y comprueba bien antes de cerrar."));
        if (!s.Areas.Contains("seguridad")) lineas.Add(new("elena", "Andrés, del SOC, necesita una mano con los correos sospechosos. Pásate por Ciberseguridad cuando puedas."));
        else if (!s.Areas.Contains("desarrollo")) lineas.Add(new("elena", "Valeria, de Desarrollo, tiene un script que falla seguido. Pásate por su área."));
        lineas.Add(new("elena", "¿Algún bloqueo? ¿No? Perfecto. ¡Buen día a todos! (+5 puntos por asistir)"));
        Decir(lineas, null, () =>
        {
            s.ReunionDia = s.Dia;
            s.Puntos += 5;
            Mesa.Guardar();
            PintarReunion();
        });
    }

    void Ascenso(DatosSoporte s)
    {
        var n = Juego.I.NombreJugador;
        var cargo = DatosSoporte.Niveles[s.NivelGeneral].nombre;
        var resueltos = s.Tickets.Count(t => t.Cerrado);
        var mejor = s.Xp.OrderByDescending(x => x.Value).First();
        Decir(new[]
        {
            new Linea("elena", $"Pasa, {n}, toma asiento. Revisé tus indicadores: {resueltos} ticket(s) resuelto(s) y buenos comentarios de las áreas."),
            new Linea("elena", $"Donde más destacas es en {MesaAyuda.Cat.Especialidades.GetValueOrDefault(mejor.Key, mejor.Key)}."),
            new Linea("elena", $"Por eso, desde hoy tu cargo es {cargo} de soporte. ¡Felicitaciones! Los casos que te lleguen serán un poco más difíciles, pero ya estás listo."),
            new Linea("elena", "Sigue igual: diagnostica con calma, comprueba antes de cerrar y documenta lo que haces."),
        }, "elena", () =>
        {
            s.NivelFelicitado = s.NivelGeneral;
            _avisoAscenso = false;
            Mesa.Guardar();
            ActualizarObjetivo();
            Hud.Notificar("Ascenso", $"Nuevo cargo: {cargo} de soporte");
        });
    }

    void Evaluacion(DatosSoporte s)
    {
        var ev = s.Evaluaciones.Last();
        var total = s.Evaluaciones.Sum(e => e.Resueltos);
        var aTiempo = s.Evaluaciones.Sum(e => e.ATiempo);
        var sig = s.NivelGeneral + 1 < DatosSoporte.Niveles.Length ? DatosSoporte.Niveles[s.NivelGeneral + 1] : default;
        Decir(new[]
        {
            new Linea("elena", $"Hola, {Juego.I.NombreJugador}. Tu evaluación de la jornada {ev.Dia}: {ev.Resueltos} resuelto(s), {ev.ATiempo} a tiempo, {ev.Reabiertos} reabierto(s)."),
            new Linea("elena", $"En total llevas {total} ticket(s) resuelto(s){(total > 0 ? $", {aTiempo * 100 / total} % a tiempo" : "")}. {ev.Nota}"),
            new Linea("elena", sig.nombre is null ? "Ya llegaste al cargo más alto de soporte. ¡Impresionante!" : $"Te faltan {sig.xp - s.Xp.Values.Sum()} XP para {sig.nombre}. Vas bien."),
        }, "elena", null);
    }

    /// <summary>Lo que dice Milagros (o la tablet del almacén) sobre los pedidos de repuestos.</summary>
    static string PedidosTexto(DatosSoporte s, bool milagros)
    {
        var cat = MesaAyuda.Cat;
        string Nombre(string item) => cat.Repuestos.GetValueOrDefault(item)?.Nombre ?? item;
        var pedidos = s.Pedidos.Select(p => $"{Nombre(p.Item)} (llega {(p.LlegaDia > s.Dia ? "mañana" : "hoy")} a las {Jornada.Hora(p.LlegaMin)})").ToList();
        if (milagros)
            return pedidos.Count == 0
                ? $"Hola, {Juego.I.NombreJugador}. Hoy no esperamos paquetes. Si soporte pide un repuesto desde el Help Desk, el proveedor lo trae aquí y yo lo paso al almacén."
                : $"Hola, {Juego.I.NombreJugador}. Esperamos {pedidos.Count} paquete(s): {string.Join("; ", pedidos)}. Cuando llegue, lo dejo en el almacén y te aviso.";
        var poco = s.Inventario.Where(x => x.Value <= 1).Select(x => $"{Nombre(x.Key)}: {x.Value}").ToList();
        return (pedidos.Count == 0 ? "No hay pedidos en camino." : "En camino: " + string.Join("; ", pedidos) + ".")
            + (poco.Count == 0 ? " El stock de repuestos está bien." : " Queda poco de: " + string.Join(", ", poco) + ". Se pide desde el Help Desk o desde el taller.");
    }

    static string Indicadores(DatosSoporte s)
    {
        var cerrados = s.Tickets.Where(t => t.Cerrado).ToList();
        var aTiempo = cerrados.Count(t => !t.FueraDePlazo);
        var reab = s.Tickets.Sum(t => t.Reaperturas);
        var areas = s.Reputacion.Count == 0 ? "todas las áreas 50/100" : string.Join(" · ", s.Reputacion.OrderBy(r => r.Key).Select(r => $"{r.Key} {r.Value}"));
        return $"Tickets resueltos: {cerrados.Count} ({(cerrados.Count == 0 ? 0 : aTiempo * 100 / cerrados.Count)} % a tiempo)\nReaperturas: {reab} · Abiertos: {s.Abiertos.Count()}\nSatisfacción: {areas}\nCargo: {s.Cargo}";
    }

    /// <summary>La pantalla de la gerencia muestra los indicadores reales de la partida.</summary>
    void PintarIndicadores()
    {
        if (Oficina.IndicadoresGerencia is null) return;
        var s = Juego.I.E.Soporte;
        Oficina.IndicadoresGerencia.Text = s is not { VioIntro: true } ? "Indicadores del mes\n\n(Sin datos todavía)" : "Indicadores del mes\n\n" + Indicadores(s);
    }

    void PintarReunion()
    {
        if (Oficina.PantallaReuniones is null) return;
        var s = Juego.I.E.Soporte;
        Oficina.PantallaReuniones.Text = s is not { VioIntro: true } || s.Dia < 2 ? "Reunión diaria · 9:00\nEstado de los equipos de cada área"
            : ReunionPendiente(s) ? $"Reunión diaria · día {s.Dia}\nEmpieza en cuanto llegues" : $"Reunión diaria · día {s.Dia}\nHecha · próxima: mañana 9:00";
    }
}
