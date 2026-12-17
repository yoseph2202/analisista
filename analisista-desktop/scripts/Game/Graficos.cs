using Godot;

namespace Analisista.Game;

/// <summary>Opciones de gráficos, controles y sonido. Se guardan en user://ajustes.cfg.</summary>
public sealed class Graficos
{
    public enum Calidad { Bajo, Medio, Alto, Ultra }
    public static readonly string[] NombresCalidad = { "Bajo", "Medio", "Alto", "Ultra" };
    public static readonly int[] OpcionesFps = { 30, 60, 120, 0 };

    public Calidad Nivel = Calidad.Alto;
    public int MaxFps = 60;               // 0 = sin límite
    public bool VSync = true;
    public bool PantallaCompleta = false;
    public float EscalaRender = 1f;       // 0.5 a 1.0 (FSR por debajo de 1)
    public float Fov = 72f;
    public float Sensibilidad = 1f;
    public bool InvertirY = false;
    public bool Balanceo = true;          // movimiento suave de la cámara al caminar
    public bool MenosMovimiento = false;  // reduce sacudidas y transiciones
    public float Volumen = 0.8f;
    public bool MostrarFps = false;
    /// <summary>Tamaño de la interfaz (0,8 a 1,5). Se suma a la escala automática por tamaño de ventana.</summary>
    public float EscalaUi = 1f;

    const string Ruta = "user://ajustes.cfg";

    public void Cargar()
    {
        var c = new ConfigFile();
        if (c.Load(Ruta) != Error.Ok) return;
        Nivel = (Calidad)(int)c.GetValue("graficos", "calidad", (int)Nivel);
        MaxFps = (int)c.GetValue("graficos", "max_fps", MaxFps);
        VSync = (bool)c.GetValue("graficos", "vsync", VSync);
        PantallaCompleta = (bool)c.GetValue("graficos", "pantalla_completa", PantallaCompleta);
        EscalaRender = (float)c.GetValue("graficos", "escala_render", EscalaRender);
        Fov = (float)c.GetValue("controles", "fov", Fov);
        Sensibilidad = (float)c.GetValue("controles", "sensibilidad", Sensibilidad);
        InvertirY = (bool)c.GetValue("controles", "invertir_y", InvertirY);
        Balanceo = (bool)c.GetValue("controles", "balanceo", Balanceo);
        MenosMovimiento = (bool)c.GetValue("accesibilidad", "menos_movimiento", MenosMovimiento);
        Volumen = (float)c.GetValue("sonido", "volumen", Volumen);
        MostrarFps = (bool)c.GetValue("graficos", "mostrar_fps", MostrarFps);
        EscalaUi = Mathf.Clamp((float)c.GetValue("interfaz", "escala", EscalaUi), 0.8f, 1.5f);
    }

    public void Guardar()
    {
        var c = new ConfigFile();
        c.SetValue("graficos", "calidad", (int)Nivel);
        c.SetValue("graficos", "max_fps", MaxFps);
        c.SetValue("graficos", "vsync", VSync);
        c.SetValue("graficos", "pantalla_completa", PantallaCompleta);
        c.SetValue("graficos", "escala_render", EscalaRender);
        c.SetValue("graficos", "mostrar_fps", MostrarFps);
        c.SetValue("controles", "fov", Fov);
        c.SetValue("controles", "sensibilidad", Sensibilidad);
        c.SetValue("controles", "invertir_y", InvertirY);
        c.SetValue("controles", "balanceo", Balanceo);
        c.SetValue("accesibilidad", "menos_movimiento", MenosMovimiento);
        c.SetValue("sonido", "volumen", Volumen);
        c.SetValue("interfaz", "escala", EscalaUi);
        c.Save(Ruta);
    }

    /// <summary>Aplica todo a la ventana, al viewport y al ambiente 3D.</summary>
    public void Aplicar(Viewport vp, Environment? env, DirectionalLight3D? sol)
    {
        Engine.MaxFps = MaxFps;
        DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        if (!OS.HasFeature("headless"))
        {
            var modo = PantallaCompleta ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
            if (DisplayServer.WindowGetMode() != modo && !(modo == DisplayServer.WindowMode.Windowed && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Maximized))
                DisplayServer.WindowSetMode(modo);
        }
        if (vp is Window w) w.ContentScaleFactor = Mathf.Clamp(EscalaUi, 0.8f, 1.5f);
        AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(Mathf.Max(0.0001f, Volumen)));

        var n = Nivel;
        vp.Msaa3D = n switch { Calidad.Bajo => Viewport.Msaa.Disabled, Calidad.Medio => Viewport.Msaa.Msaa2X, _ => Viewport.Msaa.Msaa4X };
        vp.ScreenSpaceAA = n == Calidad.Bajo ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        vp.UseTaa = n == Calidad.Ultra;
        var escala = Mathf.Clamp(EscalaRender, 0.5f, 1f);
        if (n == Calidad.Bajo) escala = Mathf.Min(escala, 0.75f);
        vp.Scaling3DMode = escala < 0.999f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        vp.Scaling3DScale = escala;
        vp.PositionalShadowAtlasSize = n switch { Calidad.Bajo => 1024, Calidad.Medio => 2048, _ => 4096 };
        RenderingServer.DirectionalShadowAtlasSetSize(n switch { Calidad.Bajo => 1024, Calidad.Medio => 2048, Calidad.Alto => 4096, _ => 8192 }, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(n switch
        {
            Calidad.Bajo => RenderingServer.ShadowQuality.Hard, Calidad.Medio => RenderingServer.ShadowQuality.SoftLow,
            Calidad.Alto => RenderingServer.ShadowQuality.SoftMedium, _ => RenderingServer.ShadowQuality.SoftHigh
        });
        RenderingServer.PositionalSoftShadowFilterSetQuality(n <= Calidad.Medio ? RenderingServer.ShadowQuality.SoftLow : RenderingServer.ShadowQuality.SoftMedium);
        if (sol is not null)
        {
            sol.ShadowEnabled = true;
            sol.DirectionalShadowMode = n == Calidad.Bajo ? DirectionalLight3D.ShadowMode.Orthogonal : DirectionalLight3D.ShadowMode.Parallel2Splits;
        }
        if (env is not null)
        {
            env.SsaoEnabled = n >= Calidad.Medio;
            env.SsaoRadius = 1.2f;
            env.SsaoIntensity = 1.6f;
            env.SsilEnabled = n >= Calidad.Alto;
            env.SsilIntensity = 0.7f;
            env.SsrEnabled = n == Calidad.Ultra;
            env.SdfgiEnabled = false;   // ver docs/benchmarks.md: se evaluará en Fase 3 con un equipo real
            env.GlowEnabled = n >= Calidad.Medio;
            env.VolumetricFogEnabled = false;
        }
        RenderingServer.EnvironmentSetSsaoQuality(n switch
        {
            Calidad.Bajo or Calidad.Medio => RenderingServer.EnvironmentSsaoQuality.Low,
            Calidad.Alto => RenderingServer.EnvironmentSsaoQuality.Medium, _ => RenderingServer.EnvironmentSsaoQuality.High
        }, true, 0.5f, 2, 50, 300);
    }
}
