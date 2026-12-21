using System;
using System.Collections.Generic;
using System.Linq;

namespace Analisista.Core.Soporte;

/// <summary>Algo que pasó en la jornada y que el juego avisa (ticket nuevo, reabierto, repuesto que llegó...).</summary>
public sealed record AvisoJornada(string Tipo, string Titulo, string Texto, string? TicketId = null);

/// <summary>
/// Reloj de la jornada laboral (8:00 a 18:00) y lo que pasa con el tiempo: llegan tickets nuevos, el proveedor
/// responde lo escalado, los usuarios reabren lo que quedó a medias, llegan repuestos y vencen plazos. Al final
/// del día queda una evaluación de desempeño. Todo con semillas: la misma partida da los mismos tickets.
/// </summary>
public static class Jornada
{
    public const int MinutosPorDia = 600;   // 8:00 a 18:00
    public const int MaxAbiertos = 4;

    public static (int dia, double min) Sumar(int dia, double minuto, double mas)
    {
        var m = minuto + mas;
        while (m >= MinutosPorDia) { m -= MinutosPorDia; dia++; }
        return (dia, m);
    }

    static bool Paso(int dia, double minuto, int dia2, double min2) => dia > dia2 || (dia == dia2 && minuto >= min2);

    public static string Hora(double minuto)
    {
        var t = (int)Math.Floor(minuto) + 8 * 60;
        return $"{t / 60:00}:{t % 60:00}";
    }

    /// <summary>Avanza el reloj y devuelve lo que pasó.</summary>
    public static List<AvisoJornada> Avanzar(DatosSoporte s, MotorIncidentes motor, double minutos, bool generar = true)
    {
        var avisos = new List<AvisoJornada>();
        var paso = Math.Min(minutos, 5);   // en pasos chicos, para no saltarse nada
        var resto = minutos;
        while (resto > 1e-9)
        {
            var d = Math.Min(paso, resto);
            resto -= d;
            s.Minuto += d;
            if (s.Minuto >= MinutosPorDia) { avisos.Add(CerrarDia(s)); s.Minuto -= MinutosPorDia; s.Dia++; }
            Revisar(s, motor, avisos, generar);
        }
        return avisos;
    }

    static void Revisar(DatosSoporte s, MotorIncidentes motor, List<AvisoJornada> avisos, bool generar)
    {
        var cat = motor.Cat;
        // repuestos que llegan
        foreach (var p in s.Pedidos.Where(p => Paso(s.Dia, s.Minuto, p.LlegaDia, p.LlegaMin)).ToList())
        {
            s.Pedidos.Remove(p);
            s.Inventario[p.Item] = s.Stock(p.Item) + p.Cantidad;
            var nombre = cat.Repuestos.GetValueOrDefault(p.Item)?.Nombre ?? p.Item;
            avisos.Add(new("repuesto", "Llegó un repuesto", $"{nombre} ya está en el almacén.", p.Ticket));
            if (p.Ticket is not null && s.Buscar(p.Ticket) is { Estado: EstadoTicket.Pendiente } t)
                t.Cambiar(EstadoTicket.EnReparacion, s.Dia, s.Minuto, $"llegó {nombre}");
        }
        // habilidad «Almacén al día»: lo que se acaba se pide solo (uno a la vez por repuesto)
        var reponer = motor.Mods().Reponer;
        if (reponer >= 0)
            foreach (var item in cat.Repuestos.Keys)
                if (s.Stock(item) <= reponer && s.Pedidos.All(p => p.Item != item))
                {
                    motor.Pedir(s, item, s.Dia, s.Minuto);
                    avisos.Add(new("pedido_auto", "Pedido automático", $"Quedaban {s.Stock(item)} de {cat.Repuestos[item].Nombre}: ya lo pedí al proveedor.", null));
                }
        // esperas de cada ticket (proveedor, reaperturas)
        foreach (var t in s.Tickets)
            foreach (var esp in t.Esperas.Where(x => Paso(s.Dia, s.Minuto, x.Dia, x.Minuto)).ToList())
            {
                t.Esperas.Remove(esp);
                if (esp.Tipo == "escalado")
                {
                    foreach (var (k, v) in esp.Efectos) t.Dispositivo[k] = v;
                    t.Cambiar(EstadoTicket.EnReparacion, s.Dia, s.Minuto, "respondió el proveedor");
                    t.Anotar(s.Dia, s.Minuto, "nota", esp.Texto);
                    avisos.Add(new("escalado", $"{t.Id}: respondió el proveedor", esp.Texto + " Comprueba que todo funcione y cierra el ticket.", t.Id));
                }
                else if (esp.Tipo == "reapertura" && t.Estado == EstadoTicket.Resuelto && !t.Cerrado)
                {
                    t.Cambiar(EstadoTicket.Reabierto, s.Dia, s.Minuto, "el usuario dice que sigue fallando");
                    t.Anotar(s.Dia, s.Minuto, "nota", esp.Texto);
                    t.Reaperturas++;
                    s.Reputacion[t.Departamento] = Math.Max(0, s.Rep(t.Departamento) - 2);
                    avisos.Add(new("reabierto", $"{t.Id} reabierto", esp.Texto, t.Id));
                }
            }
        // plazos vencidos (en modo aprendizaje no hay plazos)
        if (!s.Aprendizaje)
            foreach (var t in s.Abiertos.Where(t => !t.FueraDePlazo && t.Estado != EstadoTicket.Escalado && t.Transcurrido(s.Dia, s.Minuto) > t.ObjetivoMin))
            {
                t.FueraDePlazo = true;
                var consecuencia = t.Fallas.Select(f => cat.Falla(f).Consecuencia).FirstOrDefault(c => c != "") ?? "";
                t.Anotar(s.Dia, s.Minuto, "sistema", "Se pasó el tiempo objetivo. " + consecuencia);
                s.Reputacion[t.Departamento] = Math.Max(0, s.Rep(t.Departamento) - 1);
                avisos.Add(new("plazo", $"{t.Id}: venció el plazo", $"{t.Solicitante} sigue esperando. {consecuencia}", t.Id));
            }
        // tickets nuevos
        if (generar && s.Minuto >= s.ProximoTicket && Paso(s.Dia, s.Minuto, s.Dia, s.ProximoTicket) && s.Abiertos.Count() < MaxAbiertos)
        {
            var nuevo = NuevoTicket(s, motor);
            var rnd = new Random(MotorIncidentes.SemillaDe(s.Semilla, s.Contador + 1000));
            s.ProximoTicket = s.Minuto + (s.Aprendizaje ? rnd.Next(45, 90) : rnd.Next(25, 60));
            if (nuevo is not null) avisos.Add(new("nuevo", $"Nuevo ticket {nuevo.Id} · prioridad {cat.Prioridades[nuevo.Prioridad].Nombre.ToLower()}", $"{nuevo.Solicitante}: {nuevo.Sintomas}", nuevo.Id));
        }
    }

