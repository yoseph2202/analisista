using System.Linq;
using System.Text.RegularExpressions;

namespace Analisista.Core;

public sealed record ErrorPython(string Tipo, int? Linea, string Mensaje, string Texto);
public sealed record ErrorExplicado(string Titulo, string Texto, string? TuLinea, string Original);

/// <summary>Reglas del asistente Dato y explicación de errores, copiadas del juego HTML.</summary>
public static class Dato
{
    static readonly Regex ReCodigo = new(@"((?:pd|df|t|tabla|cancelados|grandes|conteo|ranking)(?:\.[A-Za-z_]+|\[[^\]]*\])[^\s,]*(?:\([^)]*\))?|[a-z_]+\(\)|len\(df\))");

    /// <summary>Marca como código lo que parece código dentro de una lección (conCodigo del HTML).</summary>
    public static string ConCodigo(string s) =>
        ReCodigo.Replace(Bb.Esc(s), m => "[code]" + m.Value + "[/code]");

    public static int? LineaVacia(string codigo)
    {
        var i = codigo.Split('\n').ToList().FindIndex(l => l.Contains("___"));
        return i < 0 ? null : i + 1;
    }

    /// <summary>Qué debería hacer el jugador ahora (siguientePaso del HTML).</summary>
    public static string SiguientePaso(Caso c, EstadoCaso s, string codigo)
    {
        if (s.Hecho) return "Ya cumpliste esta misión. Vuelve a la oficina: Carla seguro tiene algo nuevo para ti.";
        if (s.Paso < c.Leccion.Count)
            return "Primero te recomiendo escuchar mis explicaciones: pulsa [b]" + (s.Paso > 0 ? "Siguiente explicación" : "Explícame") + "[/b]. Son cortitas, lo prometo.";
        var l = LineaVacia(codigo);
        if (l is int n)
            return $"Ahora completa el espacio [code]___[/code] de la [b]línea {n}[/b]. El comentario de arriba (la línea con [code]#[/code]) te dice qué va ahí. Después pulsa [b]Ejecutar[/b].";
        return "Tu código ya no tiene espacios vacíos. Pulsa [b]Ejecutar[/b] para ver el resultado y luego [b]Revisar respuesta[/b].";
    }

    /// <summary>Paso actual de la barra "1. Entender 2. Completar 3. Revisar" (0, 1, 2 o 3 = terminado).</summary>
    public static int PasoActual(Caso c, EstadoCaso s, string codigo) =>
        s.Hecho ? 3 : s.Paso < c.Leccion.Count ? 0 : LineaVacia(codigo) != null ? 1 : 2;

    /// <summary>Explica un error de Python en español simple (traducir() del HTML).</summary>
    public static ErrorExplicado Traducir(ErrorPython err, Caso c)
    {
        var L = err.Linea is int n ? $"en la línea {n}" : "";
        var m = err.Mensaje ?? "";
        var tit = "Algo salió mal " + L;
        var txt = "Revisa esa línea con calma y compárala con el ejemplo de la lección.";
        var nombre = Regex.Match(m, "name '([^']+)'").Groups[1].Value;
        if (m.Contains("'___'") || (err.Texto ?? "").Contains("___"))
        {
            tit = $"Falta completar un espacio ___ {L}";
            txt = "Reemplaza el ___ por lo que pide el comentario de arriba. Si no sabes qué va, pide una pista.";
        }
        else if (err.Tipo == "NameError")
        {
            tit = $"Python no conoce «{nombre}» {L}";
            txt = "Revisa que esté bien escrito (las mayúsculas cuentan) y que lo hayas creado en una línea anterior. Si es un texto, ponlo entre comillas: 'así'.";
        }
        else if (err.Tipo == "KeyError")
        {
            tit = $"No existe la columna {m} {L}";
            txt = "Revisa el nombre exacto de la columna con el botón Ver datos. Recuerda: sin tildes, en minúsculas y entre comillas.";
        }
        else if (err.Tipo is "IndentationError" or "TabError")
        {
            tit = $"Hay espacios de más o de menos al inicio de la línea {err.Linea}";
            txt = "En Python, los espacios al inicio de una línea importan. Borra los espacios del comienzo de esa línea.";
        }
        else if (err.Tipo == "SyntaxError")
        {
            tit = $"Python no entiende la línea {err.Linea}";
            txt = Regex.IsMatch(m, "unterminated string|EOL") ? "Abriste unas comillas y no las cerraste. Las comillas van en pares: 'texto'."
                : Regex.IsMatch(m, "never closed|unexpected EOF|was not closed") ? "Hay un paréntesis o corchete que se abrió y no se cerró."
                : m.Contains("unmatched") ? "Hay un paréntesis o corchete que se cierra sin haberse abierto."
                : m.Contains("Maybe you meant '=='") ? "Para comparar se usan dos signos igual: ==. Un solo = sirve para guardar un valor."
                : m.Contains("comma") ? "Parece que falta una coma entre dos valores."
                : "Revisa que los paréntesis, corchetes y comillas estén completos y que no falten ni sobren signos.";
        }
        else if (err.Tipo == "AttributeError")
        {
            var f = Regex.Match(m, "attribute '([^']+)'").Groups[1].Value;
            tit = $"La función «{f}» no existe aquí ({L.Replace("en ", "")})";
            txt = "Revisa cómo se escribe. Las funciones correctas están en la lección de Diego.";
        }
        else if (err.Tipo == "TypeError")
        {
            tit = $"Se mezclaron tipos de datos que no combinan {L}";
            txt = "Pasa cuando se combina texto con números. Por ejemplo, una columna con números guardados como texto: primero hay que convertirla a número.";
        }
        else if (err.Tipo == "ValueError")
        {
            tit = $"Un valor no tiene el formato esperado {L}";
            txt = "Por ejemplo, un texto con comas o espacios no se convierte a número hasta quitarlos. También pasa si falta borrar las filas vacías.";
        }
        else if (err.Tipo == "FileNotFoundError")
        {
            tit = "No encuentro el archivo";
            txt = $"Revisa el nombre entre comillas. El archivo de este caso se llama '{c.Archivo}'.";
        }
        return new ErrorExplicado(tit.Trim(), txt, string.IsNullOrEmpty(err.Texto) ? null : err.Texto, err.Tipo + ": " + m);
    }

