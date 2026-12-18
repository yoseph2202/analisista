using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Analisista.Core.Soporte;

[JsonConverter(typeof(JsonStringEnumConverter<EstadoTicket>))]
public enum EstadoTicket
{
    [JsonStringEnumMemberName("nuevo")] Nuevo,
    [JsonStringEnumMemberName("asignado")] Asignado,
    [JsonStringEnumMemberName("en_diagnostico")] EnDiagnostico,
    [JsonStringEnumMemberName("en_reparacion")] EnReparacion,
    [JsonStringEnumMemberName("pendiente")] Pendiente,
    [JsonStringEnumMemberName("resuelto")] Resuelto,
    [JsonStringEnumMemberName("reabierto")] Reabierto,
    [JsonStringEnumMemberName("escalado")] Escalado,
}

public sealed class EventoTicket
{
    [JsonPropertyName("dia")] public int Dia { get; set; }
    [JsonPropertyName("min")] public double Minuto { get; set; }
    /// <summary>estado, diagnostico, accion, nota, sistema, advertencia</summary>
    [JsonPropertyName("tipo")] public string Tipo { get; set; } = "nota";
    [JsonPropertyName("texto")] public string Texto { get; set; } = "";
}

/// <summary>Algo que pasará más adelante en la jornada: el proveedor responde, el usuario reabre, llega un repuesto.</summary>
public sealed class Espera
{
    [JsonPropertyName("dia")] public int Dia { get; set; }
    [JsonPropertyName("min")] public double Minuto { get; set; }
    [JsonPropertyName("tipo")] public string Tipo { get; set; } = "";   // escalado, reapertura
    [JsonPropertyName("efectos")] public Dictionary<string, string> Efectos { get; set; } = new();
    [JsonPropertyName("texto")] public string Texto { get; set; } = "";
}

