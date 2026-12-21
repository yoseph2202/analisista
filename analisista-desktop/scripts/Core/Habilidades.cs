using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Analisista.Core.Soporte;

namespace Analisista.Core;

public sealed class RamaDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("color")] public string Color { get; set; } = "#46636f";
    [JsonPropertyName("descripcion")] public string Descripcion { get; set; } = "";
}

public sealed class NivelHabilidadDef
{
    [JsonPropertyName("descripcion")] public string Descripcion { get; set; } = "";
    [JsonPropertyName("valor")] public double Valor { get; set; }
}

public sealed class HabilidadDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("rama")] public string Rama { get; set; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("resumen")] public string Resumen { get; set; } = "";
    [JsonPropertyName("requiere")] public List<string> Requiere { get; set; } = new();
    /// <summary>Especialidad de soporte que hay que tener a cierto nivel (null = ninguna).</summary>
    [JsonPropertyName("especialidad")] public string? Especialidad { get; set; }
    [JsonPropertyName("nivel_especialidad")] public int NivelEspecialidad { get; set; }
    [JsonPropertyName("niveles")] public List<NivelHabilidadDef> Niveles { get; set; } = new();
    /// <summary>Textos propios de la habilidad (por ejemplo, «Primer vistazo» por grupo de falla).</summary>
    [JsonPropertyName("textos")] public Dictionary<string, string> Textos { get; set; } = new();
    public int Maximo => Niveles.Count;
}

/// <summary>Árbol de habilidades (data/habilidades.json). Como el catálogo de fallas: agregar una es agregar datos.</summary>
public sealed class CatalogoHabilidades
{
    public const int VersionSoportada = 1;

    [JsonPropertyName("version")] public int Version { get; set; }
    [JsonPropertyName("ramas")] public List<RamaDef> Ramas { get; set; } = new();
    [JsonPropertyName("habilidades")] public List<HabilidadDef> Habilidades { get; set; } = new();

    public HabilidadDef? Def(string id) => Habilidades.FirstOrDefault(h => h.Id == id);
    public IEnumerable<HabilidadDef> DeRama(string rama) => Habilidades.Where(h => h.Rama == rama);

    static readonly JsonSerializerOptions Opciones = new() { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static CatalogoHabilidades Leer(string json)
    {
        var c = JsonSerializer.Deserialize<CatalogoHabilidades>(json, Opciones) ?? throw new FormatException("Árbol de habilidades vacío");
        if (c.Version < 1 || c.Version > VersionSoportada) throw new FormatException($"Versión del árbol no soportada: {c.Version}");
        var errores = new List<string>();
        var ids = new HashSet<string>();
        foreach (var h in c.Habilidades)
        {
            if (!ids.Add(h.Id)) errores.Add("habilidad repetida " + h.Id);
            if (c.Ramas.All(r => r.Id != h.Rama)) errores.Add($"{h.Id}: la rama {h.Rama} no existe");
            if (h.Niveles.Count is < 1 or > 3) errores.Add($"{h.Id}: debe tener de 1 a 3 niveles");
        }
        foreach (var h in c.Habilidades)
            foreach (var r in h.Requiere)
                if (!ids.Contains(r)) errores.Add($"{h.Id}: requiere {r}, que no existe");
        if (errores.Count > 0) throw new FormatException("Árbol de habilidades inválido:\n" + string.Join("\n", errores));
        return c;
    }
}

/// <summary>Lo que se guarda del árbol en la partida (Estado.Hab, desde la versión 4 del guardado).</summary>
public sealed class DatosHabilidades
{
    /// <summary>Nivel comprado de cada habilidad (las que no están, nivel 0).</summary>
    [JsonPropertyName("niveles")] public Dictionary<string, int> Niveles { get; set; } = new();
    /// <summary>Logros que ya dieron su punto (no se pierden aunque luego baje el indicador).</summary>
    [JsonPropertyName("logros")] public List<string> Logros { get; set; } = new();
    /// <summary>Puntos ganados que ya se avisaron al jugador.</summary>
    [JsonPropertyName("avisados")] public int Avisados { get; set; }
    /// <summary>Fragmentos de código guardados (habilidad «Mis fragmentos»): nombre → código.</summary>
    [JsonPropertyName("fragmentos")] public Dictionary<string, string> Fragmentos { get; set; } = new();
}

public sealed record FuentePuntos(string Concepto, int Puntos);

/// <summary>
/// Reglas del árbol de habilidades (Fase 8). Los puntos de habilidad (PH) se calculan a partir de la partida
/// (misiones, niveles de soporte, ascensos y logros), así una partida anterior recibe los suyos al actualizar.
/// El nivel N de una habilidad cuesta N puntos. Reiniciar el árbol es gratis y devuelve todo.
/// </summary>
public static class Habilidades
{
    public static readonly (string Id, string Nombre)[] LogrosDef =
    {
        ("sin_reaperturas", "Tres jornadas seguidas sin reaperturas"),
        ("areas_contentas", "Tres o más áreas con 70 % de satisfacción o más"),
    };