    /// <summary>Mensaje de Dato en el chat después de un error (ejecutar() del HTML).</summary>
    public static string ChatError(ErrorPython err) =>
        (err.Texto ?? "").Contains("___") || (err.Mensaje ?? "").Contains("'___'")
            ? $"Te falta completar el [code]___[/code] de la [b]línea {err.Linea}[/b]. Las líneas de arriba sí funcionaron."
            : $"Python encontró un problema{(err.Linea is int n ? $" en la [b]línea {n}[/b]" : "")}. Te lo explico en el recuadro amarillo debajo del editor. ¡Tranquilidad, se arregla!";

    public static readonly (string Termino, string Definicion)[] Glosario =
    {
        ("Python", "Un lenguaje de programación: le escribes instrucciones a la computadora y ella las ejecuta en orden, de arriba hacia abajo."),
        ("pandas (pd)", "Una librería de Python para trabajar con tablas. Es como tener Excel dentro de Python. Se carga con `import pandas as pd`."),
        ("DataFrame (df)", "Una tabla de pandas, con filas y columnas, igual que una hoja de Excel. Por costumbre la llamamos `df`."),
        ("Variable", "Un nombre que guarda un valor, como una celda con nombre. En `respuesta_1 = 200`, respuesta_1 guarda el número 200."),
        ("Función", "Una acción que Python sabe hacer, como SUMA() en Excel. Se escribe con paréntesis: `len(df)`, `df['total'].max()`."),
        ("Columna", "Se elige con corchetes y comillas: `df['total']` es la columna total."),
        ("CSV", "Un archivo de texto con una tabla, donde cada valor va separado por comas. Excel también los abre."),
        ("Filtrar", "Quedarse solo con las filas que cumplen una condición, como el autofiltro de Excel: `df[df['estado'] == 'Cancelado']`."),
        ("== y =", "Un solo = guarda un valor en una variable. Dos == comparan si dos cosas son iguales."),
        ("NaN o vacío", "Una celda sin dato. pandas la muestra como NaN."),
        ("Tabla dinámica", "Un resumen que reordena una tabla, como en Excel. En pandas se hace con `pivot_table`."),
        ("Índice", "La etiqueta de cada fila, a la izquierda de la tabla. Puede ser un número o un nombre, como el país."),
        ("Comentario (#)", "Todo lo que va después de # es una nota para personas. Python lo ignora."),
    };

    /// <summary>Convierte `código` entre comillas invertidas a [code] (fmtCode del HTML).</summary>
    public static string FmtCode(string s) => Regex.Replace(Bb.Esc(s), "`([^`]+)`", "[code]$1[/code]");
}