    /// <summary>Crea el siguiente ticket de la partida (respeta un ticket abierto por equipo físico).</summary>
    public static Ticket? NuevoTicket(DatosSoporte s, MotorIncidentes motor, OpcionesTicket? op = null)
    {
        op ??= new OpcionesTicket();
        op.Numero = s.Contador + 1;
        op.Dia = s.Dia;
        op.Minuto = s.Minuto;
        op.LugaresOcupados = s.Abiertos.Select(t => t.Lugar).ToHashSet();
        if (op.Areas.Count == 0) op.Areas = s.Areas;
        // la dificultad crece con la experiencia: al principio, solo fallas fáciles
        if (op.Fallas is null)
        {
            op.DificultadMax = Math.Min(op.DificultadMax, 1 + Math.Min(2, s.NivelGeneral));
            op.ProbDoble = s.NivelGeneral >= 2 ? 0.3 : s.NivelGeneral == 1 ? 0.12 : 0;
        }
        var t = motor.Generar(MotorIncidentes.SemillaDe(s.Semilla, op.Numero), op);
        if (t is null) return null;
        s.Contador = op.Numero;
        s.Tickets.Add(t);
        return t;
    }

    static AvisoJornada CerrarDia(DatosSoporte s)
    {
        var delDia = s.Tickets.Where(t => t.Historial.Any(h => h.Dia == s.Dia)).ToList();
        var resueltos = delDia.Where(t => t.Cerrado && t.Historial.Any(h => h.Dia == s.Dia && h.Tipo == "estado" && h.Texto.Contains("→ Resuelto"))).ToList();
        var ev = new Evaluacion
        {
            Dia = s.Dia,
            Resueltos = resueltos.Count,
            ATiempo = resueltos.Count(t => !t.FueraDePlazo),
            Reabiertos = delDia.Count(t => t.Historial.Any(h => h.Dia == s.Dia && h.Texto.Contains("→ Reabierto"))),
            Pendientes = s.Abiertos.Count(),
            Xp = resueltos.Sum(t => t.GanadoXp),
        };
        ev.Nota = ev.Resueltos == 0 ? "Día tranquilo. Mañana habrá más tickets."
            : ev.Reabiertos == 0 && ev.ATiempo == ev.Resueltos ? "Excelente jornada: todo resuelto a tiempo y sin reaperturas."
            : ev.Reabiertos > 0 ? "Buen trabajo. Para mejorar: comprueba que el equipo funcione antes de cerrar."
            : "Buen trabajo. Para mejorar: atiende primero los tickets de prioridad alta.";
        s.Evaluaciones.Add(ev);
        return new("fin_dia", $"Fin de la jornada {s.Dia}", $"Resueltos: {ev.Resueltos} ({ev.ATiempo} a tiempo) · Reabiertos: {ev.Reabiertos} · Pendientes: {ev.Pendientes}. {ev.Nota}");
    }
}
