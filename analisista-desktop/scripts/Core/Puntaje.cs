using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Analisista.Core;

/// <summary>Texto con formato BBCode para RichTextLabel de Godot.</summary>
public static class Bb
{
    /// <summary>Escapa corchetes para que el texto del jugador no se interprete como formato.</summary>
    public static string Esc(string s) => (s ?? "").Replace("[", "[lb]");
    public static string Code(string s) => "[code]" + Esc(s) + "[/code]";
    public static string B(string s) => "[b]" + Esc(s) + "[/b]";
}

public sealed record ItemRevision(string Clave, bool Ok, string Mensaje);
public sealed record FilaPuntos(string Concepto, int Puntos);

public sealed class ResultadoRevision
{
    public enum Tipo { YaResueltoBien, YaResueltoConDiferencias, Incompleto, Correcto }
    public Tipo Resultado { get; init; }
    public string Titulo { get; init; } = "";
    public List<ItemRevision> Items { get; init; } = new();
    public List<FilaPuntos> Filas { get; init; } = new();
    public int PuntosCaso { get; init; }
    public int CargoAntes { get; init; }
    public int CargoDespues { get; init; }
    public bool Ascenso => CargoDespues > CargoAntes;
}

/// <summary>Sistema de puntos y revisión de respuestas. Es una copia fiel del juego HTML.</summary>
public static class Puntaje
{
    public static readonly (string Nombre, int Desde)[] Cargos =
    {
        ("Practicante", 0), ("Analista Junior", 300), ("Analista", 800), ("Analista Senior", 1500), ("Líder de analítica", 2500)
    };

    public const int PuntosCaso = 100;
    public const int PuntosCasoConUltimaPista = 70;
    public const int BonusALaPrimera = 10;
    public const int PistasGratis = 2;

    public static int CargoDe(int puntos)
    {
        var i = 0;
        for (var k = 0; k < Cargos.Length; k++) if (puntos >= Cargos[k].Desde) i = k;
        return i;
    }

