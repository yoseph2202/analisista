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
        GetTree().Quit();
    }
}
