using System.Diagnostics;
using Microsoft.Win32;

namespace Analisista.Launcher;

/// <summary>
/// Paso desde el instalador anterior (Inno Setup, versión 0.5) al launcher con actualizaciones:
/// si está instalado, se desinstala en silencio. La partida y los ajustes están en %APPDATA%\Analisista y el
/// desinstalador anterior no los borra (eso se probó en GitHub Actions), así que se conservan.
/// Así queda un solo sistema de instalación y actualización.
/// </summary>
public static class Migracion
{
    /// <summary>AppId del instalador de Inno Setup (installer/analisista.iss).</summary>
    public const string AppIdInno = "{4691C479-3A0E-5D96-B2F6-EA394A185691}_is1";

    public static string? DesinstaladorAnterior()
    {
        if (!OperatingSystem.IsWindows()) return null;
        foreach (var raiz in new[] { Registry.CurrentUser, Registry.LocalMachine })
            foreach (var vista in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                using var baseKey = RegistryKey.OpenBaseKey(raiz == Registry.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, vista);
                using var k = baseKey.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppIdInno);
                if (k?.GetValue("UninstallString") is string s && s.Length > 0) return s.Trim('"');
            }
        return null;
    }

    public const string AvisoQuitada = "Se quitó la versión anterior instalada. Tu progreso y tus ajustes se conservaron.";

    /// <summary>Devuelve un texto para mostrar, o null si no había nada que migrar (o ya se hizo).</summary>
    public static string? Migrar(Ajustes aj, TimeSpan espera)
    {
        if (aj.MigracionHecha) return null;
        string? resultado = null;
        try
        {
            var unins = DesinstaladorAnterior();
            if (unins is not null && File.Exists(unins))
            {
                using var p = Process.Start(new ProcessStartInfo(unins, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART") { UseShellExecute = false });
                p?.WaitForExit(espera);
                // Inno copia su desinstalador a una carpeta temporal y sigue desde allí: esperar a que la clave desaparezca.
                var fin = DateTime.UtcNow + espera;
                while (DesinstaladorAnterior() is not null && DateTime.UtcNow < fin) Thread.Sleep(500);
                if (DesinstaladorAnterior() is not null) return null; // se reintenta en el primer inicio
                resultado = AvisoQuitada;
                aj.AvisoMigracion = resultado;
            }
        }
        catch (Exception e) { resultado = "No pude quitar la versión anterior (" + e.Message + "). Puedes desinstalarla desde Configuración de Windows; tu progreso no se pierde."; }
        aj.MigracionHecha = true;
        aj.Guardar();
        return resultado;
    }

    /// <summary>Aviso que dejó la instalación (se muestra una sola vez en el primer inicio).</summary>
    public static string? AvisoPendiente(Ajustes aj)
    {
        var aviso = aj.AvisoMigracion;
        if (aviso is null) return null;
        aj.AvisoMigracion = null;
        aj.Guardar();
        return aviso;
    }
}
