using Analisista.Launcher;
using Analisista.Launcher.Actualizacion;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(Analisista.Launcher.Tests.AppDePrueba))]

namespace Analisista.Launcher.Tests;

public class AppDePrueba
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>Capturas del launcher en cada estado (las guarda en ANALISISTA_CAPTURAS si está definida).</summary>
public class CapturasLauncher
{
    static async Task Foto(string nombre, Func<ServicioFalso> crear, Func<Lanzador, Task> preparar, bool ajustes = false)
    {
        Environment.SetEnvironmentVariable("ANALISISTA_DATOS", Directory.CreateTempSubdirectory().FullName);
        var aj = new Ajustes { VersionAnterior = "0.5.0" };
        var l = new Lanzador(aj, crear());
        var v = new Ventana(l, aj);
        v.Show();
        await preparar(l);
        if (ajustes) ((Avalonia.Controls.Grid)v.Content!).Children[^1].IsVisible = true;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var img = v.CaptureRenderedFrame();
        Assert.NotNull(img);
        Assert.True(img!.PixelSize.Width >= 900);
        if (Environment.GetEnvironmentVariable("ANALISISTA_CAPTURAS") is { } dir)
        {
            Directory.CreateDirectory(dir);
            img.Save(Path.Combine(dir, nombre + ".png"));
        }
        v.Close();
    }

    [AvaloniaFact]
    public Task AlDia() => Foto("launcher_al_dia", () => new ServicioFalso(), l => l.Buscar());

    [AvaloniaFact]
    public Task HayActualizacion() => Foto("launcher_actualizacion", () => new ServicioFalso
    {
        AlBuscar = () => Task.FromResult<Novedad?>(new Novedad("0.7.0", 23_400_000, true,
            "• Nuevo: el launcher con actualizaciones automáticas.\n• La interfaz se adapta a 720p, 1080p y 1440p.\n• Menos reflejos blancos en vidrios y lámparas.\n• Carteles más legibles.\n\nTu progreso, puntos y ajustes se conservan.", false)),
    }, l => l.Buscar());

    [AvaloniaFact]
    public Task Descargando() => Foto("launcher_descargando", () => new ServicioFalso
    {
        AlBuscar = () => Task.FromResult<Novedad?>(new Novedad("0.7.0", 23_400_000, true, "• Mejoras", false)),
    }, async l =>
    {
        await l.Buscar();
        // estado intermedio de una descarga (sin aplicar)
        typeof(Lanzador).GetProperty("VerProgreso")!.SetValue(l, true);
        typeof(Lanzador).GetProperty("Progreso")!.SetValue(l, 0.46);
        typeof(Lanzador).GetProperty("Ahora")!.SetValue(l, Lanzador.Fase.Descargando);
        typeof(Lanzador).GetProperty("Estado")!.SetValue(l, "Descargando 0.7.0…");
        typeof(Lanzador).GetProperty("Detalle")!.SetValue(l, Formato.Avance(new Avance(10_760_000, 23_400_000, 3_300_000)));
        typeof(Lanzador).GetProperty("BotonActivo")!.SetValue(l, false);
    });

    [AvaloniaFact]
    public Task SinConexion() => Foto("launcher_sin_conexion", () => new ServicioFalso { AlBuscar = () => throw new HttpRequestException() }, l => l.Buscar());

    [AvaloniaFact]
    public Task Ajustes() => Foto("launcher_ajustes", () => new ServicioFalso(), l => l.Buscar(), ajustes: true);
}
