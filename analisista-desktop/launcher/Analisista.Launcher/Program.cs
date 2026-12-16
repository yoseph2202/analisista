using Analisista.Launcher.Actualizacion;
using Avalonia;
using Velopack;

namespace Analisista.Launcher;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Velopack primero: atiende la instalación, la desinstalación y las actualizaciones (sale enseguida en esos casos).
        string? avisoMigracion = null;
        VelopackApp.Build()
            // El launcher decide cuándo aplicar (con el botón); nada se aplica solo al abrir.
            .SetAutoApplyOnStartup(false)
            // Al instalar: quitar el instalador anterior (Inno Setup) antes de que termine la instalación.
            .OnAfterInstallFastCallback(_ => Migracion.Migrar(Ajustes.Cargar(), TimeSpan.FromSeconds(25)))
            // Primer inicio: por si no alcanzó el tiempo durante la instalación, y para avisar al jugador.
            .OnFirstRun(_ => avisoMigracion = Migracion.Migrar(Ajustes.Cargar(), TimeSpan.FromMinutes(2)) ?? Migracion.AvisoPendiente(Ajustes.Cargar()))
            .Run();

        if (args.Contains("--prueba-actualizacion")) return PruebaActualizacion.Correr(args).GetAwaiter().GetResult();
        if (args.Contains("--version")) { Console.WriteLine(ServicioVelopack.VersionDelLauncher); return 0; }

        App.Argumentos = args;
        App.AvisoInicial = avisoMigracion;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
