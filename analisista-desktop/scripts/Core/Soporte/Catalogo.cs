using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Analisista.Core.Soporte;

/// <summary>
/// Catálogo del motor de incidentes (data/soporte/catalogo.json, versionado). Define equipos con su estado
/// interno por defecto, las acciones que el jugador puede hacer, las fallas posibles y sus soluciones.
/// Agregar una falla nueva es agregar datos: no hace falta programar una misión.
/// </summary>
public sealed class Catalogo
{
    public const int VersionSoportada = 1;

    [JsonPropertyName("version")] public int Version { get; set; }
    [JsonPropertyName("prioridades")] public Dictionary<string, PrioridadDef> Prioridades { get; set; } = new();
    [JsonPropertyName("especialidades")] public Dictionary<string, string> Especialidades { get; set; } = new();
    [JsonPropertyName("equipos")] public Dictionary<string, EquipoDef> Equipos { get; set; } = new();
    [JsonPropertyName("acciones")] public List<AccionDef> Acciones { get; set; } = new();
    [JsonPropertyName("fallas")] public List<FallaDef> Fallas { get; set; } = new();
    [JsonPropertyName("empleados")] public List<EmpleadoDef> Empleados { get; set; } = new();
    [JsonPropertyName("impresoras")] public List<ImpresoraDef> Impresoras { get; set; } = new();
    [JsonPropertyName("inventario_inicial")] public Dictionary<string, int> InventarioInicial { get; set; } = new();
    [JsonPropertyName("repuestos")] public Dictionary<string, RepuestoDef> Repuestos { get; set; } = new();

    public AccionDef Accion(string id) => Acciones.FirstOrDefault(a => a.Id == id) ?? throw new KeyNotFoundException("Acción desconocida: " + id);
    public FallaDef Falla(string id) => Fallas.FirstOrDefault(f => f.Id == id) ?? throw new KeyNotFoundException("Falla desconocida: " + id);

    static readonly JsonSerializerOptions Opciones = new() { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static Catalogo Leer(string json)
    {
        var c = JsonSerializer.Deserialize<Catalogo>(json, Opciones) ?? throw new FormatException("Catálogo vacío");
        if (c.Version < 1 || c.Version > VersionSoportada) throw new FormatException($"Versión de catálogo no soportada: {c.Version}");
        c.Validar();
        return c;
    }

    /// <summary>Errores de consistencia (acción inexistente en una solución, equipo desconocido...). Lanza si hay alguno.</summary>
    public void Validar()
    {
        var errores = new List<string>();
        var ids = new HashSet<string>();
        foreach (var a in Acciones)
        {
            if (!ids.Add(a.Id)) errores.Add("acción repetida " + a.Id);
            if (!Equipos.ContainsKey(a.Equipo)) errores.Add($"acción {a.Id}: equipo {a.Equipo} no existe");
        }
        var fids = new HashSet<string>();
        foreach (var f in Fallas)
        {
            if (!fids.Add(f.Id)) errores.Add("falla repetida " + f.Id);
            if (!Equipos.ContainsKey(f.Equipo)) errores.Add($"falla {f.Id}: equipo {f.Equipo} no existe");
            if (f.Aplicar.Count == 0) errores.Add($"falla {f.Id}: no cambia nada del estado");
            if (f.Solucion.Count == 0) errores.Add($"falla {f.Id}: no tiene solución");
            if (f.Sintomas.Count == 0) errores.Add($"falla {f.Id}: no tiene síntomas");
            if (f.Dificultad is < 1 or > 3) errores.Add($"falla {f.Id}: dificultad fuera de 1..3");
            foreach (var p in f.Solucion)
                if (!Acciones.Any(a => a.Id == p.Accion && a.Equipo == f.Equipo)) errores.Add($"falla {f.Id}: la acción {p.Accion} no existe para {f.Equipo}");
        }
        if (errores.Count > 0) throw new FormatException("Catálogo inválido: " + string.Join("; ", errores));
    }
}

public sealed class PrioridadDef
{
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("objetivo_min")] public int ObjetivoMin { get; set; }
}

