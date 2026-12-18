using System;
using System.Collections.Generic;
using Analisista.Core.Soporte;
using Godot;

namespace Analisista.UI;

/// <summary>
/// La torre del banco de pruebas en 3D (Fase 7.4): un mundo propio dentro de un SubViewport, con la caja, la tapa
/// lateral desmontable, la fuente, la placa, el procesador con disipador y ventilador (que gira al encender), las
/// memorias, la pila y el disco con su cable SATA. Se arma de nuevo según el estado simulado; cada pieza se
/// proyecta a la pantalla para que <see cref="VistaPc"/> la use como zona clicable. Se gira con el botón derecho.
/// </summary>
public partial class Pc3D : SubViewport
{
    public sealed class Pieza
    {
        public string Nombre = "";
        public readonly List<VisualInstance3D> Mallas = new();
        public (string, Action)[] Opciones = Array.Empty<(string, Action)>();
        /// <summary>Pieza de adentro: solo se puede tocar con la tapa quitada.</summary>
        public bool Interior = true;
    }

    public readonly List<Pieza> Piezas = new();
    Node3D _mundo = null!;
    Node3D _torre = null!;
    Camera3D _cam = null!;
    Node3D? _aspas;
    public float Yaw = 1.05f, Pitch = -0.3f, Distancia = 0.78f;
    public bool Girando;
    Node3D? _tapa;
    Vector3 _tapaMeta;

