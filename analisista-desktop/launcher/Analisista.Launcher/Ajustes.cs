using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Analisista.Launcher;

/// <summary>
/// Preferencias del launcher, en %APPDATA%\Analisista\launcher.json, junto a la partida y los ajustes del juego
/// (nada de esto está en la carpeta de instalación, así que las actualizaciones no lo tocan).
/// El token de GitHub (solo si el repositorio es privado) se guarda cifrado con DPAPI de Windows:
/// solo tu usuario de Windows en esta PC puede leerlo.
/// </summary>
public sealed class Ajustes
{
    public const string RepoPorDefecto = "yoseph2202/analisista";
    public string Canal { get; set; } = "estable";
    public string Repo { get; set; } = RepoPorDefecto;
    public string? TokenCifrado { get; set; }
    /// <summary>Carpeta local con versiones (actualizar sin internet desde un archivo descargado). Si hay, manda.</summary>
    public string? CarpetaLocal { get; set; }
    public string? UltimaVersionBuena { get; set; }
    public string? VersionAnterior { get; set; }
    /// <summary>Versión de la que el jugador volvió atrás: no se vuelve a ofrecer.</summary>
    public string? VersionDescartada { get; set; }
    public bool MigracionHecha { get; set; }
    public string? AvisoMigracion { get; set; }
    public bool BuscarAlIniciar { get; set; } = true;

    public static string Carpeta => Environment.GetEnvironmentVariable("ANALISISTA_DATOS")
                                    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Analisista");
    static string Ruta => Path.Combine(Carpeta, "launcher.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Ajustes Cargar()
    {
        try { return File.Exists(Ruta) ? JsonSerializer.Deserialize<Ajustes>(File.ReadAllText(Ruta)) ?? new() : new(); }
        catch { return new(); }
    }

    public void Guardar()
    {
        Directory.CreateDirectory(Carpeta);
        var tmp = Ruta + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, Ruta, true);
    }

    public string? Token
    {
        get
        {
            if (TokenCifrado is null) return null;
            try
            {
                var b = Convert.FromBase64String(TokenCifrado);
                return Encoding.UTF8.GetString(OperatingSystem.IsWindows() ? ProtectedData.Unprotect(b, Entropia, DataProtectionScope.CurrentUser) : b);
            }
            catch { return null; }
        }
        set
        {
            if (string.IsNullOrWhiteSpace(value)) { TokenCifrado = null; return; }
            var b = Encoding.UTF8.GetBytes(value.Trim());
            TokenCifrado = Convert.ToBase64String(OperatingSystem.IsWindows() ? ProtectedData.Protect(b, Entropia, DataProtectionScope.CurrentUser) : b);
        }
    }

    static readonly byte[] Entropia = "Analisista.Launcher.v1"u8.ToArray();
}