public sealed class EquipoDef
{
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("especialidad")] public string Especialidad { get; set; } = "";
    [JsonPropertyName("lugar")] public string? Lugar { get; set; }
    /// <summary>Área que hay que conocer antes de recibir tickets de este equipo (seguridad, desarrollo). Vacío = desde el inicio.</summary>
    [JsonPropertyName("area")] public string? Area { get; set; }
    [JsonPropertyName("ubicacion")] public string? Ubicacion { get; set; }
    [JsonPropertyName("variantes")] public Dictionary<string, List<string>> Variantes { get; set; } = new();
    [JsonPropertyName("estado")] public Dictionary<string, string> Estado { get; set; } = new();
}

public sealed class AccionDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("equipo")] public string Equipo { get; set; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    /// <summary>Parámetro → lista de opciones, o tipo libre ("ip", "numero", "texto").</summary>
    [JsonPropertyName("parametros")] public Dictionary<string, JsonElement> Parametros { get; set; } = new();
    [JsonPropertyName("requiere")] public Dictionary<string, string> Requiere { get; set; } = new();
    [JsonPropertyName("efectos")] public Dictionary<string, string> Efectos { get; set; } = new();
    [JsonPropertyName("consume")] public string? Consume { get; set; }
    [JsonPropertyName("especial")] public string? Especial { get; set; }
    [JsonPropertyName("espera_min")] public int EsperaMin { get; set; }
    [JsonPropertyName("efectos_al_volver")] public Dictionary<string, string> EfectosAlVolver { get; set; } = new();
    [JsonPropertyName("advertir_si")] public Dictionary<string, string> AdvertirSi { get; set; } = new();
    /// <summary>Solo observa (no cuenta como reparación).</summary>
    [JsonPropertyName("diagnostico")] public bool Diagnostico { get; set; }

    public List<string>? Opciones(string parametro) =>
        Parametros.TryGetValue(parametro, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.GetString() ?? "").ToList() : null;

    public string? TipoLibre(string parametro) =>
        Parametros.TryGetValue(parametro, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}

public sealed class PasoSolucion
{
    [JsonPropertyName("accion")] public string Accion { get; set; } = "";
    [JsonPropertyName("parametros")] public Dictionary<string, string> Parametros { get; set; } = new();
}

public sealed class FallaDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("equipo")] public string Equipo { get; set; } = "";
    [JsonPropertyName("titulo")] public string Titulo { get; set; } = "";
    [JsonPropertyName("dificultad")] public int Dificultad { get; set; } = 1;
    /// <summary>Dos fallas del mismo grupo no pueden darse a la vez en un equipo.</summary>
    [JsonPropertyName("grupo")] public string Grupo { get; set; } = "";
    /// <summary>"persona" (una persona afectada) o "area" (todo un departamento).</summary>
    [JsonPropertyName("alcance")] public string Alcance { get; set; } = "persona";
    [JsonPropertyName("severidad")] public int Severidad { get; set; } = 1;
    [JsonPropertyName("requiere")] public Dictionary<string, string> Requiere { get; set; } = new();
    [JsonPropertyName("sintomas")] public List<string> Sintomas { get; set; } = new();
    [JsonPropertyName("causa")] public string Causa { get; set; } = "";
    /// <summary>Cambios al estado del equipo. Un arreglo JSON = elegir un valor al azar.</summary>
    [JsonPropertyName("aplicar")] public Dictionary<string, JsonElement> Aplicar { get; set; } = new();
    [JsonPropertyName("resuelto_si")] public Dictionary<string, string> ResueltoSi { get; set; } = new();
    [JsonPropertyName("solucion")] public List<PasoSolucion> Solucion { get; set; } = new();
    [JsonPropertyName("pistas")] public List<string> Pistas { get; set; } = new();
    [JsonPropertyName("consecuencia")] public string Consecuencia { get; set; } = "";
    [JsonPropertyName("recompensa")] public RecompensaDef Recompensa { get; set; } = new();
}

public sealed class RecompensaDef
{
    [JsonPropertyName("xp")] public int Xp { get; set; }
    [JsonPropertyName("puntos")] public int Puntos { get; set; }
}

public sealed class EmpleadoDef
{
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("departamento")] public string Departamento { get; set; } = "";
    [JsonPropertyName("ubicacion")] public string Ubicacion { get; set; } = "";
}

public sealed class ImpresoraDef
{
    [JsonPropertyName("lugar")] public string Lugar { get; set; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("ubicacion")] public string Ubicacion { get; set; } = "";
    [JsonPropertyName("departamento")] public string Departamento { get; set; } = "";
}

public sealed class RepuestoDef
{
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("demora_min")] public int DemoraMin { get; set; }
}
