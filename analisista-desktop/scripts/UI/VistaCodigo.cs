using System.Linq;
using Analisista.Core.Soporte;
using Godot;

namespace Analisista.UI;

/// <summary>
/// El puesto de Desarrollo: un editor con «reporte_metas.py» (Python + pandas + SQLite), una terminal para
/// ejecutarlo y correr las pruebas, y los archivos del proyecto. Las líneas que se pueden corregir se
/// resaltan al pasar el ratón; al hacer clic se elige cómo reescribirlas.
/// </summary>
public partial class VistaCodigo : VistaEquipo
{
    static readonly Color Fondo = new("#1e1f22"), Barra = new("#2b2d31"), Texto1 = new("#dcdfe4"), Num = new("#6b7280");
    static readonly Color Clave = new("#c678dd"), Cadena = new("#98c379"), Coment = new("#7f848e"), Rojo = new("#ff6b6b"), Verde = new("#4cd98a");
    string _salida = "Escribe o corrige el código y pulsa «Ejecutar». Las pruebas dicen si el resultado es el correcto.";
    int? _lineaError;
    bool _salidaOk = true;

    const float X0 = 205, Y0 = 82, Alto = 19.5f;

    protected override void Dibujar()
    {
        var e = E;
        Caja(new Rect2(Vector2.Zero, Lienzo), Fondo);
        // barra superior con pestaña y botones
        Caja(new Rect2(0, 0, 1000, 40), Barra);
        Caja(new Rect2(190, 6, 190, 34), Fondo);
        Texto(new Vector2(204, 29), SimCodigo.Archivo, 14, Texto1, Tema.Mono);
        var ejecutar = new Rect2(700, 7, 130, 27);
        Caja(ejecutar, new Color("#2f7d4f"));
        Texto(ejecutar.Position + new Vector2(14, 19), "▶  Ejecutar", 14, Colors.White, Tema.Bold);
        Agregar(ejecutar, "Ejecutar el script", ("python reporte_metas.py", Ejecutar));
        var pruebas = new Rect2(840, 7, 145, 27);
        Caja(pruebas, new Color("#3b5bdb"));
        Texto(pruebas.Position + new Vector2(14, 19), "✓  Correr pruebas", 14, Colors.White, Tema.Bold);
        Agregar(pruebas, "Correr las pruebas", ("pytest pruebas/", CorrerPruebas));

        // explorador de archivos
        Caja(new Rect2(0, 40, 190, 580), new Color("#232428"));
        Texto(new Vector2(12, 64), "PROYECTO", 12, Num, Tema.Bold);
        var archivos = new (string nombre, int sangria, System.Action? ver)[]
        {
            ("datos/", 0, () => Taller.Observar("Carpeta del proyecto", SimCodigo.Carpeta)),
            ("empresa.db", 1, () => Taller.Observar("Tablas de empresa.db (SQLite)", SimCodigo.Tablas)),
            ("metas_2025.csv", 1, () => Taller.Observar("datos/metas_2025.csv", SimCodigo.Csv("datos/metas_2025.csv"))),
            ("metas_2026.csv", 1, () => Taller.Observar("datos/metas_2026.csv", SimCodigo.Csv("datos/metas_2026.csv"))),
            ("pruebas/", 0, () => Taller.Observar("pruebas/test_reporte.py", "Cinco pruebas: que el script termine sin errores, una fila por región, el total vendido de Lima, su porcentaje de avance y que la consulta use parámetros.")),
            (SimCodigo.Archivo, 0, null),
        };
        for (var i = 0; i < archivos.Length; i++)
        {
            var (nombre, sangria, ver) = archivos[i];
            var r = new Rect2(6, 74 + i * 26, 178, 24);
            if (ver is null) Caja(r, new Color("#34363c"));
            Texto(r.Position + new Vector2(8 + sangria * 16, 17), (nombre.EndsWith('/') ? "▸ " : "  ") + nombre, 13, ver is null ? Colors.White : Texto1, Tema.Mono);
            if (ver is not null) Agregar(r, nombre, ("Abrir", ver));
        }

        // editor
        var lineas = SimCodigo.Lineas(e);
        var cat = Game.MesaAyuda.Motor.Cat;
        foreach (var (n, txt, clave) in lineas)
        {
            var y = Y0 + (n - 1) * Alto;
            if (_lineaError == n) DrawRect(new Rect2(X0 - 8, y - 15, 790, Alto), new Color(1, 0.3f, 0.3f, 0.18f));
            Texto(new Vector2(X0 - 6, y), n.ToString(), 13, Num, Tema.Mono, HorizontalAlignment.Right, 30);
            Codigo(new Vector2(X0 + 40, y), txt);
            if (clave is null) continue;
            var accion = cat.Acciones.FirstOrDefault(a => a.Id == "cod_linea" + n);
            var ops = accion?.Opciones("valor");
            if (ops is null) continue;
            var r = new Rect2(X0 + 34, y - 15, 750, Alto);
            var z = Agregar(r, $"Línea {n} (clic para reescribirla)");
            foreach (var op in ops)
            {
                var copia = e.Copia();
                copia[clave] = op;
                var nueva = SimCodigo.Lineas(copia).First(l => l.n == n).texto.Trim();
                var valor = op;
                z.Opciones.Add(((op == e[clave] ? "• " : "   ") + nueva, () => { if (valor != E[clave]) Taller.Hacer("cod_linea" + n, P(("valor", valor))); }));
            }
        }

        // terminal
        var term = new Rect2(190, 430, 810, 190);
        Caja(term, new Color("#141517"));
        Caja(new Rect2(term.Position, new Vector2(term.Size.X, 24)), Barra);
        Texto(term.Position + new Vector2(10, 17), "TERMINAL", 12, Num, Tema.Bold);
        var lineasSalida = _salida.Split('\n');
        for (var i = 0; i < lineasSalida.Length && i < 8; i++)
        {
            var l = lineasSalida[i];
            var c = l.StartsWith("PASÓ") ? Verde : l.StartsWith("FALLÓ") || (!_salidaOk && i == lineasSalida.Length - 1) ? Rojo : Texto1;
            Texto(term.Position + new Vector2(12, 44 + i * 19), l.Length > 92 ? l[..92] + "…" : l, 13, c, Tema.Mono);
        }
    }

