using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Analisista.Core.Soporte;

/// <summary>Pedido de un repuesto al proveedor: llega solo al almacén después de un rato de jornada.</summary>
public sealed class Pedido
{
    [JsonPropertyName("item")] public string Item { get; set; } = "";
    [JsonPropertyName("cantidad")] public int Cantidad { get; set; } = 1;
    [JsonPropertyName("llega_dia")] public int LlegaDia { get; set; }
    [JsonPropertyName("llega_min")] public double LlegaMin { get; set; }
    [JsonPropertyName("ticket")] public string? Ticket { get; set; }
}

/// <summary>Resumen de una jornada (evaluación de desempeño del día).</summary>
public sealed class Evaluacion
{
    [JsonPropertyName("dia")] public int Dia { get; set; }
    [JsonPropertyName("resueltos")] public int Resueltos { get; set; }
    [JsonPropertyName("a_tiempo")] public int ATiempo { get; set; }
    [JsonPropertyName("reabiertos")] public int Reabiertos { get; set; }
    [JsonPropertyName("pendientes")] public int Pendientes { get; set; }
    [JsonPropertyName("xp")] public int Xp { get; set; }
    [JsonPropertyName("nota")] public string Nota { get; set; } = "";
}

/// <summary>
/// Todo lo de soporte técnico que se guarda en la partida (Estado.Soporte, desde la versión 3 del guardado):
/// reloj de la jornada, tickets con el estado simulado de cada equipo, inventario, pedidos, experiencia por
/// especialidad y reputación por departamento.
/// </summary>
public sealed class DatosSoporte
{
    public const int VersionActual = 1;

    [JsonPropertyName("version")] public int Version { get; set; } = VersionActual;
    [JsonPropertyName("semilla")] public int Semilla { get; set; }
    [JsonPropertyName("contador")] public int Contador { get; set; }
    [JsonPropertyName("dia")] public int Dia { get; set; } = 1;
    /// <summary>Minutos desde las 8:00 de la jornada actual (0..600).</summary>
    [JsonPropertyName("minuto")] public double Minuto { get; set; }
    /// <summary>Modo aprendizaje: sin plazos, explicaciones al cerrar y nada se pierde. Empieza activado.</summary>
    [JsonPropertyName("aprendizaje")] public bool Aprendizaje { get; set; } = true;
    [JsonPropertyName("proximo_ticket")] public double ProximoTicket { get; set; } = 2;
    [JsonPropertyName("tickets")] public List<Ticket> Tickets { get; set; } = new();
    [JsonPropertyName("inventario")] public Dictionary<string, int> Inventario { get; set; } = new();
    [JsonPropertyName("pedidos")] public List<Pedido> Pedidos { get; set; } = new();
    [JsonPropertyName("xp")] public Dictionary<string, int> Xp { get; set; } = new();
    [JsonPropertyName("reputacion")] public Dictionary<string, int> Reputacion { get; set; } = new();
    [JsonPropertyName("puntos")] public int Puntos { get; set; }
    [JsonPropertyName("evaluaciones")] public List<Evaluacion> Evaluaciones { get; set; } = new();
    [JsonPropertyName("vio_intro")] public bool VioIntro { get; set; }
    /// <summary>Talleres cuya guía de primera vez ya se mostró (red, impresora, pc).</summary>
    [JsonPropertyName("guias_vistas")] public List<string> GuiasVistas { get; set; } = new();
    /// <summary>Áreas que el jugador ya conoce (seguridad, desarrollo): desde entonces le llegan sus tickets.</summary>
    [JsonPropertyName("areas")] public List<string> Areas { get; set; } = new();
    /// <summary>Última jornada en la que se hizo la reunión diaria del equipo.</summary>
    [JsonPropertyName("reunion_dia")] public int ReunionDia { get; set; }
    /// <summary>Nivel general con el que la gerente ya felicitó al jugador (ascensos).</summary>
    [JsonPropertyName("nivel_felicitado")] public int NivelFelicitado { get; set; }

    public static DatosSoporte Nuevo(Catalogo c, int semilla) => new()
    {
        Semilla = semilla,
        Inventario = new Dictionary<string, int>(c.InventarioInicial),
        Xp = c.Especialidades.Keys.ToDictionary(k => k, _ => 0),
    };

    public IEnumerable<Ticket> Abiertos => Tickets.Where(t => t.Abierto);
    public Ticket? Buscar(string id) => Tickets.FirstOrDefault(t => t.Id == id);
    public Ticket? AbiertoEn(string lugar) => Tickets.FirstOrDefault(t => t.Abierto && t.Lugar == lugar);
    public int Stock(string item) => Inventario.GetValueOrDefault(item);
    public int Rep(string departamento) => Reputacion.GetValueOrDefault(departamento, 50);

    /// <summary>Nivel por especialidad: 0 Practicante, 1 Técnico junior, 2 Técnico, 3 Técnico senior, 4 Especialista.</summary>
    public static readonly (int xp, string nombre)[] Niveles = { (0, "Practicante"), (120, "Técnico junior"), (350, "Técnico"), (750, "Técnico senior"), (1400, "Especialista") };
    public int Nivel(string especialidad) => Niveles.Count(n => Xp.GetValueOrDefault(especialidad) >= n.xp) - 1;
    public int NivelGeneral => Niveles.Count(n => Xp.Values.Sum() >= n.xp) - 1;
    public string Cargo => Niveles[NivelGeneral].nombre + " de soporte";
}
