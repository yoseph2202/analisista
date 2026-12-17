using System.Globalization;

namespace Analisista.Launcher;

/// <summary>Textos de tamaño, velocidad y tiempo, en español y fáciles de leer.</summary>
public static class Formato
{
    static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-PE");

    public static string Tamano(long bytes) => bytes switch
    {
        < 1024 * 1024 => string.Format(Es, "{0:0} KB", Math.Max(1, bytes / 1024.0)),
        < 1024L * 1024 * 1024 => string.Format(Es, "{0:0.0} MB", bytes / 1048576.0),
        _ => string.Format(Es, "{0:0.00} GB", bytes / 1073741824.0),
    };

    public static string Velocidad(double bps) => bps < 1 ? "—" : Tamano((long)bps) + "/s";

    public static string Tiempo(TimeSpan? t)
    {
        if (t is not { } x) return "calculando…";
        if (x.TotalSeconds < 1) return "menos de 1 s";
        if (x.TotalSeconds < 60) return $"{x.TotalSeconds:0} s";
        if (x.TotalMinutes < 60) return $"{(int)x.TotalMinutes} min {x.Seconds:00} s";
        return $"{(int)x.TotalHours} h {x.Minutes:00} min";
    }

    public static string Avance(Actualizacion.Avance a) => a.Fraccion >= 1
        ? string.Format(Es, "100 %  ·  {0}  ·  descarga completa", Tamano(a.Total))
        : string.Format(Es, "{0:0} %  ·  {1} de {2}  ·  {3}  ·  quedan {4}",
            a.Fraccion * 100, Tamano(a.Bytes), Tamano(a.Total), Velocidad(a.BytesPorSegundo), Tiempo(a.Restante));
}