    /// <summary>Colorea un poco la sintaxis: palabras clave, textos entre comillas y comentarios.</summary>
    void Codigo(Vector2 p, string linea)
    {
        var f = Tema.Mono;
        const int tam = 14;
        var x = p.X;
        var i = 0;
        while (i < linea.Length)
        {
            string trozo;
            Color c;
            if (linea[i] == '#') { trozo = linea[i..]; c = Coment; }
            else if (linea[i] == '"' || linea[i] == '\'' || (linea[i] == 'f' && i + 1 < linea.Length && linea[i + 1] == '"'))
            {
                var ini = linea[i] == 'f' ? i + 1 : i;
                var fin = linea.IndexOf(linea[ini], ini + 1);
                fin = fin < 0 ? linea.Length - 1 : fin;
                trozo = linea[i..(fin + 1)];
                c = Cadena;
            }
            else
            {
                var fin = i;
                while (fin < linea.Length && linea[fin] != '"' && linea[fin] != '#' && linea[fin] != '\'' && !(linea[fin] == 'f' && fin + 1 < linea.Length && linea[fin + 1] == '"' && (fin == 0 || !char.IsLetterOrDigit(linea[fin - 1])))) fin++;
                if (fin == i) fin++;
                trozo = linea[i..fin];
                c = Texto1;
                // palabras clave
                foreach (var w in trozo.Split(' '))
                {
                    var col = w is "import" or "as" or "from" ? Clave : c;
                    DrawString(f, new Vector2(x, p.Y), w, HorizontalAlignment.Left, -1, tam, col);
                    x += f.GetStringSize(w + " ", HorizontalAlignment.Left, -1, tam).X;
                }
                x -= f.GetStringSize(" ", HorizontalAlignment.Left, -1, tam).X;
                i += trozo.Length;
                continue;
            }
            DrawString(f, new Vector2(x, p.Y), trozo, HorizontalAlignment.Left, -1, tam, c);
            x += f.GetStringSize(trozo, HorizontalAlignment.Left, -1, tam).X;
            i += trozo.Length;
        }
    }

    void Ejecutar()
    {
        var c = SimCodigo.Ejecutar(E);
        _salida = "$ python reporte_metas.py\n" + c.Salida;
        _lineaError = c.LineaError;
        _salidaOk = c.Ok;
        Taller.Observar("Ejecutar reporte_metas.py", c.Ok ? c.Salida : c.Salida.Split('\n').Last() + $" (línea {c.LineaError})", !c.Ok);
    }

    void CorrerPruebas()
    {
        var p = SimCodigo.Pruebas(E);
        var c = SimCodigo.Ejecutar(E);
        _lineaError = c.LineaError;
        _salidaOk = p.All(x => x.ok);
        _salida = "$ pytest pruebas/\n" + string.Join("\n", p.Select(x => x.ok ? $"PASÓ   {x.nombre}" : $"FALLÓ  {x.nombre}: {x.detalle}")) + $"\n{p.Count(x => x.ok)} de {p.Count} pruebas pasan";
        Taller.Observar("Correr las pruebas", string.Join("\n", p.Select(x => (x.ok ? "✓ " : "✗ ") + x.nombre + (x.ok ? "" : ": " + x.detalle))), !_salidaOk);
    }

    public override void Herramientas(VBoxContainer v)
    {
        v.AddChild(Taller.Titulo("Probar"));
        v.AddChild(Taller.Fila(
            Taller.Boton("▶ Ejecutar el script", Ejecutar, "Corre reporte_metas.py y muestra la salida o el error."),
            Taller.Boton("✓ Correr las pruebas", CorrerPruebas, "Cinco pruebas automáticas que dicen si el resultado es el correcto.")));
        v.AddChild(Taller.Titulo("Última salida de la terminal"));
        v.AddChild(Taller.CajaConsola(Taller.Consola(_salida)));
        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo("Archivos del proyecto"));
        v.AddChild(Taller.CajaConsola(Taller.Consola(SimCodigo.Carpeta)));
        v.AddChild(Taller.Fila(
            Taller.Boton("Ver metas_2026.csv", () => Taller.Observar("datos/metas_2026.csv", SimCodigo.Csv("datos/metas_2026.csv"))),
            Taller.Boton("Ver metas_2025.csv", () => Taller.Observar("datos/metas_2025.csv", SimCodigo.Csv("datos/metas_2025.csv"))),
            Taller.Boton("Ver las tablas de empresa.db", () => Taller.Observar("Tablas de empresa.db (SQLite)", SimCodigo.Tablas))));
        v.AddChild(Tema.Parrafo("Cómo leer un error de Python: la última línea dice QUÉ pasó (NameError, KeyError...) y la línea «line N» dice DÓNDE.", 13, null, Tema.Suave));
    }
}
