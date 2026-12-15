using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Estudio fotográfico de los personajes, para comparar cambios visuales (antes / después):
///   godot --path . res://scenes/Galeria.tscn -- --capturas=CARPETA [--prefijo=antes]
/// Saca: los 5 de cuerpo entero, de tres cuartos, los pies de cerca y las caras.
/// </summary>
public partial class Galeria : Node3D
{
    static readonly string[] Claves = { "carla", "diego", "rosa", "luis", "ana" };

    public override async void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        var dir = args.FirstOrDefault(a => a.StartsWith("--capturas="))?.Split('=', 2)[1] ?? "user://galeria";
        var pre = args.FirstOrDefault(a => a.StartsWith("--prefijo="))?.Split('=', 2)[1] ?? "galeria";
        var animar = args.Contains("--animar");

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.82f, 0.84f, 0.86f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.75f, 0.78f, 0.82f), AmbientLightEnergy = 0.55f,
            TonemapMode = Godot.Environment.ToneMapper.Agx, SsaoEnabled = true,
        };
        AddChild(new WorldEnvironment { Environment = env });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-40, 30, 0), LightEnergy = 1.6f, ShadowEnabled = true });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-20, -140, 0), LightEnergy = 0.5f });
        var piso = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(20, 20) } };
        piso.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.58f, 0.6f), Roughness = 0.9f };
        AddChild(piso);
        var cam = new Camera3D { Fov = 40, Current = true };
        AddChild(cam);

        for (var i = 0; i < Claves.Length; i++)
        {
            var p = Persona.Crear(Claves[i], new Vector3(-2.4f + i * 1.2f, 0, 0), Mathf.Pi, false);
            AddChild(p);
            p.Objetivo = cam;
        }
        if (animar) foreach (var p in GetChildren().OfType<Persona>()) p.SetMeta("galeria_caminar", true);

        async Task Foto(string nombre, Vector3 pos, Vector3 mira)
        {
            cam.Position = pos;
            cam.LookAt(mira);
            for (var k = 0; k < 4; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (DisplayServer.GetName() == "headless") return;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var img = GetViewport().GetTexture().GetImage();
            var ruta = ProjectSettings.GlobalizePath(dir);
            System.IO.Directory.CreateDirectory(ruta);
            img.SavePng(System.IO.Path.Combine(ruta, $"{pre}_{nombre}.png"));
            GD.Print("captura " + nombre);
        }

        await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
        await Foto("1_cuerpo", new Vector3(0, 1.0f, 6.2f), new Vector3(0, 0.9f, 0));
        await Foto("2_tres_cuartos", new Vector3(3.6f, 1.3f, 3.6f), new Vector3(-0.3f, 0.85f, 0));
        await Foto("3_pies", new Vector3(-0.6f, 0.35f, 1.6f), new Vector3(-0.6f, 0.08f, 0));
        await Foto("4_caras", new Vector3(-1.2f, 1.6f, 1.5f), new Vector3(-1.2f, 1.5f, 0));
        await Foto("5_torso", new Vector3(0.6f, 1.2f, 1.7f), new Vector3(0.6f, 1.1f, 0));

        // caminar: Diego cruza de izquierda a derecha a la velocidad del ciclo; se mide si el pie patina
        var d = GetChildren().OfType<Persona>().First(x => x.Clave == "diego");
        foreach (var x in GetChildren().OfType<Persona>()) if (x != d) x.Visible = false;
        var caminante = Persona.Crear("walker", Vector3.Zero, 0, false);
        d.QueueFree();
        Persona.Depurar = OS.GetCmdlineUserArgs().Contains("--depurar");
        var w = Persona.Crear("diego", new Vector3(-3f, 0, 0), -Mathf.Pi / 2, false);
        AddChild(w);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var esq = w.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().First();
        int pieL = esq.FindBone("ball_l"), pieR = esq.FindBone("ball_r");
        Vector3 Pie(int b) => esq.GlobalTransform * esq.GetBoneGlobalPose(b).Origin;
        w.Velocidad = w.VelocidadPaso;
        GD.Print($"velocidad del paso: {w.VelocidadPaso:0.00} m/s");
        var muestras = new System.Collections.Generic.List<Vector3[]>();
        var fotos = 0;
        var t = 0.0;
        var tiempos = new System.Collections.Generic.List<double>();
        while (t < 4.0)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var dt = GetProcessDeltaTime();     // el mismo paso de tiempo que usa la animación
            w.Position += new Vector3((float)(w.Velocidad * dt), 0, 0);
            t += dt;
            if (t > 1.0) tiempos.Add(dt);
            if (t > 1.0) muestras.Add(new[] { Pie(pieL), Pie(pieR) });
            if (t > 1.0 && t < 2.15 && OS.GetCmdlineUserArgs().Contains("--depurar")) GD.Print($"dbg t={t:0.000} rel={Pie(pieL).X - w.Position.X:0.000} y={Pie(pieL).Y:0.000} skel={esq.GetBoneGlobalPose(esq.FindBone("foot_l")).Origin} est={w.EstadoAnimacion} escala={esq.GlobalTransform.Basis.Scale}");
            if (t > 1.5 && fotos < 6 && t > 1.5 + fotos * 0.183 && DisplayServer.GetName() != "headless")
            {
                await Foto($"6_caminar_{fotos}", new Vector3(w.Position.X, 0.9f, 4.2f), new Vector3(w.Position.X, 0.8f, 0));
                fotos++;
            }
        }
        // apoyo = el pie está a menos de 1 cm de su punto más bajo; ahí no debería moverse
        float peor = 0, suma = 0; var n = 0;
        var todas = new System.Collections.Generic.List<float>();
        for (var k = 0; k < 2; k++)
        {
            var minY = muestras.Min(m => m[k].Y);
            for (var i = 1; i < muestras.Count; i++)
                if (muestras[i][k].Y < minY + 0.01f && muestras[i - 1][k].Y < minY + 0.01f)
                {
                    var v = new Vector2(muestras[i][k].X - muestras[i - 1][k].X, muestras[i][k].Z - muestras[i - 1][k].Z).Length() / (float)tiempos[i];
                    peor = Mathf.Max(peor, v); suma += v; n++; todas.Add(v);
                }
        }
        todas.Sort();
        var p95 = todas.Count > 0 ? todas[(int)(todas.Count * 0.95)] : 0;
        var medio = suma / Mathf.Max(1, n);
        GD.Print($"PIES: deslizamiento medio en apoyo {medio:0.000} m/s, percentil 95 {p95:0.000} m/s, máximo {peor:0.000} m/s ({n} muestras de {muestras.Count * 2}); avance {w.VelocidadPaso:0.00} m/s");
        GD.Print(medio < 0.06f * w.VelocidadPaso && p95 < 0.2f * w.VelocidadPaso ? "PIES OK: no patinan" : "PIES: PATINAN");
        _ = caminante;
        GetTree().Quit();
    }
}