/// <summary>Un ticket de la mesa de ayuda. Se guarda completo en la partida, con el estado del equipo.</summary>
public sealed class Ticket
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("solicitante")] public string Solicitante { get; set; } = "";
    [JsonPropertyName("departamento")] public string Departamento { get; set; } = "";
    [JsonPropertyName("puesto")] public string Puesto { get; set; } = "";
    /// <summary>Dónde está físicamente el equipo a reparar (texto) y su clave en la oficina 3D.</summary>
    [JsonPropertyName("ubicacion")] public string Ubicacion { get; set; } = "";
    [JsonPropertyName("lugar")] public string Lugar { get; set; } = "";
    [JsonPropertyName("equipo")] public string Equipo { get; set; } = "";
    [JsonPropertyName("equipo_nombre")] public string EquipoNombre { get; set; } = "";
    [JsonPropertyName("especialidad")] public string Especialidad { get; set; } = "";
    [JsonPropertyName("sintomas")] public string Sintomas { get; set; } = "";
    [JsonPropertyName("prioridad")] public string Prioridad { get; set; } = "media";
    [JsonPropertyName("objetivo_min")] public int ObjetivoMin { get; set; }
    [JsonPropertyName("estado")] public EstadoTicket Estado { get; set; } = EstadoTicket.Nuevo;
    [JsonPropertyName("historial")] public List<EventoTicket> Historial { get; set; } = new();
    [JsonPropertyName("recompensa")] public RecompensaDef Recompensa { get; set; } = new();
    [JsonPropertyName("diagnostico")] public string Diagnostico { get; set; } = "";
    [JsonPropertyName("fallas")] public List<string> Fallas { get; set; } = new();
    [JsonPropertyName("dispositivo")] public EstadoEquipo Dispositivo { get; set; } = new();
    [JsonPropertyName("semilla")] public int Semilla { get; set; }
    [JsonPropertyName("creado_dia")] public int CreadoDia { get; set; }
    [JsonPropertyName("creado_min")] public double CreadoMin { get; set; }
    [JsonPropertyName("resuelto_min")] public double? ResueltoMin { get; set; }
    [JsonPropertyName("reaperturas")] public int Reaperturas { get; set; }
    [JsonPropertyName("acciones")] public int Acciones { get; set; }
    [JsonPropertyName("diagnosticos")] public int Diagnosticos { get; set; }
    [JsonPropertyName("incorrectas")] public int Incorrectas { get; set; }
    [JsonPropertyName("fuera_de_plazo")] public bool FueraDePlazo { get; set; }
    [JsonPropertyName("esperas")] public List<Espera> Esperas { get; set; } = new();
    /// <summary>Cerrado definitivamente (resuelto y el equipo funciona): ya no puede reabrirse.</summary>
    [JsonPropertyName("cerrado")] public bool Cerrado { get; set; }
    [JsonPropertyName("ganado_xp")] public int GanadoXp { get; set; }
    [JsonPropertyName("ganado_puntos")] public int GanadoPuntos { get; set; }

    [JsonIgnore] public bool Abierto => Estado != EstadoTicket.Resuelto;

    static readonly Dictionary<EstadoTicket, EstadoTicket[]> Permitidos = new()
    {
        [EstadoTicket.Nuevo] = new[] { EstadoTicket.Asignado },
        [EstadoTicket.Asignado] = new[] { EstadoTicket.EnDiagnostico, EstadoTicket.EnReparacion, EstadoTicket.Pendiente, EstadoTicket.Escalado, EstadoTicket.Resuelto },
        [EstadoTicket.EnDiagnostico] = new[] { EstadoTicket.EnReparacion, EstadoTicket.Pendiente, EstadoTicket.Escalado, EstadoTicket.Resuelto },
        [EstadoTicket.EnReparacion] = new[] { EstadoTicket.EnDiagnostico, EstadoTicket.Pendiente, EstadoTicket.Escalado, EstadoTicket.Resuelto },
        [EstadoTicket.Pendiente] = new[] { EstadoTicket.EnDiagnostico, EstadoTicket.EnReparacion, EstadoTicket.Escalado, EstadoTicket.Resuelto },
        [EstadoTicket.Escalado] = new[] { EstadoTicket.EnReparacion, EstadoTicket.Resuelto },
        [EstadoTicket.Resuelto] = new[] { EstadoTicket.Reabierto },
        [EstadoTicket.Reabierto] = new[] { EstadoTicket.Asignado, EstadoTicket.EnDiagnostico, EstadoTicket.EnReparacion, EstadoTicket.Pendiente, EstadoTicket.Escalado, EstadoTicket.Resuelto },
    };

    public static bool Puede(EstadoTicket de, EstadoTicket a) => Permitidos.TryGetValue(de, out var l) && l.Contains(a);

    public static string Nombre(EstadoTicket e) => e switch
    {
        EstadoTicket.Nuevo => "Nuevo",
        EstadoTicket.Asignado => "Asignado",
        EstadoTicket.EnDiagnostico => "En diagnóstico",
        EstadoTicket.EnReparacion => "En reparación",
        EstadoTicket.Pendiente => "Pendiente",
        EstadoTicket.Resuelto => "Resuelto",
        EstadoTicket.Reabierto => "Reabierto",
        EstadoTicket.Escalado => "Escalado",
        _ => e.ToString(),
    };

    public void Anotar(int dia, double minuto, string tipo, string texto) =>
        Historial.Add(new EventoTicket { Dia = dia, Minuto = Math.Round(minuto, 1), Tipo = tipo, Texto = texto });

    /// <summary>Cambia de estado si la transición es válida y lo anota en el historial.</summary>
    public bool Cambiar(EstadoTicket nuevo, int dia, double minuto, string? motivo = null)
    {
        if (nuevo == Estado) return true;
        if (!Puede(Estado, nuevo)) return false;
        var antes = Estado;
        Estado = nuevo;
        Anotar(dia, minuto, "estado", $"{Nombre(antes)} → {Nombre(nuevo)}" + (motivo is null ? "" : $": {motivo}"));
        return true;
    }

    /// <summary>Minutos de jornada desde que se creó (los días cuentan 600 minutos, de 8:00 a 18:00).</summary>
    public double Transcurrido(int dia, double minuto) => (dia - CreadoDia) * Jornada.MinutosPorDia + minuto - CreadoMin;
}
