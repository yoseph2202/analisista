using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Analisista.Core.Soporte;

/// <summary>
/// Simula un programa interno de Desarrollo: «reporte_metas.py», un script de Python que lee las metas de un CSV
/// con pandas, consulta las ventas en una base SQLite y calcula el avance por región. Cada línea editable
/// guarda su texto en el estado ("cod.l2", "cod.l4"...): el simulador «ejecuta» el script con esas líneas y
/// devuelve lo mismo que daría Python (el error con su traza, o la tabla) y corre sus pruebas automáticas.
/// Todo es determinista y sin instalar nada: los datos son ficticios.
/// </summary>
public sealed class SimCodigo : ISimulador
{
    public string Tipo => "codigo";

    public const string Archivo = "reporte_metas.py";
    // líneas correctas
    public const string Import = "import pandas as pd";
    public const string Ruta = "datos/metas_2026.csv";
    public const string Lectura = "pd.read_csv(ARCHIVO, sep=\";\")";
    public const string Conversion = "pd.to_numeric(metas[\"meta\"].str.replace(\",\", \".\"))";
    public const string Fecha = "2026-12-01";
    public const string Join = "ON v.cliente_id = c.id";
    public const string Where = "\"WHERE v.fecha >= ? GROUP BY c.region\", con, params=(desde,))";
    public const string WhereFString = "f\"WHERE v.fecha >= '{desde}' GROUP BY c.region\", con)";
    public const string Columna = "region";
    public const string Division = "/";

    static readonly (string region, double vendido, double meta, double meta2025)[] Datos =
    {
        ("Lima", 48210.50, 50000, 45000), ("Arequipa", 21480.00, 20000, 22000), ("Trujillo", 15320.75, 18000, 15000),
        ("Cusco", 9875.20, 12000, 9000), ("Piura", 11040.00, 10000, 12500),
    };
    // lo que sale con el JOIN por la columna equivocada (v.id = c.id): unas pocas ventas sueltas
    static readonly double[] VendidoJoinMal = { 3120.00, 1850.40, 960.00, 2210.10, 640.00 };
    // desde el 12 de enero: casi todo el año
    static readonly double[] VendidoAnio = { 512340.80, 238120.10, 170450.00, 101230.60, 119870.30 };

    public void Preparar(EstadoEquipo e) { }

    /// <summary>Las líneas del script tal como están ahora (número, texto, ¿se puede editar?, clave).</summary>
    public static List<(int n, string texto, string? clave)> Lineas(EstadoEquipo e) => new()
    {
        (1, "import sqlite3", null),
        (2, e["cod.l2"], "cod.l2"),
        (3, "", null),
        (4, $"ARCHIVO = \"{e["cod.l4"]}\"", "cod.l4"),
        (5, $"metas = {e["cod.l5"]}", "cod.l5"),
        (6, $"metas[\"meta\"] = {e["cod.l6"]}", "cod.l6"),
        (7, "", null),
        (8, $"desde = \"{e["cod.l8"]}\"   # fecha de inicio del reporte", "cod.l8"),
        (9, "con = sqlite3.connect(\"datos/empresa.db\")", null),
        (10, "ventas = pd.read_sql_query(", null),
        (11, "    \"SELECT c.region, SUM(v.monto) AS vendido \"", null),
        (12, $"    \"FROM ventas v JOIN clientes c {e["cod.l12"]} \"", "cod.l12"),
        (13, "    " + e["cod.l13"], "cod.l13"),
        (14, "", null),
        (15, $"reporte = ventas.merge(metas, on=\"{e["cod.l15"]}\")", "cod.l15"),
        (16, $"reporte[\"avance\"] = reporte[\"vendido\"] {e["cod.l16"]} reporte[\"meta\"] * 100", "cod.l16"),
        (17, "print(reporte.round(1).to_string(index=False))", null),
    };

    public sealed record Corrida(bool Ok, string Salida, List<(string region, double vendido, double meta, double avance)> Filas, int? LineaError);

    static string Traza(int linea, string codigo, string error) =>
        $"Traceback (most recent call last):\n  File \"{Archivo}\", line {linea}, in <module>\n    {codigo.Trim()}\n{error}";

    /// <summary>Ejecuta el script con las líneas actuales: devuelve la salida de la consola.</summary>
    public static Corrida Ejecutar(EstadoEquipo e)
    {
        var l = Lineas(e).ToDictionary(x => x.n, x => x.texto);
        Corrida Error(int n, string err) => new(false, Traza(n, l[n], err), new(), n);

        if (e["cod.l2"] != Import) return Error(5, "NameError: name 'pd' is not defined");
        if (e["cod.l4"] == "datos/meta_2026.csv") return Error(5, "FileNotFoundError: [Errno 2] No such file or directory: 'datos/meta_2026.csv'");
        var sepMal = e["cod.l5"] != Lectura;
        if (sepMal) return Error(6, "KeyError: 'meta'");
        if (e["cod.l6"] == "metas[\"meta\"].astype(int)") return Error(6, "ValueError: invalid literal for int() with base 10: '50000,00'");
        if (e["cod.l6"] == "pd.to_numeric(metas[\"meta\"])") return Error(6, "ValueError: Unable to parse string \"50000,00\" at position 0");
        if (e["cod.l12"] == "ON v.cliente_id = c.region") return Error(10, "pandas.errors.DatabaseError: Execution failed on sql: datatype mismatch");
        var vacio = e["cod.l8"] == "01/12/2026";
        if (!vacio && e["cod.l15"] != Columna) return Error(15, $"KeyError: '{e["cod.l15"]}'");
        if (!vacio && e["cod.l6"] == "metas[\"meta\"]") return Error(16, $"TypeError: unsupported operand type(s) for {e["cod.l16"]}: 'float' and 'str'");
        if (vacio)
            return new(true, "Empty DataFrame\nColumns: [region, vendido, meta, avance]\nIndex: []", new(), null);

        var filas = new List<(string, double, double, double)>();
        for (var i = 0; i < Datos.Length; i++)
        {
            var d = Datos[i];
            var vendido = e["cod.l12"] == "ON v.id = c.id" ? VendidoJoinMal[i] : e["cod.l8"] == "2026-01-12" ? VendidoAnio[i] : d.vendido;
            var meta = e["cod.l4"] == "datos/metas_2025.csv" ? d.meta2025 : d.meta;
            var avance = e["cod.l16"] == "//" ? System.Math.Floor(vendido / meta) * 100 : vendido / meta * 100;
            filas.Add((d.region, vendido, meta, avance));
        }
        var inv = CultureInfo.InvariantCulture;
        var txt = "  region   vendido     meta  avance\n" + string.Join("\n", filas.Select(f =>
            $"{f.Item1,8} {f.Item2.ToString("0.0", inv),9} {f.Item3.ToString("0.0", inv),8} {f.Item4.ToString("0.0", inv),7}"));
        return new(true, txt, filas, null);
    }

