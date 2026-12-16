using System.Diagnostics;

namespace Analisista.Launcher;

/// <summary>Abre el juego (carpeta juego\ junto al launcher) y vigila si se cae al arrancar.</summary>
public static class Juego
{
    public static string Carpeta => Environment.GetEnvironmentVariable("ANALISISTA_JUEGO") ?? Path.Combine(AppContext.BaseDirectory, "juego");
    public static string Exe => Path.Combine(Carpeta, OperatingSystem.IsWindows() ? "Analisista.exe" : "Analisista.x86_64");
    public static bool Existe => File.Exists(Exe);

    /// <summary>
    /// Comprueba que la instalación esté completa antes de abrir: exe, datos del juego y Python con su manifiesto.
    /// Devuelve la lista de lo que falta (vacía si todo está).
    /// </summary>
    public static List<string> Revisar()
    {
        var falta = new List<string>();
        if (!File.Exists(Exe)) falta.Add(Path.GetFileName(Exe));
        if (!File.Exists(Path.ChangeExtension(Exe, ".pck"))) falta.Add("Analisista.pck");
        if (OperatingSystem.IsWindows())
        {
            if (!File.Exists(Path.Combine(Carpeta, "python", "python.exe"))) falta.Add(@"python\python.exe");
            if (!File.Exists(Path.Combine(Carpeta, "python", "MANIFEST-analisista.json"))) falta.Add(@"python\MANIFEST-analisista.json");
        }
        return falta;
    }

    /// <summary>Abre el juego. Devuelve el proceso para vigilar un cierre inesperado al arrancar.</summary>
    public static Process Abrir(params string[] args)
    {
        var psi = new ProcessStartInfo(Exe) { WorkingDirectory = Carpeta, UseShellExecute = false };
        foreach (var a in args) psi.ArgumentList.Add(a);
        return Process.Start(psi) ?? throw new InvalidOperationException("No se pudo abrir el juego.");
    }
}
