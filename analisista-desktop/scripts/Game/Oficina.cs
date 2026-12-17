using System;
using System.Collections.Generic;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Construye la oficina de Andes Data con las MISMAS medidas y posiciones que el juego HTML
/// (src/oficina3d.js), pero con colisiones físicas reales (StaticBody3D) y materiales PBR.
/// Unidades: metros. -Z = norte (ventanal hacia Lima), +Z = sur (puerta de salida).
/// </summary>
public partial class Oficina : Node3D
{
    public const float AN = 9f, FO = 7f, ALTO = 2.9f;
    public const uint CapaMundo = 1, CapaUsable = 2;
    const string RutaModelos = "res://assets/models/original-extracted/";

    public record Lugar(Vector3 Pos, Vector2 Mira);

    /// <summary>Puntos de "Ir directo" y de la flecha guía (LUGARES del HTML).</summary>
    public static readonly Dictionary<string, Lugar> Lugares = new()
    {
        ["carla"] = new(new(-5.5f, 0, -3.4f), new(-5.5f, -4.55f)),
        ["diego"] = new(new(5.2f, 0, -2.8f), new(5.2f, -3.95f)),
        ["pc"] = new(new(0, 0, -0.25f), new(0, -1.5f)),
        ["servidor"] = new(new(6.75f, 0, 5.1f), new(8.3f, 5.4f)),
        ["router"] = new(new(6.6f, 0, 5.6f), new(6.6f, 6.75f)),
        ["zona"] = new(new(-3.2f, 0, -0.9f), new(-3.2f, -1.6f)),
        ["salida"] = new(new(-1, 0, 6.3f), new(-1, 7)),
        ["cafe"] = new(new(-7.9f, 0, 4.0f), new(-8.6f, 4.0f)),
    };

    public static readonly Vector3 Inicio = new(-1, 0, 5.6f);
    public const float Fila1Z = -1.2f, Fila2Z = -2.0f;
    public static readonly Vector2[] Columnas = { new(-3.2f, -1.6f), new(3.4f, 1.4f) };

    public DirectionalLight3D Sol { get; private set; } = null!;
    public WorldEnvironment Ambiente { get; private set; } = null!;
    public readonly List<Light3D> LucesTecho = new();
    public readonly List<SpotLight3D> LucesEmergencia = new();
    public readonly List<MeshInstance3D> LedsRack = new();
    public readonly List<MeshInstance3D> LedsRouter = new();
    public readonly List<MeshInstance3D> LedsEmergencia = new();
    public MeshInstance3D? LedUps { get; private set; }
    public Label3D Pizarra { get; private set; } = null!;
    public Node3D AgujaHora { get; private set; } = null!;
    public Node3D AgujaMin { get; private set; } = null!;
    public Node3D AgujaSeg { get; private set; } = null!;
    /// <summary>Dónde se pone la cámara al sentarse frente a mi computadora, y hacia dónde mira.</summary>
    public Vector3 CamaraPc { get; private set; }
    public Vector3 MiraPc { get; private set; }
    public Label3D TextoMiPantalla { get; private set; } = null!;

    readonly Random _azar = new(1234);
    float Azar() => (float)_azar.NextDouble();

    public void Construir()
    {
        Name = "Oficina";
        Ambiente3D();
        Estructura();
        Luces();
        Escritorios();
        ColumnasZonaSegura();
        CuartoServidores();
        Cocina();
        Sala();
        PizarraYReloj();
        Seguridad();
        Impresora();
        Anexo();          // Fase 7: pasillo, soporte técnico y centro de servidores y redes
        ArmarPiso4();     // Fase 7: piso 4 (desarrollo, ciberseguridad, gerencia, reuniones) y ascensor
        Navegacion();     // malla de navegación de todo el piso (antes de las puertas y las personas)
        Puertas();
    }

    // ---------- utilidades ----------

    public static MeshInstance3D Caja(Node3D padre, Vector3 tam, Vector3 pos, Material mat, float rotY = 0, bool sombra = true)
    {
        var m = new MeshInstance3D { Mesh = new BoxMesh { Size = tam }, MaterialOverride = mat, Position = pos, Rotation = new Vector3(0, rotY, 0) };
        m.CastShadow = sombra ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        padre.AddChild(m);
        return m;
    }