    /// <summary>Quita tildes, espacios de los lados y pasa a minúsculas (norm() del HTML).</summary>
    public static string Norm(string s)
    {
        var d = (s ?? "").Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var ch in d)
            if (ch < '̀' || ch > 'ͯ') sb.Append(ch);
        return sb.ToString().Trim().ToLowerInvariant();
    }

    /// <summary>Convierte un valor de Python (llegado como JSON) a texto, como String(v) en JavaScript.</summary>
    static string ComoTexto(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.String => v.GetString() ?? "",
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => "null",
        JsonValueKind.Number => FormatearNumero(v.GetDouble()),
        _ => v.ToString()
    };

    public static string FormatearNumero(double n) =>
        n == Math.Floor(n) && Math.Abs(n) < 1e15 ? ((long)n).ToString(CultureInfo.InvariantCulture) : n.ToString("R", CultureInfo.InvariantCulture);

    public static ItemRevision Compara(Caso c, string k, JsonElement? dado, Esperado esperado)
    {
        if (dado is null || dado.Value.ValueKind == JsonValueKind.Undefined)
            return new(k, false, $"Todavía no creaste {Bb.Code(k)}. Escribe una línea como {Bb.Code(k + " = ...")}");
        var d = dado.Value;
        if (d.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
            return new(k, false, $"{Bb.Code(k)} guarda una tabla completa; aquí se espera un solo valor.");
        if (esperado.EsNumero)
        {
            double n;
            switch (d.ValueKind)
            {
                case JsonValueKind.Number: n = d.GetDouble(); break;
                case JsonValueKind.True: n = 1; break;
                case JsonValueKind.False: case JsonValueKind.Null: n = 0; break;
                default:
                    var t = (d.GetString() ?? "").Replace(" ", "").Replace(",", "").Replace("%", "");
                    if (t.Length == 0) n = 0;   // Number('') es 0 en JavaScript
                    else if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out n)) n = double.NaN;
                    break;
            }
            if (double.IsNaN(n))
                return new(k, false, $"{Bb.Code(k)} debería ser un número, y es {Bb.Code(ComoTexto(d))}.");
            var tol = c.Tolerancia.TryGetValue(k, out var tt) ? tt : Math.Max(0.01, Math.Abs(esperado.Numero) * 1e-6);
            return Math.Abs(n - esperado.Numero) <= tol
                ? new(k, true, "")
                : new(k, false, $"{Bb.Code(k)} vale {Bb.Code(FormatearNumero(n))}, y todavía no es la respuesta. Revisa los pasos anteriores.");
        }
        return Norm(ComoTexto(d)) == Norm(esperado.Texto)
            ? new(k, true, "")
            : new(k, false, $"{Bb.Code(k)} vale {Bb.Code(ComoTexto(d))}, y todavía no es la respuesta. Si es un nombre, revisa que lo copiaste del resultado.");
    }

    /// <summary>
    /// Revisa las variables respuesta_* (y recomendacion) que dejó el código del jugador.
    /// Modifica el estado igual que el HTML: suma intentos, marca el caso como hecho y guarda sus puntos.
    /// </summary>
    public static ResultadoRevision Revisar(Estado e, Caso c, IReadOnlyDictionary<string, JsonElement> vars)
    {
        var s = e.Est(c.Id);
        var items = c.Respuestas.Select(kv => Compara(c, kv.Key, vars.TryGetValue(kv.Key, out var v) ? v : null, kv.Value)).ToList();
        var todo = items.All(x => x.Ok);
        if (s.Hecho)
            return new ResultadoRevision
            {
                Resultado = todo ? ResultadoRevision.Tipo.YaResueltoBien : ResultadoRevision.Tipo.YaResueltoConDiferencias,
                Titulo = todo ? "Sigue estando correcto" : "Ya resolviste este caso antes",
                Items = items
            };
        s.Intentos++;
        if (!todo)
            return new ResultadoRevision
            {
                Resultado = ResultadoRevision.Tipo.Incompleto,
                Titulo = items.Any(x => x.Ok) ? "¡Vas bien! Te falta poco" : "Todavía no, pero vas por buen camino",
                Items = items
            };
        var antes = CargoDe(e.Total());
        var filas = new List<FilaPuntos>
        {
            s.Pistas >= 3 ? new("Caso resuelto (con la última pista)", PuntosCasoConUltimaPista) : new("Caso resuelto", PuntosCaso)
        };
        if (s.Intentos == 1) filas.Add(new("Bonus: a la primera", BonusALaPrimera));
        if (c.Bonus is { } b)
        {
            var okRec = vars.TryGetValue("recomendacion", out var rec) && rec.ValueKind == JsonValueKind.String
                        && !(rec.GetString() ?? "").Contains("___")
                        && b.DebeMencionar.All(p => Norm(rec.GetString()!).Contains(Norm(p)));
            filas.Add(okRec ? new("Bonus: buena recomendación", b.Puntos)
                            : new("Bonus de recomendación (menciona el país en tu recomendación)", 0));
        }
        s.Puntos = filas.Sum(f => f.Puntos);
        s.Hecho = true;
        return new ResultadoRevision
        {
            Resultado = ResultadoRevision.Tipo.Correcto, Titulo = "¡Correcto!", Items = items, Filas = filas,
            PuntosCaso = s.Puntos, CargoAntes = antes, CargoDespues = CargoDe(e.Total())
        };
    }

    /// <summary>Texto bajo el botón de pistas (pintarPistas del HTML).</summary>
    public static string InfoPistas(Caso c, EstadoCaso s)
    {
        var n = s.Pistas;
        if (s.Hecho) return "";
        return n < 2 ? (n == 0 ? "Las dos primeras pistas son gratis." : "Te queda 1 pista gratis.")
            : n == 2 ? "La última pista casi te da la solución: si la pides, este caso vale 70 puntos en lugar de 100."
            : "Usaste las tres pistas: este caso vale 70 puntos. ¡Igual vale la pena terminarlo!";
    }
}