    public static int Costo(int nivel) => nivel;

    public static List<FuentePuntos> Fuentes(Estado e, IReadOnlyList<Caso> casos)
    {
        var l = new List<FuentePuntos>();
        foreach (var c in casos)
        {
            var s = e.Casos.GetValueOrDefault(c.Id.ToString());
            if (s is not { Hecho: true }) continue;
            l.Add(new($"Misión {c.Id} resuelta: {c.Titulo}", 1));
            if (c.Pistas.Count > 0 && s.Pistas < c.Pistas.Count) l.Add(new($"Misión {c.Id} sin la última pista", 1));
        }
        if (e.Soporte is { } sp)
        {
            foreach (var k in sp.Xp.Keys.OrderBy(k => k))
            {
                var n = sp.Nivel(k);
                if (n > 0) l.Add(new($"Soporte · {NombreEspecialidad(k)}: nivel {n}", n));
            }
            if (sp.NivelFelicitado > 0) l.Add(new($"Ascensos con Elena ({sp.NivelFelicitado})", 2 * sp.NivelFelicitado));
        }
        foreach (var (id, nombre) in LogrosDef)
            if (e.Hab.Logros.Contains(id)) l.Add(new("Logro: " + nombre, 1));
        return l;
    }

    static string NombreEspecialidad(string k) => k switch
    {
        "redes" => "Redes", "impresoras" => "Impresoras", "hardware" => "Hardware", "seguridad" => "Ciberseguridad",
        "desarrollo" => "Desarrollo", "servidores" => "Servidores", "sistemas" => "Sistemas operativos", _ => k,
    };

    public static int Ganados(Estado e, IReadOnlyList<Caso> casos) => Fuentes(e, casos).Sum(f => f.Puntos);
    public static int Gastados(Estado e) => e.Hab.Niveles.Values.Sum(n => Enumerable.Range(1, Math.Max(0, n)).Sum(Costo));
    public static int Disponibles(Estado e, IReadOnlyList<Caso> casos) => Ganados(e, casos) - Gastados(e);

    /// <summary>Por qué no se puede subir (null si se puede).</summary>
    public static string? Impedimento(Estado e, CatalogoHabilidades cat, IReadOnlyList<Caso> casos, string id)
    {
        var h = cat.Def(id);
        if (h is null) return "Esa habilidad no existe.";
        var n = e.Nivel(id);
        if (n >= h.Maximo) return "Ya está al máximo.";
        foreach (var r in h.Requiere)
            if (e.Nivel(r) < 1) return $"Primero necesitas «{cat.Def(r)?.Nombre ?? r}».";
        if (h.Especialidad is { } esp && h.NivelEspecialidad > 0 && (e.Soporte?.Nivel(esp) ?? 0) < h.NivelEspecialidad)
            return $"Necesitas nivel {h.NivelEspecialidad} en {NombreEspecialidad(esp)} (mesa de ayuda): {DatosSoporte.Niveles[h.NivelEspecialidad].nombre}.";
        var costo = Costo(n + 1);
        var disp = Disponibles(e, casos);
        if (disp < costo) return $"Cuesta {costo} punto{(costo == 1 ? "" : "s")} y tienes {disp}.";
        return null;
    }

