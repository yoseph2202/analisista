using Analisista.Launcher.Actualizacion;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Analisista.Launcher;

public sealed class App : Application
{
    public static string[] Argumentos = Array.Empty<string>();
    public static string? AvisoInicial;
    public static readonly FontFamily Inter = new("avares://Analisista/Recursos#Inter");

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
        {
            var aj = Ajustes.Cargar();
            var lanz = new Lanzador(aj, new ServicioVelopack(aj));
            if (AvisoInicial is not null) lanz.Aviso = AvisoInicial;
            var v = new Ventana(lanz, aj);
            d.MainWindow = v;
            lanz.JuegoEnMarcha += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => v.Close());
            v.Opened += async (_, _) =>
            {
                if (Argumentos.Contains("--jugar")) { lanz.Jugar(); return; }   // recién actualizado: directo al juego
                if (aj.BuscarAlIniciar) await lanz.Buscar(); else await lanz.Buscar();
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