    /// <summary>Pruebas automáticas del proyecto (como pytest): nombre, ¿pasa?, explicación si falla.</summary>
    public static List<(string nombre, bool ok, string detalle)> Pruebas(EstadoEquipo e)
    {
        var c = Ejecutar(e);
        var lima = c.Filas.FirstOrDefault(f => f.region == "Lima");
        var r = new List<(string, bool, string)>
        {
            ("test_termina_sin_errores", c.Ok, c.LineaError is { } n ? $"el script se cae en la línea {n}" : ""),
            ("test_una_fila_por_region", c.Ok && c.Filas.Count == 5, c.Ok ? $"esperaba 5 regiones y salieron {c.Filas.Count}" : "no llegó a terminar"),
            ("test_vendido_lima", c.Ok && System.Math.Abs(lima.vendido - 48210.5) < 0.01, c.Ok && c.Filas.Count > 0 ? $"Lima debería sumar 48210.5 y salió {lima.vendido.ToString("0.0", CultureInfo.InvariantCulture)}" : "no hay fila de Lima"),
            ("test_avance_lima", c.Ok && System.Math.Abs(lima.avance - 96.421) < 0.01, c.Ok && c.Filas.Count > 0 ? $"el avance de Lima debería ser 96.4 % y salió {lima.avance.ToString("0.0", CultureInfo.InvariantCulture)} %" : "no hay fila de Lima"),
            ("test_consulta_con_parametros", e["cod.l13"] == Where, "la consulta arma el SQL pegando texto (riesgo de inyección SQL)"),
        };
        return r;
    }

    public List<string> Problemas(EstadoEquipo e)
    {
        var r = new List<string>();
        var c = Ejecutar(e);
        if (!c.Ok) r.Add($"El script se cae en la línea {c.LineaError}: {c.Salida.Split('\n').Last()}");
        else
        {
            if (c.Filas.Count == 0) r.Add("El reporte sale vacío.");
            else
            {
                var lima = c.Filas.First(f => f.region == "Lima");
                if (System.Math.Abs(lima.vendido - 48210.5) > 0.01) r.Add("Los montos vendidos no cuadran con las ventas del mes.");
                if (System.Math.Abs(lima.avance - 96.421) > 0.01) r.Add("El porcentaje de avance sale mal.");
            }
        }
        if (e["cod.l13"] != Where) r.Add("La consulta SQL pega el texto de la fecha: es vulnerable a inyección SQL.");
        return r;
    }

    public string? Calcular(string nombre, EstadoEquipo e) => nombre switch
    {
        "cod_corre" => Ejecutar(e).Ok ? "si" : "no",
        _ => null,
    };

    public bool Regla(string regla, string valor, EstadoEquipo e) => false;

    public string Especial(string especial, EstadoEquipo e, IReadOnlyDictionary<string, string> p) => "";

    // ---------- lo que se ve con las herramientas ----------

    public const string Carpeta = "datos/\n  empresa.db          2,4 MB   (base SQLite: ventas, clientes)\n  metas_2025.csv      1 KB     (metas del año pasado)\n  metas_2026.csv      1 KB     (metas de este año)\n" + Archivo + "\npruebas/test_reporte.py";

    public static string Csv(string ruta) => ruta switch
    {
        "datos/metas_2025.csv" => "region;meta\nLima;45000,00\nArequipa;22000,00\nTrujillo;15000,00\nCusco;9000,00\nPiura;12500,00",
        "datos/metas_2026.csv" => "region;meta\nLima;50000,00\nArequipa;20000,00\nTrujillo;18000,00\nCusco;12000,00\nPiura;10000,00",
        _ => $"cat: {ruta}: No existe el archivo o el directorio",
    };

    public const string Tablas =
        "sqlite> .schema\nCREATE TABLE clientes (id INTEGER PRIMARY KEY, nombre TEXT, region TEXT);\nCREATE TABLE ventas (id INTEGER PRIMARY KEY, cliente_id INTEGER REFERENCES clientes(id),\n                     fecha TEXT,  -- formato AAAA-MM-DD, por ejemplo 2026-12-05\n                     monto REAL);\nsqlite> SELECT * FROM ventas LIMIT 3;\n1041|208|2026-12-01|350.5\n1042|17|2026-12-01|1200.0\n1043|208|2026-12-02|89.9";
}
