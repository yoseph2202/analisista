using System.Collections.Generic;
using System.Linq;

namespace Analisista.Core;

public sealed record Linea(string Quien, string Texto);

public sealed class Conversacion
{
    public enum Accion { Nada, EntregarTicket, AbrirComputadora }
    public List<Linea> Lineas { get; init; } = new();
    public Accion AlTerminar { get; init; } = Accion.Nada;
    public int CasoId { get; init; }
    public static Conversacion Yo(string t) => new() { Lineas = { new("yo", t) } };
}

/// <summary>Lo que dicen las personas de la oficina (interactuar() y usar() del HTML).</summary>
public static class Conversaciones
{
    public static readonly Dictionary<string, string> Acciones = new()
    {
        ["carla"] = "Hablar con Carla", ["diego"] = "Hablar con Diego", ["pc"] = "Sentarme en mi computadora",
        ["cafe"] = "Tomar un café", ["pizarra"] = "Mirar la pizarra", ["rosa"] = "Saludar a Rosa", ["luis"] = "Saludar a Luis",
        ["ana"] = "Saludar a Ana", ["agua"] = "Servirme agua", ["servidor"] = "Revisar el servidor", ["router"] = "Revisar el router de internet",
    };

    public static readonly Dictionary<string, string> Nombres = new()
    {
        ["carla"] = "Carla", ["diego"] = "Diego", ["rosa"] = "Rosa", ["luis"] = "Luis", ["ana"] = "Ana"
    };

    public static Conversacion? Interactuar(string k, Estado e, IReadOnlyList<Caso> casos)
    {
        var c = e.Pendiente(casos);
        var s = c is null ? null : e.Est(c.Id);
        var n = e.Jugador?.Nombre ?? "";
        switch (k)
        {
            case "carla":
                if (c is null)
                    return new() { Lineas = { new("carla", $"¡{n}, terminaste todo el primer bloque! Estoy muy orgullosa. Pronto te llegarán casos nuevos."), new("carla", "Mientras tanto, puedes repasar cualquier caso desde tu computadora.") } };
                if (!s!.Ticket)
                    return new()
                    {
                        Lineas =
                        {
                            new("carla", c.Id == 1 ? $"¡Hola, {n}! Qué bueno tenerte en el equipo. Te tengo tu primer ticket." : $"{n}, llegó un ticket nuevo. Se llama \"{c.Titulo}\"."),
                            new("carla", c.Ticket),
                            new("carla", "En tu computadora, Dato, el asistente, te va a explicar todo lo que necesitas. ¡Ve cuando quieras!"),
                        },
                        AlTerminar = Conversacion.Accion.EntregarTicket, CasoId = c.Id
                    };
                return new() { Lineas = { new("carla", $"¿Cómo vas con \"{c.Titulo}\"? Sin apuro: equivocarse es parte de aprender.") } };
            case "diego":
                if (c is null) return new() { Lineas = { new("diego", "¡Lo hiciste muy bien! Cuando lleguen casos nuevos, aquí estaré para explicarte.") } };
                if (!s!.Ticket) return new() { Lineas = { new("diego", $"¡Hola, {n}! Creo que Carla te está buscando. Habla con ella primero y luego vienes.") } };
                return new() { Lineas = { new("diego", $"¿Ya tienes \"{c.Titulo}\"? En tu computadora te espera Dato, el asistente. Te va a explicar paso a paso todo lo que necesitas."), new("diego", "Y si te trabas, no pasa nada: a todos nos pasó al principio.") } };
            case "pc":
                if (c is not null && !s!.Ticket) return Conversacion.Yo("Mejor hablo primero con Carla para saber qué tengo que hacer.");
                return new() { AlTerminar = Conversacion.Accion.AbrirComputadora, CasoId = c?.Id ?? e.Actual };
            case "cafe": return Conversacion.Yo("Un café y sigo con energía. Los datos no se analizan solos.");
            case "pizarra":
                var hechos = casos.Count(x => e.Est(x.Id).Hecho);
                return Conversacion.Yo($"La pizarra dice: \"Casos del primer bloque: {hechos} de {casos.Count} resueltos\". {(hechos == casos.Count ? "¡Están todos!" : "Vamos por el siguiente.")}");
            case "rosa": return Conversacion.Yo("Rosa está concentrada armando un reporte de ventas. Mejor no la interrumpo.");
            case "luis": return Conversacion.Yo("Luis tiene puestos los audífonos. Está en una reunión por videollamada.");
            case "ana": return Conversacion.Yo("\"¡Hola! Si necesitas algo de Excel, me avisas\", me dice Ana con una sonrisa.");
            case "agua": return Conversacion.Yo("Un vaso de agua del bidón. Hay que hidratarse.");
            case "servidor": return Conversacion.Yo("El rack está con todas sus luces en verde. Se escucha el ventilador y el aire acondicionado del cuarto.");
            case "router": return Conversacion.Yo("El router tiene sus cuatro luces en verde. Hay internet.");
        }
        return null;
    }

    /// <summary>Texto de "Lo que tengo que hacer ahora" (actualizarObjetivo del HTML).</summary>
    public static string Objetivo(Estado e, IReadOnlyList<Caso> casos, string? extra = null)
    {
        if (!string.IsNullOrEmpty(extra)) return extra;
        var c = e.Pendiente(casos);
        if (c is null) return "Terminé el primer bloque. Puedo repasar casos en mi computadora.";
        return !e.Est(c.Id).Ticket ? "Hablar con Carla para recibir mi próximo ticket" : $"Sentarme en mi computadora y resolver \"{c.Titulo}\"";
    }
}