    public static bool Mejorar(Estado e, CatalogoHabilidades cat, IReadOnlyList<Caso> casos, string id)
    {
        if (Impedimento(e, cat, casos, id) is not null) return false;
        e.Hab.Niveles[id] = e.Nivel(id) + 1;
        return true;
    }

    /// <summary>Deja el árbol vacío y devuelve los puntos que estaban gastados. Los fragmentos guardados no se borran.</summary>
    public static int Reiniciar(Estado e)
    {
        var g = Gastados(e);
        e.Hab.Niveles.Clear();
        return g;
    }

    /// <summary>Revisa los logros; devuelve los que se acaban de conseguir.</summary>
    public static List<string> RevisarLogros(Estado e)
    {
        var nuevos = new List<string>();
        var s = e.Soporte;
        if (s is null) return nuevos;
        void Dar(string id) { if (!e.Hab.Logros.Contains(id)) { e.Hab.Logros.Add(id); nuevos.Add(id); } }
        var racha = 0;
        foreach (var ev in s.Evaluaciones.OrderBy(x => x.Dia))
        {
            racha = ev.Reabiertos == 0 && ev.Resueltos > 0 ? racha + 1 : 0;
            if (racha >= 3) { Dar("sin_reaperturas"); break; }
        }
        if (s.Reputacion.Count >= 3 && s.Reputacion.Values.All(v => v >= 70)) Dar("areas_contentas");
        return nuevos;
    }

    /// <summary>Efectos del árbol sobre el motor de soporte.</summary>
    public static Modificadores Mods(Estado e, CatalogoHabilidades cat)
    {
        return new Modificadores
        {
            Plazo = 1 + Valor(e, cat, "tiempo"),
            DemoraPedidos = 1 - Valor(e, cat, "proveedor"),
            Reponer = e.Nivel("reposicion") > 0 ? (int)Valor(e, cat, "reposicion") : -1,
        };
    }

    /// <summary>Valor del nivel actual (0 si no la tiene).</summary>
    public static double Valor(Estado e, CatalogoHabilidades cat, string id)
    {
        var n = e.Nivel(id);
        var h = cat.Def(id);
        return n <= 0 || h is null ? 0 : h.Niveles[Math.Min(n, h.Maximo) - 1].Valor;
    }

    /// <summary>Habilidad «Primer vistazo»: qué parte del equipo conviene revisar primero.</summary>
    public static string? PrimerVistazo(CatalogoHabilidades cat, Catalogo soporte, Ticket t)
    {
        var h = cat.Def("primer_vistazo");
        if (h is null || t.Fallas.Count == 0) return null;
        var f = soporte.Fallas.FirstOrDefault(x => x.Id == t.Fallas[0]);
        return f is null ? null : h.Textos.GetValueOrDefault($"{f.Equipo}.{f.Grupo}");
    }

    /// <summary>Habilidad «Lectura de registros»: 2 = error, 1 = advertencia, 0 = normal.</summary>
    public static int Gravedad(string linea)
    {
        var l = linea.ToLowerInvariant();
        if (new[] { "error", "fail", "falló", "fallo", "failed", "critical", "crítico", "denied", "denegado", "expired", "venció", "vencido", "no space", "lleno", "bloque", "intrus", "desconocido", "refused" }.Any(l.Contains)) return 2;
        if (new[] { "warn", "advertencia", "aviso", "reintent", "retry", "lento", "timeout", "espera", "pendiente", "inactive", "inactivo", "extranjero", "otro país" }.Any(l.Contains)) return 1;
        return 0;
    }

    /// <summary>Ticket que conviene atender primero (habilidad «Priorizar»): mayor prioridad y menos tiempo restante.</summary>
    public static Ticket? MasUrgente(DatosSoporte s) => Urgencia(s).FirstOrDefault();

    public static IEnumerable<Ticket> Urgencia(DatosSoporte s) =>
        s.Abiertos.Where(t => t.Estado != EstadoTicket.Escalado && t.Estado != EstadoTicket.Pendiente)
            .OrderByDescending(t => OrdenPrioridad(t.Prioridad))
            .ThenBy(t => t.ObjetivoMin - t.Transcurrido(s.Dia, s.Minuto));

    static int OrdenPrioridad(string p) => p switch { "critica" => 3, "alta" => 2, "media" => 1, _ => 0 };
}