    public override void _Ready()
    {
        Size = new Vector2I(1040, 1040);
        OwnWorld3D = true;
        TransparentBg = false;
        Msaa3D = Msaa.Msaa4X;
        RenderTargetUpdateMode = UpdateMode.Always;
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color("#cfdbe0"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("#c8d4da"),
            AmbientLightEnergy = 0.55f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
        };
        AddChild(new WorldEnvironment { Environment = env });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 35, 0), LightEnergy = 1.1f, ShadowEnabled = true });
        AddChild(new OmniLight3D { Position = new Vector3(0.45f, 0.5f, 0.35f), OmniRange = 2.5f, LightEnergy = 0.7f });
        _cam = new Camera3D { Fov = 40, Near = 0.02f, Far = 10 };
        AddChild(_cam);
        _mundo = new Node3D();
        AddChild(_mundo);
        Camara();
    }

    public void Camara()
    {
        Pitch = Mathf.Clamp(Pitch, -1.2f, 0.4f);
        Distancia = Mathf.Clamp(Distancia, 0.55f, 1.8f);
        var centro = new Vector3(0, 0.24f, 0);
        var dir = new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(Pitch), -Mathf.Sin(Pitch), Mathf.Cos(Yaw) * Mathf.Cos(Pitch));
        _cam.Position = centro + dir * Distancia;
        _cam.LookAt(centro, Vector3.Up);
    }

    public override void _Process(double delta)
    {
        if (_aspas is not null && Girando) _aspas.RotateX((float)delta * 22f);
        if (_tapa is not null && _tapa.Position.DistanceTo(_tapaMeta) > 0.001f) _tapa.Position = _tapa.Position.Lerp(_tapaMeta, (float)Math.Min(1, delta * 9));
    }

    static StandardMaterial3D Mat(string hex, float rugosidad = 0.6f, float metal = 0f) =>
        new() { AlbedoColor = new Color(hex), Roughness = rugosidad, Metallic = metal };

    MeshInstance3D Caja(Node3D padre, Vector3 tam, Vector3 pos, Material m, Pieza? p = null)
    {
        var mi = new MeshInstance3D { Mesh = new BoxMesh { Size = tam }, Position = pos, MaterialOverride = m };
        padre.AddChild(mi);
        p?.Mallas.Add(mi);
        return mi;
    }

    MeshInstance3D Cil(Node3D padre, float r, float alto, Vector3 pos, Material m, Pieza? p = null, Vector3? rot = null)
    {
        var mi = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = alto, RadialSegments = 24 }, Position = pos, MaterialOverride = m, Rotation = rot ?? Vector3.Zero };
        padre.AddChild(mi);
        p?.Mallas.Add(mi);
        return mi;
    }

    Pieza Nueva(string nombre, params (string, Action)[] ops)
    {
        var p = new Pieza { Nombre = nombre, Opciones = ops };
        Piezas.Add(p);
        return p;
    }

    /// <summary>Vuelve a armar la torre con el estado actual. Las acciones llegan desde la vista.</summary>
    public void Armar(EstadoEquipo e, Func<string, Dictionary<string, string>?, Action> hacer, Action encender, Action probarFuente, Action smart)
    {
        var tapaAntes = _tapa?.Position;
        foreach (var n in _mundo.GetChildren()) { _mundo.RemoveChild(n); n.QueueFree(); }
        Piezas.Clear();
        _aspas = null;
        _torre = new Node3D();
        _mundo.AddChild(_torre);
        static Dictionary<string, string> P(string k, string v) => new() { [k] = v };

        var negro = Mat("#24292d", 0.5f, 0.3f);
        var gris = Mat("#3a4046", 0.45f, 0.5f);
        // banco con manta antiestática
        Caja(_mundo, new Vector3(1.6f, 0.03f, 0.9f), new Vector3(0.2f, -0.015f, 0), Mat("#5c6a72", 0.9f));
        // caja: lado de la placa (-X), techo, piso, frente y atrás
        Caja(_torre, new Vector3(0.006f, 0.45f, 0.42f), new Vector3(-0.1f, 0.225f, 0), negro);
        Caja(_torre, new Vector3(0.2f, 0.006f, 0.42f), new Vector3(0, 0.447f, 0), negro);
        Caja(_torre, new Vector3(0.2f, 0.006f, 0.42f), new Vector3(0, 0.003f, 0), negro);
        Caja(_torre, new Vector3(0.2f, 0.45f, 0.012f), new Vector3(0, 0.225f, 0.21f), Mat("#1b1f22", 0.4f, 0.2f));
        Caja(_torre, new Vector3(0.2f, 0.45f, 0.006f), new Vector3(0, 0.225f, -0.21f), negro);
        foreach (var x in new[] { -0.096f, 0.096f }) foreach (var y in new[] { 0.006f, 0.444f }) Caja(_torre, new Vector3(0.008f, 0.008f, 0.42f), new Vector3(x, y, 0), gris);


        // placa base
        var placa = Caja(_torre, new Vector3(0.004f, 0.33f, 0.3f), new Vector3(-0.094f, 0.27f, -0.02f), Mat("#1d5a3a", 0.7f));
        for (var i = 0; i < 6; i++) Caja(_torre, new Vector3(0.001f, 0.002f, 0.28f), new Vector3(-0.0915f, 0.13f + i * 0.05f, -0.02f), Mat("#2c7a51", 0.6f));

        // fuente (abajo, atrás)
        var fuente = Nueva("Fuente de poder", ("Cambiar la fuente (del almacén)", hacer("pc_cambiar_fuente", null)), ("Probar con el probador de fuentes", probarFuente));
        Caja(_torre, new Vector3(0.15f, 0.085f, 0.15f), new Vector3(-0.012f, 0.05f, -0.125f), Mat("#30353a", 0.5f, 0.4f), fuente);
        if (!e.Es("pc.fuente", "ok")) Caja(_torre, new Vector3(0.001f, 0.03f, 0.04f), new Vector3(0.064f, 0.06f, -0.1f), Mat("#120d08", 0.9f), fuente);
        Caja(_torre, new Vector3(0.012f, 0.012f, 0.18f), new Vector3(0.02f, 0.14f, -0.06f), Mat("#e0c050", 0.6f));   // cables de la fuente a la placa
        Caja(_torre, new Vector3(0.012f, 0.16f, 0.012f), new Vector3(0.02f, 0.2f, 0.03f), Mat("#e0c050", 0.6f));

        // procesador
        var cpuPos = new Vector3(-0.075f, 0.33f, -0.05f);
        if (e.Es("pc.disipador", "puesto"))
        {
            var cooler = Nueva("Disipador y ventilador del procesador",
                ("Limpiar el polvo con aire comprimido", hacer("pc_limpiar", null)),
                ("Cambiar el ventilador (del almacén)", hacer("pc_cambiar_ventilador", null)),
                ("Quitar el disipador", hacer("pc_quitar_disipador", null)));
            for (var i = 0; i < 9; i++) Caja(_torre, new Vector3(0.05f, 0.002f, 0.09f), cpuPos + new Vector3(0.0f, -0.04f + i * 0.01f, 0), Mat("#b5bcc0", 0.35f, 0.8f), cooler);
            var marco = Caja(_torre, new Vector3(0.012f, 0.095f, 0.095f), cpuPos + new Vector3(0.03f, 0, 0), Mat("#2a2f33", 0.5f), cooler);
            _aspas = new Node3D { Position = cpuPos + new Vector3(0.038f, 0, 0) };
            _torre.AddChild(_aspas);
            for (var i = 0; i < 7; i++)
            {
                var aspa = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.003f, 0.04f, 0.016f) }, MaterialOverride = Mat("#4a5258", 0.5f), Position = new Vector3(0, 0.024f, 0) };
                var brazo = new Node3D { Rotation = new Vector3(i * Mathf.Tau / 7, 0, 0) };
                aspa.Rotation = new Vector3(0, 0.45f, 0);
                brazo.AddChild(aspa);
                _aspas.AddChild(brazo);
                cooler.Mallas.Add(aspa);
            }
            Cil(_aspas, 0.012f, 0.006f, Vector3.Zero, Mat("#1a1e21"), cooler, new Vector3(0, 0, Mathf.Pi / 2));
            if (e.Es("pc.ventilador", "polvo"))
            {
                var rnd = new RandomNumberGenerator { Seed = 7 };
                var polvo = Mat("#a9a496", 1f);
                for (var i = 0; i < 40; i++)
                    Caja(_torre, Vector3.One * rnd.RandfRange(0.004f, 0.009f), cpuPos + new Vector3(0.042f, rnd.RandfRange(-0.042f, 0.042f), rnd.RandfRange(-0.042f, 0.042f)), polvo, cooler);
            }
            _ = marco;
        }
        else
        {
            var cpu = Nueva("Procesador (sin disipador)",
                ("Limpiar la pasta vieja y poner pasta nueva", hacer("pc_pasta", null)),
                ("Volver a montar el disipador", hacer("pc_poner_disipador", null)));
            Caja(_torre, new Vector3(0.006f, 0.05f, 0.05f), cpuPos + new Vector3(-0.012f, 0, 0), Mat("#b8bfc3", 0.3f, 0.9f), cpu);
            Caja(_torre, new Vector3(0.002f, 0.036f, 0.036f), cpuPos + new Vector3(-0.008f, 0, 0), e.Es("pc.pasta", "seca") ? Mat("#8f8c80", 1f) : Mat("#d9dcdd", 0.4f), cpu);
            // el disipador quedó en la manta
            for (var i = 0; i < 9; i++) Caja(_mundo, new Vector3(0.09f, 0.002f, 0.05f), new Vector3(0.32f, 0.01f + i * 0.01f, 0.18f), Mat("#b5bcc0", 0.35f, 0.8f));
        }

        // memorias
        for (var i = 0; i < 2; i++)
        {
            var slot = (i + 1).ToString();
            var est = e["pc.ram" + slot];
            var ram = Nueva($"Memoria del slot {slot}",
                ("Sacarla y volver a ponerla bien", hacer("pc_reasentar_ram", P("slot", slot))),
                ("Poner una memoria nueva (del almacén)", hacer("pc_cambiar_ram", P("slot", slot))));
            var z = 0.035f + i * 0.016f;
            Caja(_torre, new Vector3(0.008f, 0.14f, 0.008f), new Vector3(-0.088f, 0.3f, z), Mat("#121416", 0.5f));   // ranura
            var sube = est == "mal_asentada" ? 0.012f : 0;
            var modulo = Caja(_torre, new Vector3(0.032f, 0.13f, 0.003f), new Vector3(-0.07f + sube, 0.3f, z), Mat("#1f4f8a", 0.5f, 0.2f), ram);
            if (sube > 0) modulo.Rotation = new Vector3(0, 0, 0.06f);
            for (var k = 0; k < 4; k++) Caja(modulo, new Vector3(0.012f, 0.02f, 0.004f), new Vector3(0, -0.045f + k * 0.03f, 0), Mat("#111", 0.4f), ram);
        }

        // pila
        var pila = Nueva("Pila de la placa (CR2032)", ("Cambiar la pila (del almacén)", hacer("pc_cambiar_pila", null)));
        Cil(_torre, 0.011f, 0.004f, new Vector3(-0.089f, 0.16f, 0.06f), Mat("#d4d9dc", 0.25f, 0.9f), pila, new Vector3(0, 0, Mathf.Pi / 2));

        // disco en la jaula del frente y su cable SATA
        var disco = Nueva("Disco",
            ("Conectar el cable SATA", hacer("pc_cable_sata", null)),
            ("Clonar a un SSD nuevo y cambiarlo (del almacén)", hacer("pc_clonar_disco", null)),
            ("Leer el estado S.M.A.R.T.", smart));
        var ssd = e["pc.disco.tipo"] == "ssd";
        Caja(_torre, ssd ? new Vector3(0.07f, 0.008f, 0.1f) : new Vector3(0.1f, 0.026f, 0.146f), new Vector3(0.02f, 0.11f, 0.13f), ssd ? Mat("#2a3a4a", 0.5f) : Mat("#8d969b", 0.35f, 0.8f), disco);
        var sata = Mat("#c23a3a", 0.5f);
        if (e.Es("pc.disco.cable", "conectado"))
        {
            Caja(_torre, new Vector3(0.006f, 0.006f, 0.12f), new Vector3(-0.03f, 0.11f, 0.08f), sata);
            Caja(_torre, new Vector3(0.06f, 0.006f, 0.006f), new Vector3(-0.06f, 0.11f, 0.02f), sata);
        }
        else Caja(_torre, new Vector3(0.006f, 0.07f, 0.006f), new Vector3(-0.06f, 0.075f, 0.02f), sata);

        // tapa lateral
        var abierta = e.Es("pc.tapa", "abierta");
        var tapa = abierta
            ? Nueva("Tapa lateral (quitada)", ("Volver a poner la tapa", hacer("pc_tapa", P("valor", "cerrada"))))
            : Nueva("Tapa lateral", ("Quitar la tapa lateral", hacer("pc_tapa", P("valor", "abierta"))));
        _tapa = new Node3D();
        _mundo.AddChild(_tapa);
        _tapaMeta = abierta ? new Vector3(0.12f, 0.0f, 0.42f) : new Vector3(0.1f, 0, 0);
        _tapa.Position = tapaAntes ?? _tapaMeta;
        var lamina = Caja(_tapa, new Vector3(0.006f, 0.45f, 0.42f), new Vector3(0, 0.225f, 0), Mat("#3a4046", 0.4f, 0.5f), tapa);
        if (abierta) lamina.Rotation = new Vector3(0, 0, -1.45f);
        lamina.Position = abierta ? new Vector3(0, 0.006f, 0) : new Vector3(0, 0.225f, 0);
        // rejilla
        if (!abierta)
            for (var y = 0; y < 5; y++) for (var z = 0; z < 6; z++)
                Caja(_tapa, new Vector3(0.002f, 0.012f, 0.012f), new Vector3(0.004f, 0.3f + y * 0.022f, -0.06f + z * 0.022f), Mat("#262b2f", 0.6f), tapa);
        tapa.Interior = false;
        // botón de encendido (techo, al frente): va al final para quedar encima de la tapa
        var boton = Nueva("Botón de encendido", ("Encender la computadora", encender));
        boton.Interior = false;
        Cil(_torre, 0.016f, 0.008f, new Vector3(0, 0.452f, 0.17f), Mat("#111416", 0.3f), boton);
        Cil(_torre, 0.007f, 0.01f, new Vector3(0, 0.453f, 0.17f), new StandardMaterial3D { AlbedoColor = new Color("#58a8ff"), EmissionEnabled = Girando, Emission = new Color("#58a8ff"), EmissionEnergyMultiplier = 2 });
        _ = placa;
    }

    /// <summary>Rectángulo en la pantalla del SubViewport que ocupa una pieza (o null si queda detrás de la cámara).</summary>
    public Rect2? Rect(Pieza p)
    {
        if (!IsInsideTree()) return null;
        var min = new Vector2(float.MaxValue, float.MaxValue);
        var max = new Vector2(float.MinValue, float.MinValue);
        foreach (var m in p.Mallas)
        {
            if (!m.IsInsideTree() || !m.IsVisibleInTree()) continue;
            var a = m.GetAabb();
            var t = m.GlobalTransform;
            for (var i = 0; i < 8; i++)
            {
                var w = t * a.GetEndpoint(i);
                if (_cam.IsPositionBehind(w)) return null;
                var s = _cam.UnprojectPosition(w);
                min = min.Min(s);
                max = max.Max(s);
            }
        }
        return min.X > max.X ? null : new Rect2(min, max - min);
    }
}