    public static MeshInstance3D Cilindro(Node3D padre, float rArriba, float rAbajo, float alto, Vector3 pos, Material mat, int lados = 24)
    {
        var m = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = rArriba, BottomRadius = rAbajo, Height = alto, RadialSegments = lados }, MaterialOverride = mat, Position = pos };
        padre.AddChild(m);
        return m;
    }

    /// <summary>Colisión de caja (capa del mundo). Es lo que impide atravesar paredes y muebles.</summary>
    public static StaticBody3D Solido(Node3D padre, Vector3 tam, Vector3 pos, float rotY = 0)
    {
        var b = new StaticBody3D { Position = pos, Rotation = new Vector3(0, rotY, 0), CollisionLayer = CapaMundo, CollisionMask = 0 };
        b.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = tam } });
        padre.AddChild(b);
        return b;
    }

    /// <summary>Zona que se puede usar con E: el rayo de la mirada la detecta (capa 2).</summary>
    public static Area3D Usable(Node3D padre, string clave, Vector3 tam, Vector3 pos)
    {
        var a = new Area3D { Position = pos, CollisionLayer = CapaUsable, CollisionMask = 0, Monitoring = false, Monitorable = false };
        a.SetMeta("clave", clave);
        a.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = tam } });
        padre.AddChild(a);
        return a;
    }

    /// <summary>Dónde agregan los ayudantes (Grupo, Cartel, Pared, Modelo): la oficina, o el piso que se está armando.</summary>
    Node3D? _raiz;
    Node3D Raiz => _raiz ?? this;

    Node3D Grupo(float x, float z, float rot = 0, Node3D? padre = null)
    {
        var g = new Node3D { Position = new Vector3(x, 0, z), Rotation = new Vector3(0, rot, 0) };
        (padre ?? Raiz).AddChild(g);
        return g;
    }

    static Label3D Texto(Node3D padre, string txt, Vector3 pos, float tam, Color color, float rotY = 0, int ancho = 0)
    {
        var l = new Label3D
        {
            // fuente a 128 px (antes 64): letras nítidas también de cerca y en 1440p
            Text = txt, Position = pos, Rotation = new Vector3(0, rotY, 0), PixelSize = tam / 128f, FontSize = 128, Modulate = color,
            OutlineSize = 0, Shaded = false, DoubleSided = false, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            AlphaCut = Label3D.AlphaCutMode.OpaquePrepass, LineSpacing = 6,
            Font = GD.Load<FontFile>("res://assets/fonts/Inter-Bold.ttf"),
        };
        if (ancho > 0) { l.Width = ancho; l.AutowrapMode = TextServer.AutowrapMode.WordSmart; }
        padre.AddChild(l);
        return l;
    }

    /// <summary>Cartel plano con fondo de color y texto nítido (Label3D).</summary>
    Node3D Cartel(Vector3 pos, float rotY, float w, float h, string fondo, string texto, float tamTexto, string colorTexto = "#ffffff")
    {
        var g = new Node3D { Position = pos, Rotation = new Vector3(0, rotY, 0) };
        Raiz.AddChild(g);
        // borde blanco (como la señalización de seguridad real) y fondo mate: se lee aun con luz rasante
        Caja(g, new Vector3(w, h, 0.01f), Vector3.Zero, Materiales.Color3("#f2f1ec", 0.85f), 0, false);
        Caja(g, new Vector3(w - 0.03f, h - 0.03f, 0.012f), Vector3.Zero, Materiales.Color3(fondo, 0.85f), 0, false);
        var t = Texto(g, texto, new Vector3(0, 0, 0.008f), tamTexto, Materiales.Hex(colorTexto));
        t.HorizontalAlignment = HorizontalAlignment.Center;
        // el texto nunca se sale del cartel: si no entra, se achica
        var medida = t.Font.GetMultilineStringSize(texto, HorizontalAlignment.Center, -1, t.FontSize) * t.PixelSize;
        var k = Mathf.Min(1f, Mathf.Min((w - 0.06f) / Mathf.Max(medida.X, 0.001f), (h - 0.05f) / Mathf.Max(medida.Y, 0.001f)));
        t.PixelSize *= k;
        return g;
    }

    /// <summary>Coloca un modelo GLB apoyado en y, centrado en x,z, con altura opcional.</summary>
    public Node3D? Modelo(string nombre, float x, float y, float z, float rot = 0, float alto = 0, Node3D? padre = null, bool colision = false)
    {
        var ps = GD.Load<PackedScene>(RutaModelos + nombre + ".glb");
        if (ps is null) { GD.PushWarning("Falta el modelo " + nombre); return null; }
        var m = ps.Instantiate<Node3D>();
        var g = new Node3D { Position = new Vector3(x, y, z), Rotation = new Vector3(0, rot, 0), Name = nombre };
        g.AddChild(m);
        (padre ?? Raiz).AddChild(g);
        var caja = Aabb(m, Transform3D.Identity);
        if (alto > 0 && caja.Size.Y > 0.001f)
        {
            var s = alto / caja.Size.Y;
            m.Scale = Vector3.One * s;
            caja = Aabb(m, Transform3D.Identity.Scaled(Vector3.One * s));
        }
        var c = caja.GetCenter();
        m.Position = new Vector3(-c.X, -caja.Position.Y, -c.Z);
        foreach (var mi in Mallas(m)) mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        if (colision && padre is null)
            Solido(g, new Vector3(caja.Size.X, caja.Size.Y, caja.Size.Z), new Vector3(0, caja.Size.Y / 2, 0));
        return g;
    }

    static IEnumerable<MeshInstance3D> Mallas(Node n)
    {
        if (n is MeshInstance3D mi) yield return mi;
        foreach (var h in n.GetChildren())
            foreach (var x in Mallas(h)) yield return x;
    }

    /// <summary>Caja que envuelve todas las mallas de un nodo (antes de agregarle posición propia).</summary>
    static Aabb Aabb(Node3D raiz, Transform3D baseT)
    {
        Aabb? total = null;
        void Rec(Node n, Transform3D t)
        {
            var tt = n is Node3D n3 && n != raiz ? t * n3.Transform : t;
            if (n is MeshInstance3D mi && mi.Mesh is not null)
            {
                var a = tt * mi.Mesh.GetAabb();
                total = total is null ? a : total.Value.Merge(a);
            }
            foreach (var h in n.GetChildren()) Rec(h, tt);
        }
        Rec(raiz, baseT);
        return total ?? new Aabb(Vector3.Zero, Vector3.One * 0.1f);
    }

    // ---------- ambiente y luz ----------

    void Ambiente3D()
    {
        var cielo = new ProceduralSkyMaterial
        {
            SkyTopColor = Materiales.Hex("#aeb8c0"), SkyHorizonColor = Materiales.Hex("#d9dcdc"),
            GroundBottomColor = Materiales.Hex("#6d6a64"), GroundHorizonColor = Materiales.Hex("#bdbab2"), SunAngleMax = 30,
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = cielo },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightSkyContribution = 0.55f, AmbientLightEnergy = 0.9f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapExposure = 0.94f, TonemapWhite = 8f,
            // brillo solo en lo realmente intenso (LEDs, pantallas): sin halos lechosos alrededor de los paneles
            GlowEnabled = true, GlowIntensity = 0.16f, GlowBloom = 0f, GlowHdrThreshold = 2.2f, GlowHdrScale = 1.5f,
            SsaoEnabled = true, SsilEnabled = true,
            AdjustmentEnabled = true, AdjustmentSaturation = 1.05f, AdjustmentContrast = 1.03f,
        };
        Ambiente = new WorldEnvironment { Environment = env, Name = "Ambiente" };
        AddChild(Ambiente);
        // Sonda de reflejos para la sala (vidrios, metales, pantallas)
        AddChild(new ReflectionProbe
        {
            Position = new Vector3(0, ALTO / 2, 0), Size = new Vector3(AN * 2, ALTO, FO * 2), BoxProjection = true, Interior = true,
            UpdateMode = ReflectionProbe.UpdateModeEnum.Once, AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled, Intensity = 0.3f,
        });
    }

    void Luces()
    {
        // Luz del día que entra por el ventanal (norte): cielo nublado de Lima, luz difusa
        Sol = new DirectionalLight3D { Name = "LuzVentanal", LightEnergy = 1.6f, LightColor = Materiales.Hex("#eef1f3"), ShadowEnabled = true, ShadowBias = 0.03f, ShadowNormalBias = 1.2f, ShadowBlur = 1.5f };
        AddChild(Sol);
        Sol.LookAtFromPosition(new Vector3(-3, 7, -14), new Vector3(1, 0, 1));
        Sol.DirectionalShadowMaxDistance = 30;

        var panel = Materiales.Get("panel_luz");
        for (var x = -6f; x <= 6.01f; x += 3)
            for (var z = -4.5f; z <= 4.51f; z += 3)
            {
                Caja(this, new Vector3(0.6f, 0.03f, 1.2f), new Vector3(x, ALTO - 0.015f, z), panel, 0, false);
                // panel LED empotrado: alumbra hacia abajo en un cono ancho (con sombras en calidad Alta/Ultra)
                var l = new SpotLight3D
                {
                    Position = new Vector3(x, ALTO - 0.04f, z), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0),
                    LightEnergy = 1.5f, SpotRange = 5.2f, SpotAngle = 72, SpotAngleAttenuation = 0.6f, SpotAttenuation = 1.1f,
                    LightColor = Materiales.Hex("#fff4e4"), ShadowEnabled = false, ShadowBlur = 2.0f, ShadowBias = 0.04f, LightSpecular = 0.35f,
                    LightSize = 0.5f,
                };
                AddChild(l);
                LucesTecho.Add(l);
                // un poco de luz que rebota en el techo y las paredes altas
                var rebote = new OmniLight3D { Position = new Vector3(x, ALTO - 0.6f, z), LightEnergy = 0.18f, OmniRange = 4.5f, OmniAttenuation = 1.5f, LightColor = Materiales.Hex("#fff6e8"), ShadowEnabled = false, LightSpecular = 0 };
                AddChild(rebote);
            }
        // Luces de emergencia: apagadas; se encienden en un corte de luz (Fase 4)
        foreach (var (pos, rot) in new[] { (new Vector3(-1, 2.55f, FO - 0.08f), Mathf.Pi), (new Vector3(-AN + 0.08f, 2.55f, -1), Mathf.Pi / 2), (new Vector3(AN - 0.08f, 2.55f, 0), -Mathf.Pi / 2) })
        {
            var g = new Node3D { Position = pos, Rotation = new Vector3(0, rot, 0) };
            AddChild(g);
            Caja(g, new Vector3(0.34f, 0.12f, 0.1f), Vector3.Zero, Materiales.Get("blanco"));
            LedsEmergencia.Add(Caja(g, new Vector3(0.02f, 0.01f, 0.01f), new Vector3(0.12f, 0.02f, 0.051f), Materiales.Get("led_verde"), 0, false));
            var s = new SpotLight3D { Position = new Vector3(0, -0.1f, 0.1f), LightEnergy = 0, SpotRange = 16, SpotAngle = 50, LightColor = Materiales.Hex("#fffbe6") };
            g.AddChild(s);
            s.LookAt(g.ToGlobal(new Vector3(0, -2.5f, 4)));
            LucesEmergencia.Add(s);
        }
    }

    // ---------- piso, techo, paredes, ventanal ----------

    void Pared(float x1, float z1, float x2, float z2, float y1 = 0, float y2 = ALTO, string mat = "pared", float grosor = 0.12f, bool colision = true)
    {
        var largo = new Vector2(x2 - x1, z2 - z1).Length();
        var rot = -Mathf.Atan2(z2 - z1, x2 - x1);
        var pos = new Vector3((x1 + x2) / 2, (y1 + y2) / 2, (z1 + z2) / 2);
        Caja(Raiz, new Vector3(largo, y2 - y1, grosor), pos, Materiales.Get(mat), rot);
        if (colision) Solido(Raiz, new Vector3(largo, ALTO, grosor), new Vector3(pos.X, ALTO / 2, pos.Z), rot);
    }

    void Estructura()
    {
        // piso con colisión (el jugador camina sobre él) y techo
        var piso = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(AN * 2, FO * 2) }, MaterialOverride = Materiales.Get("alfombra"), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(piso);
        Solido(this, new Vector3(AN * 2 + 2, 0.2f, FO * 2 + 2), new Vector3(0, -0.1f, 0));
        var techo = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(AN * 2, FO * 2), FlipFaces = true }, MaterialOverride = Materiales.Get("techo"), Position = new Vector3(0, ALTO, 0) };
        AddChild(techo);
        Caja(this, new Vector3(AN * 2 + 0.4f, 0.1f, FO * 2 + 0.4f), new Vector3(0, ALTO + 0.06f, 0), Materiales.Get("concreto"));   // losa (bloquea el sol)

        // Pared norte: ventanal hacia Lima (antepecho, vidrio y parteluces)
        Pared(-AN, -FO, AN, -FO, 0, 0.85f, colision: false);
        Pared(-AN, -FO, AN, -FO, 2.55f, ALTO, colision: false);
        Solido(this, new Vector3(AN * 2, ALTO, 0.12f), new Vector3(0, ALTO / 2, -FO));
        for (var x = -AN; x <= AN + 0.01f; x += 1.8f) Caja(this, new Vector3(0.08f, 1.7f, 0.14f), new Vector3(x, 1.7f, -FO), Materiales.Get("aluminio"));
        Caja(this, new Vector3(AN * 2, 0.06f, 0.16f), new Vector3(0, 0.88f, -FO), Materiales.Get("aluminio"));
        Caja(this, new Vector3(AN * 2, 0.06f, 0.16f), new Vector3(0, 2.52f, -FO), Materiales.Get("aluminio"));
        Caja(this, new Vector3(AN * 2, 1.64f, 0.02f), new Vector3(0, 1.7f, -FO), Materiales.Get("vidrio"), 0, false);
        // las otras paredes (con una franja de color de marca en la pared este)
        Pared(-AN, -FO, -AN, FO);
        Pared(AN, -FO, AN, FO, mat: "pared_acento");
        Pared(-AN, FO, -1.6f, FO);
        Pared(-0.4f, FO, AN, FO);
        Pared(-1.6f, FO, -0.4f, FO, 2.2f, ALTO, colision: false);
        // la puerta sur (x = -1) es automática y da al pasillo de la Fase 7: ver OficinaAnexo.cs
        // zócalo
        Caja(this, new Vector3(AN * 2, 0.1f, 0.02f), new Vector3(0, 0.05f, FO - 0.07f), Materiales.Get("plastico"), 0, false);
        Caja(this, new Vector3(0.02f, 0.1f, FO * 2), new Vector3(-AN + 0.07f, 0.05f, 0), Materiales.Get("plastico"), 0, false);
        Caja(this, new Vector3(0.02f, 0.1f, FO * 2), new Vector3(AN - 0.07f, 0.05f, 0), Materiales.Get("plastico"), 0, false);
        // Logo de Andes Data en la pared este
        Texto(this, "ANDES DATA", new Vector3(AN - 0.065f, 2.05f, -5.2f), 0.32f, Materiales.Hex("#e3f3f8"), -Mathf.Pi / 2);
        Texto(this, "Consultora de análisis de datos", new Vector3(AN - 0.065f, 1.76f, -5.2f), 0.13f, Materiales.Hex("#ff8ab5"), -Mathf.Pi / 2);

        // Vista de Lima por la ventana
        var vista = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(46, 14) }, Position = new Vector3(0, 1.0f, -FO - 9),
            MaterialOverride = new StandardMaterial3D { AlbedoTexture = Materiales.VistaLima(), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1.05f, 1.05f, 1.05f) },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(vista);
    }

    // ---------- mobiliario ----------

    Node3D Silla(float x, float z, float rot, Node3D padre)
    {
        var g = Grupo(x, z, rot, padre);
        var tela = Materiales.Get("tela");
        Caja(g, new Vector3(0.48f, 0.08f, 0.46f), new Vector3(0, 0.47f, 0), tela);
        Caja(g, new Vector3(0.46f, 0.55f, 0.06f), new Vector3(0, 0.82f, 0.24f), tela).Rotation = new Vector3(-0.1f, 0, 0);
        Cilindro(g, 0.025f, 0.025f, 0.36f, new Vector3(0, 0.27f, 0), Materiales.Get("metal"), 10);
        for (var i = 0; i < 5; i++)
        {
            var a = i * 1.2566f;
            Caja(g, new Vector3(0.04f, 0.03f, 0.3f), new Vector3(Mathf.Sin(a) * 0.14f, 0.07f, Mathf.Cos(a) * 0.14f), Materiales.Get("plastico"), a);
        }
        foreach (var s in new[] { -1, 1 }) Caja(g, new Vector3(0.05f, 0.04f, 0.3f), new Vector3(s * 0.26f, 0.66f, 0.02f), Materiales.Get("plastico"));
        return g;
    }

    /// <summary>Escritorio con monitor, teclado y silla. La persona se sienta del lado +z local.</summary>
    (Node3D g, Node3D mon) Escritorio(float x, float z, float rot, string tipo, bool conSilla = true)
    {
        var g = Grupo(x, z, rot);
        Caja(g, new Vector3(1.4f, 0.03f, 0.75f), new Vector3(0, 0.74f, 0), Materiales.Get("madera"));
        foreach (var s in new[] { -1, 1 }) Caja(g, new Vector3(0.04f, 0.72f, 0.68f), new Vector3(s * 0.66f, 0.37f, 0), Materiales.Get("metal"));
        Caja(g, new Vector3(1.3f, 0.35f, 0.02f), new Vector3(0, 0.5f, -0.33f), Materiales.Get("blanco"));
        Caja(g, new Vector3(1.4f, 0.38f, 0.02f), new Vector3(0, 0.94f, -0.385f), Materiales.Get("tabique"));
        var mon = new Node3D { Position = new Vector3(0, 0.755f, -0.18f) };
        g.AddChild(mon);
        Caja(mon, new Vector3(0.22f, 0.015f, 0.16f), new Vector3(0, 0.008f, 0), Materiales.Get("plastico"));
        Caja(mon, new Vector3(0.04f, 0.28f, 0.03f), new Vector3(0, 0.15f, -0.02f), Materiales.Get("plastico"));
        Caja(mon, new Vector3(0.6f, 0.36f, 0.03f), new Vector3(0, 0.42f, 0), Materiales.Get("negro"));
        var tex = Materiales.Pantalla(tipo, (int)(Azar() * 1000));
        var pan = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.565f, 0.325f) }, Position = new Vector3(0, 0.425f, 0.016f),
            MaterialOverride = new StandardMaterial3D { AlbedoTexture = tex, EmissionEnabled = true, EmissionTexture = tex, Emission = Colors.White, EmissionEnergyMultiplier = 0.55f, Roughness = 0.35f, AlbedoColor = new Color(0.55f, 0.55f, 0.55f) },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        mon.AddChild(pan);
        Caja(g, new Vector3(0.44f, 0.02f, 0.14f), new Vector3(0, 0.765f, 0.12f), Materiales.Get("plastico"));   // teclado
        Caja(g, new Vector3(0.06f, 0.02f, 0.1f), new Vector3(0.32f, 0.765f, 0.13f), Materiales.Get("plastico")); // mouse
        string[] tazas = { "#ffffff", "#1b7a9a", "#ff2e7e" };
        Cilindro(g, 0.04f, 0.035f, 0.1f, new Vector3(-0.5f, 0.8f, 0.1f), Materiales.Color3(tazas[(int)(Azar() * 3) % 3], 0.4f), 16);
        if (Azar() > 0.4f) Caja(g, new Vector3(0.22f, 0.03f, 0.3f), new Vector3(-0.38f, 0.77f, -0.05f), Materiales.Get("blanco"), 0.2f);
        if (conSilla) Silla(0, 0.6f, 0, g);
        Solido(g, new Vector3(1.4f, 0.76f, 0.8f), new Vector3(0, 0.38f, 0));
        return (g, mon);
    }

    void Escritorios()
    {
        var (g, mon) = Escritorio(0, Fila1Z, 0, "yo");
        Usable(mon, "pc", new Vector3(0.7f, 0.5f, 0.2f), new Vector3(0, 0.42f, 0));
        Usable(g, "pc", new Vector3(1.0f, 0.2f, 0.5f), new Vector3(0, 0.8f, 0.1f));
        TextoMiPantalla = Texto(mon, "Andes Data\nPulsa E para iniciar sesión", new Vector3(0, 0.43f, 0.018f), 0.03f, Materiales.Hex("#e3f3f8"));
        CamaraPc = g.ToGlobal(new Vector3(0, 1.17f, 0.42f));
        MiraPc = g.ToGlobal(new Vector3(0, 1.17f, -0.18f));
        Escritorio(-1.45f, Fila1Z, 0, "tabla"); Escritorio(1.45f, Fila1Z, 0, "grafico");
        Escritorio(-1.45f, Fila2Z, Mathf.Pi, "grafico"); Escritorio(0, Fila2Z, Mathf.Pi, "tabla"); Escritorio(1.45f, Fila2Z, Mathf.Pi, "tabla");
        // escritorios de Carla (junto a la ventana) y Diego, y la isla de Ana
        Escritorio(-5.5f, -5.4f, Mathf.Pi, "grafico"); Escritorio(5.2f, -4.8f, Mathf.Pi, "tabla");
        Escritorio(-4.5f, 1.8f, 0, "tabla"); Escritorio(-3.05f, 1.8f, 0, "grafico");
        Modelo("stationery_supplies", 0.45f, 0.755f, Fila1Z - 0.05f, 0.3f);
        Modelo("stationery_supplies", -5.1f, 0.755f, -5.35f, 2.8f);
        Modelo("stationery_supplies", 5.6f, 0.755f, -4.75f, 3.4f);
    }

    void ColumnasZonaSegura()
    {
        foreach (var c in Columnas)
        {
            Caja(this, new Vector3(0.55f, ALTO, 0.55f), new Vector3(c.X, ALTO / 2, c.Y), Materiales.Get("pared"));
            Solido(this, new Vector3(0.6f, ALTO, 0.6f), new Vector3(c.X, ALTO / 2, c.Y));
            foreach (var (dx, dz, r) in new[] { (0f, 0.281f, 0f), (0f, -0.281f, Mathf.Pi), (0.281f, 0f, Mathf.Pi / 2), (-0.281f, 0f, -Mathf.Pi / 2) })
                Cartel(new Vector3(c.X + dx, 1.75f, c.Y + dz), r, 0.4f, 0.4f, "#0a8f3c", "ZONA\nSEGURA\nen caso de sismo", 0.058f);
        }
    }

    void CuartoServidores()
    {
        const float x1 = 6.0f, z1 = 3.0f;
        Pared(x1, z1, AN, z1);
        Caja(this, new Vector3(0.06f, ALTO, 0.06f), new Vector3(x1, ALTO / 2, z1), Materiales.Get("aluminio"));
        Caja(this, new Vector3(0.03f, ALTO - 0.1f, FO - z1 - 1.2f), new Vector3(x1, ALTO / 2, (z1 + 1.2f + FO) / 2), Materiales.Get("vidrio"), 0, false);
        Solido(this, new Vector3(0.1f, ALTO, FO - z1 - 1.2f), new Vector3(x1, ALTO / 2, (z1 + 1.2f + FO) / 2));
        Caja(this, new Vector3(0.06f, 0.06f, FO - z1), new Vector3(x1, ALTO - 0.05f, (z1 + FO) / 2), Materiales.Get("aluminio"));
        Caja(this, new Vector3(0.06f, 2.1f, 0.06f), new Vector3(x1, 1.05f, z1 + 1.2f), Materiales.Get("aluminio"));
        Caja(this, new Vector3(0.9f, 2.08f, 0.03f), new Vector3(x1 + 0.42f, 1.04f, z1 + 0.3f), Materiales.Get("vidrio"), -1.2f, false);
        Cartel(new Vector3(x1 - 0.04f, 2.3f, z1 + 0.6f), -Mathf.Pi / 2, 0.78f, 0.22f, "#1c1e20", "CUARTO DE SERVIDORES", 0.052f, "#f2f1ec");
        // rack con servidores y luces
        var rack = Grupo(8.3f, 5.4f, -Mathf.Pi / 2);
        Caja(rack, new Vector3(0.62f, 2.0f, 0.9f), new Vector3(0, 1.0f, 0), Materiales.Get("rack"));
        for (var i = 0; i < 9; i++)
        {
            var y = 0.25f + i * 0.19f;
            Caja(rack, new Vector3(0.56f, 0.15f, 0.02f), new Vector3(0, y, 0.455f), Materiales.Get("metal_oscuro"));
            for (var k = 0; k < 4; k++)
                LedsRack.Add(Caja(rack, new Vector3(0.018f, 0.012f, 0.01f), new Vector3(-0.22f + k * 0.03f, y + 0.03f, 0.466f), Materiales.Get("led_verde"), 0, false));
        }
        Usable(rack, "servidor", new Vector3(0.7f, 2.0f, 1.0f), new Vector3(0, 1.0f, 0));
        Solido(rack, new Vector3(0.62f, 2.0f, 0.9f), new Vector3(0, 1.0f, 0));
        // router de internet sobre una repisa
        var router = Grupo(6.6f, 6.75f, Mathf.Pi);
        Caja(router, new Vector3(0.7f, 0.03f, 0.3f), new Vector3(0, 1.2f, 0), Materiales.Get("madera"));
        Caja(router, new Vector3(0.3f, 0.05f, 0.2f), new Vector3(0, 1.245f, 0), Materiales.Get("blanco"));
        foreach (var s in new[] { -1, 1 }) Cilindro(router, 0.008f, 0.008f, 0.18f, new Vector3(s * 0.12f, 1.36f, -0.08f), Materiales.Get("negro"), 6);
        for (var i = 0; i < 4; i++)
            LedsRouter.Add(Caja(router, new Vector3(0.014f, 0.014f, 0.01f), new Vector3(-0.09f + i * 0.06f, 1.25f, 0.101f), Materiales.Get("led_verde"), 0, false));
        Usable(router, "router", new Vector3(0.5f, 0.35f, 0.4f), new Vector3(0, 1.3f, 0));
        // UPS y aire acondicionado
        var ups = Grupo(7.3f, 6.55f, Mathf.Pi);
        Caja(ups, new Vector3(0.25f, 0.45f, 0.55f), new Vector3(0, 0.225f, 0), Materiales.Get("negro"));
        LedUps = Caja(ups, new Vector3(0.08f, 0.04f, 0.01f), new Vector3(0, 0.38f, 0.276f), Materiales.Get("led_verde"), 0, false);
        Solido(ups, new Vector3(0.3f, 0.5f, 0.6f), new Vector3(0, 0.25f, 0));
        Caja(this, new Vector3(0.9f, 0.3f, 0.22f), new Vector3(7.5f, 2.4f, FO - 0.2f), Materiales.Get("blanco"));
    }

    void Cocina()
    {
        Caja(this, new Vector3(0.6f, 0.9f, 3.2f), new Vector3(-AN + 0.36f, 0.45f, 4.6f), Materiales.Get("blanco"));
        Caja(this, new Vector3(0.64f, 0.04f, 3.24f), new Vector3(-AN + 0.36f, 0.92f, 4.6f), Materiales.Get("concreto"));
        Solido(this, new Vector3(0.7f, 0.95f, 3.2f), new Vector3(-AN + 0.35f, 0.47f, 4.6f));
        var cafetera = Grupo(-AN + 0.38f, 4.0f, Mathf.Pi / 2);
        Caja(cafetera, new Vector3(0.3f, 0.38f, 0.32f), new Vector3(0, 1.13f, 0), Materiales.Get("negro"));
        Caja(cafetera, new Vector3(0.24f, 0.06f, 0.06f), new Vector3(0, 1.2f, 0.17f), Materiales.Get("metal"));
        Usable(cafetera, "cafe", new Vector3(0.4f, 0.45f, 0.4f), new Vector3(0, 1.13f, 0));
        var bidon = Grupo(-AN + 0.4f, 6.55f, Mathf.Pi / 2);
        Caja(bidon, new Vector3(0.32f, 0.95f, 0.32f), new Vector3(0, 0.475f, 0), Materiales.Get("blanco"));
        var agua = Cilindro(bidon, 0.14f, 0.14f, 0.45f, new Vector3(0, 1.18f, 0), new StandardMaterial3D { AlbedoColor = new Color(0.47f, 0.72f, 0.9f, 0.55f), Roughness = 0.1f, Transparency = BaseMaterial3D.TransparencyEnum.Alpha }, 20);
        agua.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Usable(bidon, "agua", new Vector3(0.4f, 1.4f, 0.4f), new Vector3(0, 0.7f, 0));
        Solido(bidon, new Vector3(0.34f, 1.4f, 0.34f), new Vector3(0, 0.7f, 0));
        Caja(this, new Vector3(0.7f, 1.8f, 0.65f), new Vector3(-AN + 0.4f, 0.9f, 2.5f), Materiales.Get("metal"));   // refri
        Solido(this, new Vector3(0.75f, 1.8f, 0.7f), new Vector3(-AN + 0.4f, 0.9f, 2.5f));
    }

    void Sala()
    {
        foreach (var (x, z) in new[] { (-8.5f, -6.4f), (8.4f, -6.4f), (-2.3f, 6.5f), (5.5f, 2.5f) })
        {
            Modelo("potted_plant_02", x, 0, z, Azar() * 6, 1.25f);
            Solido(this, new Vector3(0.45f, 1.2f, 0.45f), new Vector3(x, 0.6f, z));
        }
        Modelo("sofa_02", -5.2f, 0, 6.45f, Mathf.Pi, 0, null, true);
        Modelo("modern_coffee_table_01", -5.2f, 0, 5.35f, 0, 0, null, true);
        Modelo("modern_arm_chair_01", -6.75f, 0, 5.2f, Mathf.Pi / 2, 0, null, true);
        Modelo("modern_arm_chair_01", -3.65f, 0, 5.2f, -Mathf.Pi / 2, 0, null, true);
        Modelo("drawer_cabinet", -AN + 0.3f, 0, -3.6f, Mathf.Pi / 2, 0, null, true);
        Modelo("drawer_cabinet", 6.6f, 0, -6.7f, 0, 0, null, true);
        // el .glb viene en otra unidad (21 de alto): se escala a 1,9 m para que no atraviese el cuarto de servidores
        Modelo("steel_frame_shelves_01", AN - 0.3f, 0, 3.75f, -Mathf.Pi / 2, 1.9f, null, true);
        Modelo("WetFloorSign_01", -7.7f, 0, 3.4f, 0.5f, 0, null, true);
    }

    void PizarraYReloj()
    {
        // pizarra con el avance (pared sur)
        var g = new Node3D { Position = new Vector3(2.5f, 1.55f, FO - 0.075f), Rotation = new Vector3(0, Mathf.Pi, 0) };
        AddChild(g);
        Caja(g, new Vector3(2.28f, 1.18f, 0.03f), new Vector3(0, 0, -0.015f), Materiales.Get("aluminio"));
        Caja(g, new Vector3(2.2f, 1.1f, 0.01f), new Vector3(0, 0, 0.005f), Materiales.Color3("#fbfbf9", 0.25f), 0, false);
        Pizarra = Texto(g, "", new Vector3(-1.02f, 0.47f, 0.012f), 0.06f, Materiales.Hex("#1b4f9c"), 0, 1900);
        Pizarra.HorizontalAlignment = HorizontalAlignment.Left;
        Pizarra.VerticalAlignment = VerticalAlignment.Top;
        Pizarra.Font = GD.Load<FontFile>("res://assets/fonts/Inter-SemiBold.ttf");
        Usable(g, "pizarra", new Vector3(2.2f, 1.1f, 0.1f), Vector3.Zero);

        // reloj de pared con la hora real
        var r = new Node3D { Position = new Vector3(AN - 0.07f, 2.2f, -2.5f), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) };
        AddChild(r);
        var cara = Cilindro(r, 0.22f, 0.22f, 0.03f, Vector3.Zero, Materiales.Color3("#ffffff", 0.3f), 40);
        cara.Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        var aro = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.21f, OuterRadius = 0.235f }, MaterialOverride = Materiales.Get("negro"), Rotation = new Vector3(Mathf.Pi / 2, 0, 0) };
        r.AddChild(aro);
        for (var i = 0; i < 12; i++)
        {
            var a = i * Mathf.Pi / 6;
            Caja(r, new Vector3(0.012f, 0.03f, 0.005f), new Vector3(Mathf.Sin(a) * 0.18f, Mathf.Cos(a) * 0.18f, 0.017f), Materiales.Get("negro"), 0, false).Rotation = new Vector3(0, 0, -a);
        }
        Node3D Aguja(float largo, float ancho, string mat, float z)
        {
            var p = new Node3D { Position = new Vector3(0, 0, z) };
            r.AddChild(p);
            Caja(p, new Vector3(ancho, largo, 0.004f), new Vector3(0, largo / 2 - 0.02f, 0), Materiales.Get(mat), 0, false);
            return p;
        }
        AgujaHora = Aguja(0.1f, 0.014f, "negro", 0.02f);
        AgujaMin = Aguja(0.16f, 0.009f, "negro", 0.024f);
        AgujaSeg = Aguja(0.17f, 0.004f, "rojo", 0.028f);
    }

    /// <summary>Mueve las agujas del reloj según la hora real de la computadora.</summary>
    public void ActualizarReloj()
    {
        var t = Time.GetTimeDictFromSystem();
        float h = (int)t["hour"], m = (int)t["minute"], s = (int)t["second"];
        AgujaHora.Rotation = new Vector3(0, 0, -((h % 12) + m / 60f) * Mathf.Pi / 6);
        AgujaMin.Rotation = new Vector3(0, 0, -m * Mathf.Pi / 30);
        AgujaSeg.Rotation = new Vector3(0, 0, -s * Mathf.Pi / 30);
    }

    void Seguridad()
    {
        // plano de evacuación, letrero de salida, rutas, puerta, extintor y sirena
        Cartel(new Vector3(1.4f, 1.5f, FO - 0.07f), Mathf.Pi, 0.6f, 0.42f, "#ffffff", "PLANO DE EVACUACIÓN\n\nUsted está aquí  →  SALIDA", 0.03f, "#0a8f3c");
        var salida = Cartel(new Vector3(-1, 2.38f, FO - 0.075f), Mathf.Pi, 0.6f, 0.22f, "#0a8f3c", "SALIDA  ➜", 0.09f);
        salida.GetChild<MeshInstance3D>(0).MaterialOverride = Materiales.Emisivo("#0a8f3c", 1.2f);
        foreach (var (x, z, r) in new[] { (-AN + 0.07f, -3f, Mathf.Pi / 2), (AN - 0.07f, -3f, -Mathf.Pi / 2), (-AN + 0.07f, 1.6f, Mathf.Pi / 2) })
            Cartel(new Vector3(x, 2.2f, z), r, 0.5f, 0.18f, "#0a8f3c", "RUTA DE EVACUACIÓN", 0.05f);
        var ext = Grupo(0.2f, FO - 0.18f);
        Cilindro(ext, 0.08f, 0.08f, 0.5f, new Vector3(0, 0.65f, 0), Materiales.Get("rojo"), 18);
        Cilindro(ext, 0.03f, 0.04f, 0.08f, new Vector3(0, 0.94f, 0), Materiales.Get("negro"), 10);
        Cartel(new Vector3(0.2f, 1.35f, FO - 0.075f), Mathf.Pi, 0.22f, 0.3f, "#c8201d", "EXTINTOR", 0.032f);
        var sirena = Cilindro(this, 0.07f, 0.07f, 0.08f, new Vector3(-2.0f, 2.45f, FO - 0.1f), Materiales.Get("rojo"), 16);
        sirena.Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        Modelo("fire_alarm", -2.7f, 1.45f, FO - 0.08f, Mathf.Pi);
    }

    void Impresora()
    {
        // impresora del área de datos (Fase 7: es un equipo con estado propio que puede fallar)
        var imp = Grupo(4.6f, 0.2f);
        Equipos["impresora_datos"] = ArmarImpresora(imp, "impresora_datos");
    }

    /// <summary>Escribe el avance en la pizarra (pintarPizarra del HTML).</summary>
    public void PintarPizarra(IReadOnlyList<Core.Caso> casos, Core.Estado e)
    {
        var hechos = 0;
        var sb = new System.Text.StringBuilder("Casos del primer bloque\n\n");
        foreach (var c in casos)
        {
            var ok = e.Est(c.Id).Hecho;
            if (ok) hechos++;
            sb.Append(ok ? "✔  " : "☐  ").Append(c.Id).Append(". ").Append(c.Titulo).Append('\n');
        }
        sb.Append($"\n{hechos} de {casos.Count} resueltos  ·  Simulacro nacional: revisar rutas de evacuación");
        Pizarra.Text = sb.ToString();
    }
}
