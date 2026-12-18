using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Analisista.Core.Soporte;

/// <summary>
/// Estado interno simulado de un equipo: pares clave → valor (todo texto, para que se guarde tal cual en la
/// partida y el catálogo lo pueda describir). Las variantes elegidas por la semilla quedan como "var.nombre".
/// </summary>
public sealed class EstadoEquipo
{
    [JsonPropertyName("v")] public Dictionary<string, string> V { get; set; } = new();

    [JsonIgnore]
    public string this[string k]
    {
        get => V.TryGetValue(k, out var v) ? v : "";
        set => V[k] = value;
    }

    public int Int(string k) => int.TryParse(this[k], NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
    public bool Es(string k, string valor) => this[k] == valor;

    public EstadoEquipo Copia() => new() { V = new Dictionary<string, string>(V) };

    static readonly Regex Llave = new(@"\{([a-zA-Z0-9_.]+)\}", RegexOptions.Compiled);

    /// <summary>Reemplaza {nombre} por: el parámetro de la acción, una clave del estado o una variante ("var.nombre").</summary>
    public string Sustituir(string plantilla, IReadOnlyDictionary<string, string>? parametros = null)
    {
        for (var vuelta = 0; vuelta < 3 && plantilla.Contains('{'); vuelta++)
            plantilla = Llave.Replace(plantilla, m =>
            {
                var n = m.Groups[1].Value;
                if (parametros is not null && parametros.TryGetValue(n, out var p)) return p;
                if (V.TryGetValue(n, out var v)) return v;
                if (V.TryGetValue("var." + n, out var w)) return w;
                return m.Value;
            });
        return plantilla;
    }

    /// <summary>
    /// ¿Se cumple la condición? Valor: "x" igual, "!x" distinto, "!" no vacío, ">n" ">=n" "&lt;n" "&lt;=n" números,
    /// "@regla" regla del simulador (por ejemplo @dns_valido). Una clave que empieza con @ es un dato calculado
    /// por el simulador (por ejemplo @pc_sale).
    /// </summary>
    public bool Cumple(string clave, string condicion, ISimulador sim)
    {
        var actual = clave.StartsWith('@') ? sim.Calcular(clave[1..], this) ?? "" : this[clave];
        condicion = Sustituir(condicion);
        if (condicion.StartsWith('@')) return sim.Regla(condicion[1..], actual, this);
        if (condicion == "!") return actual.Length > 0;
        if (condicion.StartsWith(">=") || condicion.StartsWith("<=") || condicion.StartsWith('>') || condicion.StartsWith('<'))
        {
            var op = condicion.StartsWith(">=") || condicion.StartsWith("<=") ? condicion[..2] : condicion[..1];
            if (!double.TryParse(condicion[op.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return false;
            if (!double.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var a)) return false;
            return op switch { ">=" => a >= n, "<=" => a <= n, ">" => a > n, _ => a < n };
        }
        if (condicion.StartsWith('!')) return actual != condicion[1..];
        return actual == condicion;
    }

    public bool CumpleTodo(IReadOnlyDictionary<string, string> condiciones, ISimulador sim) => condiciones.All(c => Cumple(c.Key, c.Value, sim));
}

/// <summary>Lo que cada tipo de equipo sabe simular: si funciona, sus datos calculados y sus acciones especiales.</summary>
public interface ISimulador
{
    string Tipo { get; }
    /// <summary>Completa valores derivados después de elegir las variantes.</summary>
    void Preparar(EstadoEquipo e);
    /// <summary>Qué no funciona, en lenguaje simple. Vacío = el equipo funciona.</summary>
    List<string> Problemas(EstadoEquipo e);
    /// <summary>Datos calculados (para condiciones "@clave").</summary>
    string? Calcular(string nombre, EstadoEquipo e);
    /// <summary>Reglas de validación (para valores "@regla").</summary>
    bool Regla(string regla, string valor, EstadoEquipo e);
    /// <summary>Acciones con lógica propia. Devuelve el mensaje para el jugador.</summary>
    string Especial(string especial, EstadoEquipo e, IReadOnlyDictionary<string, string> p);
    /// <summary>Se llama después de cada acción (consecuencias físicas, como la pila agotada al desenchufar).</summary>
    void Despues(EstadoEquipo e) { }
}

/// <summary>Direcciones IPv4 (solo lo necesario para simular una red de oficina).</summary>
public static class Ip
{
    public static bool Valida(string s) => Parse(s) is not null;

    public static uint? Parse(string s)
    {
        var p = s.Trim().Split('.');
        if (p.Length != 4) return null;
        uint r = 0;
        foreach (var x in p)
        {
            if (x.Length == 0 || x.Length > 3 || !x.All(char.IsDigit) || !int.TryParse(x, out var n) || n > 255) return null;
            r = (r << 8) | (uint)n;
        }
        return r;
    }

    public static bool MascaraValida(string s)
    {
        if (Parse(s) is not uint m || m == 0) return false;
        var inv = ~m;
        return (inv & (inv + 1)) == 0;   // unos seguidos de ceros
    }

    public static bool MismaRed(string a, string mascara, string b) =>
        Parse(a) is uint x && Parse(b) is uint y && Parse(mascara) is uint m && (x & m) == (y & m);

    /// <summary>Normaliza "192.168.001.07" a "192.168.1.7".</summary>
    public static string Normal(string s) => Parse(s) is uint v ? $"{v >> 24}.{(v >> 16) & 255}.{(v >> 8) & 255}.{v & 255}" : s.Trim();
}
