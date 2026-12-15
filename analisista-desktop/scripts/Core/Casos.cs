using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Analisista.Core;

/// <summary>Una respuesta esperada: un número (con tolerancia) o un texto.</summary>
public readonly record struct Esperado(bool EsNumero, double Numero, string Texto)
{
    public static Esperado De(JsonElement e) => e.ValueKind == JsonValueKind.Number
        ? new Esperado(true, e.GetDouble(), "")
        : new Esperado(false, 0, e.ToString());
    public override string ToString() => EsNumero ? Numero.ToString(System.Globalization.CultureInfo.InvariantCulture) : Texto;
}

public sealed class BonusRecomendacion
{
    public List<string> DebeMencionar { get; init; } = new();
    public int Puntos { get; init; }
}

/// <summary>Un caso (misión) tal como viene en data/cases.json, sin cambios respecto del juego HTML.</summary>
public sealed class Caso
{
    public int Id { get; init; }
    public string Narracion { get; init; } = "";
    public string Titulo { get; init; } = "";
    public string Cliente { get; init; } = "";
    public string TipoDatos { get; init; } = "";
    public string Fuente { get; init; } = "";
    public string Archivo { get; init; } = "";
    public string Ticket { get; init; } = "";
    public List<string> Leccion { get; init; } = new();
    public string CodigoInicial { get; init; } = "";
    public List<string> Pistas { get; init; } = new();
    public string Solucion { get; init; } = "";
    public Dictionary<string, Esperado> Respuestas { get; init; } = new();
    public Dictionary<string, double> Tolerancia { get; init; } = new();
    public BonusRecomendacion? Bonus { get; init; }
    public string Felicitacion { get; init; } = "";
}

/// <summary>Lee los casos desde el texto JSON (independiente de Godot, para poder probarlo).</summary>
public static class RepositorioCasos
{
    public static List<Caso> Leer(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var lista = new List<Caso>();
        foreach (var c in doc.RootElement.EnumerateArray())
        {
            string S(string k) => c.TryGetProperty(k, out var v) ? v.GetString() ?? "" : "";
            List<string> L(string k) => c.TryGetProperty(k, out var v) ? v.EnumerateArray().Select(x => x.GetString() ?? "").ToList() : new();
            var caso = new Caso
            {
                Id = c.GetProperty("id").GetInt32(),
                Narracion = S("narracion"), Titulo = S("titulo"), Cliente = S("cliente"), TipoDatos = S("tipo_datos"),
                Fuente = S("fuente"), Archivo = S("archivo"), Ticket = S("ticket"), Leccion = L("leccion"),
                CodigoInicial = S("codigo_inicial"), Pistas = L("pistas"), Solucion = S("solucion"), Felicitacion = S("felicitacion"),
                Respuestas = c.GetProperty("respuestas").EnumerateObject().ToDictionary(p => p.Name, p => Esperado.De(p.Value)),
                Tolerancia = c.TryGetProperty("tolerancia", out var t)
                    ? t.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble()) : new(),
                Bonus = c.TryGetProperty("bonus_recomendacion", out var b)
                    ? new BonusRecomendacion
                    {
                        DebeMencionar = b.GetProperty("debe_mencionar").EnumerateArray().Select(x => x.GetString() ?? "").ToList(),
                        Puntos = b.GetProperty("puntos").GetInt32()
                    }
                    : null,
            };
            lista.Add(caso);
        }
        if (lista.Count == 0) throw new InvalidOperationException("cases.json no tiene casos");
        return lista.OrderBy(x => x.Id).ToList();
    }
}
