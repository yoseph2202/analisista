using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Analisista.Core;

/// <summary>Progreso de un caso. Mismos nombres que el juego HTML (localStorage "analisista-v1").</summary>
public sealed class EstadoCaso
{
    [JsonPropertyName("intentos")] public int Intentos { get; set; }
    [JsonPropertyName("pistas")] public int Pistas { get; set; }
    [JsonPropertyName("hecho")] public bool Hecho { get; set; }
    [JsonPropertyName("puntos")] public int Puntos { get; set; }
    [JsonPropertyName("codigo")] public string? Codigo { get; set; }
    [JsonPropertyName("paso")] public int Paso { get; set; }
    [JsonPropertyName("ticket")] public bool Ticket { get; set; }
    [JsonPropertyName("narr")] public bool Narr { get; set; }
}

public sealed class Jugador
{
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("avatar")] public int Avatar { get; set; }
}

/// <summary>Todo lo que se guarda de una partida.</summary>
public sealed class Estado
{
    public const int VersionActual = 2;   // 1 = juego HTML; 2 = juego nativo

    [JsonPropertyName("version")] public int Version { get; set; } = VersionActual;
    [JsonPropertyName("actual")] public int Actual { get; set; } = 1;
    [JsonPropertyName("casos")] public Dictionary<string, EstadoCaso> Casos { get; set; } = new();
    [JsonPropertyName("vioBienvenida")] public bool VioBienvenida { get; set; }
    [JsonPropertyName("jugador")] public Jugador? Jugador { get; set; }
    /// <summary>Incidentes: 0 = no pasó, 1 = está pasando, 2 = resuelto.</summary>
    [JsonPropertyName("inc")] public Dictionary<string, int> Inc { get; set; } = new();
    [JsonPropertyName("bonos")] public Dictionary<string, int> Bonos { get; set; } = new();

    public EstadoCaso Est(int id)
    {
        var k = id.ToString();
        if (!Casos.TryGetValue(k, out var e)) Casos[k] = e = new EstadoCaso();
        return e;
    }

    public int Total() => Casos.Values.Sum(c => c.Puntos) + Bonos.Values.Sum();
    public bool Desbloqueado(int id) => id == 1 || Est(id - 1).Hecho;

    /// <summary>Primer caso sin resolver, o null si están todos.</summary>
    public Caso? Pendiente(IReadOnlyList<Caso> casos) => casos.FirstOrDefault(c => !Est(c.Id).Hecho);

    /// <summary>Da un bono una sola vez (igual que JUEGO.bono en el HTML). Devuelve true si se dio.</summary>
    public bool Bono(string clave, int puntos)
    {
        if (Bonos.ContainsKey(clave)) return false;
        Bonos[clave] = puntos;
        return true;
    }

    static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true, NumberHandling = JsonNumberHandling.AllowReadingFromString };

    public string AJson() => JsonSerializer.Serialize(this, Opciones);

    /// <summary>Lee una partida guardada del juego nativo o el progreso exportado del juego HTML.</summary>
    public static Estado DesdeJson(string json)
    {
        var e = JsonSerializer.Deserialize<Estado>(json, Opciones) ?? throw new FormatException("Archivo vacío");
        using (var doc = JsonDocument.Parse(json))
            if (!doc.RootElement.TryGetProperty("version", out _)) e.Version = 1;   // vino del HTML
        return Migrar(e);
    }

    static Estado Migrar(Estado e)
    {
        e.Casos ??= new();
        e.Inc ??= new();
        e.Bonos ??= new();
        if (e.Version < 2)
        {
            // En el HTML un incidente "a medias" (1) se reanuda al volver a la oficina; aquí igual.
            e.Version = 2;
        }
        if (e.Actual < 1) e.Actual = 1;
        return e;
    }
}
