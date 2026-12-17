using System.Collections.Generic;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Fase 7.1: ampliación de Andes Data. La oficina original pasa a ser el Departamento de análisis de datos;
/// su puerta sur (x = -1) se abre sola y da a un pasillo con dos departamentos nuevos:
///
///   z  7 ── pared sur de Análisis de datos (puerta automática en x = -1)
///   z  7..10  pasillo (directorio, recepción y almacén al fondo, todavía en remodelación)
///   z 10 ── puertas: Soporte técnico (x = -4,5) y Centro de servidores y redes (x = 4,5)
///   z 10..17  Soporte técnico (x -9..0)  |  Centro de servidores y redes (x 0..9)
///
/// Todo lo sólido es StaticBody3D en la capa 1: con eso se hornea la malla de navegación de los NPC.
/// </summary>
public partial class Oficina
{
    public const float PasilloSur = 10f, Sur = 17f;

    /// <summary>Equipos físicos que el jugador repara (impresoras, router, banco de PC): sus luces cambian con su estado.</summary>
    public sealed class Equipo3D
    {
        public string Clave = "";
        public Node3D Nodo = null!;
        public readonly List<MeshInstance3D> Leds = new();
        public MeshInstance3D? Pantalla;
        public Label3D? Texto;
    }

    public readonly Dictionary<string, Equipo3D> Equipos = new();
    public readonly List<PuertaAutomatica> PuertasAuto = new();
    public NavigationRegion3D Navegable { get; private set; } = null!;
    public Label3D TableroTickets { get; private set; } = null!;

    /// <summary>Lugares nuevos para "Ir directo", la flecha guía y las rutinas de los NPC.</summary>
    static readonly Dictionary<string, Lugar> LugaresAnexo = new()
    {
        ["pasillo"] = new(new(-1, 0, 8.4f), new(-1, 9.5f)),
        ["soporte"] = new(new(-4.5f, 0, 11.0f), new(-4.5f, 13f)),
        ["redes"] = new(new(4.5f, 0, 11.0f), new(4.5f, 13f)),
        ["banco_pc"] = new(new(-7.45f, 0, 13.2f), new(-8.4f, 13.2f)),
        ["impresora_soporte"] = new(new(-1.0f, 0, 15.5f), new(-1.0f, 16.4f)),
        ["impresora_datos"] = new(new(4.6f, 0, 1.05f), new(4.6f, 0.2f)),
        ["rack_red"] = new(new(3.2f, 0, 15.2f), new(3.2f, 16.3f)),
        ["almacen"] = new(new(-5.5f, 0, 15.6f), new(-5.5f, 16.6f)),
        ["patricia"] = new(new(-3.0f, 0, 12.3f), new(-3.0f, 13.9f)),
        ["servidor_linux"] = new(new(5.75f, 0, 15.0f), new(5.75f, 16.4f)),
        ["puesto_remoto"] = new(new(-1.55f, 0, 14.7f), new(-1.55f, 13.2f)),
        ["julio"] = new(new(4.05f, 0, 14.0f), new(4.05f, 15.4f)),
    };

    static Oficina()
    {
        foreach (var (k, v) in LugaresAnexo) Lugares[k] = v;
    }

    void Anexo()
    {
        PisoYTecho();
        ParedesAnexo();
        LucesAnexo();
        Pasillo();
        Soporte();
        Redes();
        Alas();
        PuertasAlas();
    }

    // ---------- estructura ----------

    void PisoYTecho()
    {
        const float z0 = FO, z1 = Sur;
        var largo = z1 - z0;
        var piso = new Node3D { Name = "PisoAnexo" };
        AddChild(piso);
        // pasillo y soporte: vinílico; centro de redes: piso técnico elevado (con una rampa corta en la puerta)
        Caja(piso, new Vector3(AN * 2, 0.02f, PasilloSur - z0), new Vector3(0, -0.01f, (z0 + PasilloSur) / 2), Materiales.Get("vinilo"), 0, false);
        Caja(piso, new Vector3(AN, 0.02f, z1 - PasilloSur), new Vector3(-AN / 2, -0.01f, (PasilloSur + z1) / 2), Materiales.Get("vinilo"), 0, false);
        Caja(piso, new Vector3(AN, 0.04f, z1 - PasilloSur), new Vector3(AN / 2, 0.0f, (PasilloSur + z1) / 2), Materiales.Get("piso_tecnico"), 0, false);
        Solido(this, new Vector3(AN * 2 + 2, 0.2f, largo + 1), new Vector3(0, -0.1f, (z0 + z1) / 2 + 0.5f));
        var techo = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(AN * 2, largo), FlipFaces = true }, MaterialOverride = Materiales.Get("techo"), Position = new Vector3(0, ALTO, (z0 + z1) / 2) };
        AddChild(techo);
        Caja(this, new Vector3(AN * 2 + 0.4f, 0.1f, largo + 0.4f), new Vector3(0, ALTO + 0.06f, (z0 + z1) / 2), Materiales.Get("concreto"));
    }

    void ParedesAnexo()
    {
        // extremos del pasillo y contorno de los departamentos
        // al fondo del pasillo, un vano de puerta a cada lado: recepción (oeste) y almacén de equipos (este)
        foreach (var x in new[] { -AN, AN })
        {
            Pared(x, FO, x, PuertaAlaZ - 0.6f);
            Pared(x, PuertaAlaZ + 0.6f, x, Sur);
            Pared(x, PuertaAlaZ - 0.6f, x, PuertaAlaZ + 0.6f, 2.2f, ALTO, colision: false);
        }
        Pared(-AN, Sur, AN, Sur);
        // pared sur del pasillo con dos vanos de puerta (soporte y redes) y un vidrio hacia el centro de redes
        Pared(-AN, PasilloSur, -5.1f, PasilloSur);
        Pared(-3.9f, PasilloSur, 0.6f, PasilloSur);
        Pared(3.6f, PasilloSur, 3.9f, PasilloSur, mat: "pared_redes");
        Pared(5.1f, PasilloSur, AN, PasilloSur, mat: "pared_redes");
        Pared(-5.1f, PasilloSur, -3.9f, PasilloSur, 2.2f, ALTO, colision: false);
        Pared(3.9f, PasilloSur, 5.1f, PasilloSur, 2.2f, ALTO, colision: false);
        // ventanal del centro de redes hacia el pasillo (se ven los racks con sus luces)
        Pared(0.6f, PasilloSur, 3.6f, PasilloSur, 0, 0.9f, "pared_redes", colision: false);
        Pared(0.6f, PasilloSur, 3.6f, PasilloSur, 2.3f, ALTO, "pared_redes", colision: false);
        Solido(this, new Vector3(3.0f, ALTO, 0.12f), new Vector3(2.1f, ALTO / 2, PasilloSur));
        Caja(this, new Vector3(3.0f, 1.4f, 0.02f), new Vector3(2.1f, 1.6f, PasilloSur), Materiales.Get("vidrio"), 0, false);
        foreach (var x in new[] { 0.6f, 2.1f, 3.6f }) Caja(this, new Vector3(0.05f, 1.45f, 0.14f), new Vector3(x, 1.6f, PasilloSur), Materiales.Get("aluminio"));
        // tabique entre soporte y redes, con franjas de color de cada departamento
        Pared(0, PasilloSur, 0, Sur, mat: "pared");
        Caja(this, new Vector3(0.02f, 0.6f, Sur - PasilloSur - 0.2f), new Vector3(-0.07f, 2.4f, (PasilloSur + Sur) / 2), Materiales.Get("pared_soporte"), 0, false);
        Caja(this, new Vector3(0.02f, ALTO, Sur - PasilloSur - 0.2f), new Vector3(0.07f, ALTO / 2, (PasilloSur + Sur) / 2), Materiales.Get("pared_redes"), 0, false);
        Caja(this, new Vector3(AN - 0.2f, 0.6f, 0.02f), new Vector3(-AN / 2, 2.4f, Sur - 0.07f), Materiales.Get("pared_soporte"), 0, false);
        // zócalos
        Caja(this, new Vector3(AN * 2, 0.1f, 0.02f), new Vector3(0, 0.05f, FO + 0.07f), Materiales.Get("plastico"), 0, false);
        Caja(this, new Vector3(AN * 2, 0.1f, 0.02f), new Vector3(0, 0.05f, Sur - 0.07f), Materiales.Get("plastico"), 0, false);
    }

    void LucesAnexo()
    {
        var panel = Materiales.Get("panel_luz");
        var puntos = new List<Vector2>();
        for (var x = -6f; x <= 6.01f; x += 4) puntos.Add(new Vector2(x, 8.5f));
        foreach (var x in new[] { -6.5f, -2.5f, 2.5f, 6.5f })
            foreach (var z in new[] { 12.0f, 15.3f }) puntos.Add(new Vector2(x, z));
        foreach (var p in puntos)
        {
            Caja(this, new Vector3(0.6f, 0.03f, 1.2f), new Vector3(p.X, ALTO - 0.015f, p.Y), panel, p.Y < PasilloSur ? Mathf.Pi / 2 : 0, false);
            var l = new SpotLight3D
            {
                Position = new Vector3(p.X, ALTO - 0.04f, p.Y), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0),
                LightEnergy = 1.45f, SpotRange = 5.2f, SpotAngle = 72, SpotAngleAttenuation = 0.6f, SpotAttenuation = 1.1f,
                LightColor = Materiales.Hex(p.X > 0 && p.Y > PasilloSur ? "#f2f6ff" : "#fff4e4"), ShadowEnabled = false, ShadowBlur = 2.0f, ShadowBias = 0.04f,
                LightSpecular = 0.35f, LightSize = 0.5f,
            };
            AddChild(l);
            LucesTecho.Add(l);
        }
        // rebote suave en cada ambiente (uno por zona, para no gastar)
        foreach (var p in new[] { new Vector3(0, 2.2f, 8.5f), new Vector3(-4.5f, 2.2f, 13.5f), new Vector3(4.5f, 2.2f, 13.5f) })
            AddChild(new OmniLight3D { Position = p, LightEnergy = 0.25f, OmniRange = 6.5f, OmniAttenuation = 1.5f, LightColor = Materiales.Hex("#fff6e8"), ShadowEnabled = false, LightSpecular = 0 });
        // sondas de reflejo por ambiente (vidrios, metal de los racks)
        foreach (var (c, t) in new[] { (new Vector3(0, ALTO / 2, (FO + PasilloSur) / 2), new Vector3(AN * 2, ALTO, PasilloSur - FO)), (new Vector3(-AN / 2, ALTO / 2, 13.5f), new Vector3(AN, ALTO, 7)), (new Vector3(AN / 2, ALTO / 2, 13.5f), new Vector3(AN, ALTO, 7)) })
            AddChild(new ReflectionProbe { Position = c, Size = t, BoxProjection = true, Interior = true, UpdateMode = ReflectionProbe.UpdateModeEnum.Once, AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled, Intensity = 0.3f });
        // luz de emergencia en el pasillo
        var g = new Node3D { Position = new Vector3(-AN + 0.08f, 2.55f, 8.5f), Rotation = new Vector3(0, Mathf.Pi / 2, 0) };
        AddChild(g);
        Caja(g, new Vector3(0.34f, 0.12f, 0.1f), Vector3.Zero, Materiales.Get("blanco"));
        LedsEmergencia.Add(Caja(g, new Vector3(0.02f, 0.01f, 0.01f), new Vector3(0.12f, 0.02f, 0.051f), Materiales.Get("led_verde"), 0, false));
        var s = new SpotLight3D { Position = new Vector3(0, -0.1f, 0.1f), LightEnergy = 0, SpotRange = 16, SpotAngle = 50, LightColor = Materiales.Hex("#fffbe6") };
        g.AddChild(s);
        s.LookAt(g.ToGlobal(new Vector3(0, -2.5f, 4)));
        LucesEmergencia.Add(s);
    }

    // ---------- pasillo ----------

    void Pasillo()
    {
        // letreros sobre cada puerta
        Cartel(new Vector3(-1, 2.42f, FO + 0.075f), 0, 0.95f, 0.2f, "#0f4a5e", "ANÁLISIS DE DATOS", 0.05f);
        Cartel(new Vector3(-4.5f, 2.42f, PasilloSur - 0.075f), Mathf.Pi, 0.95f, 0.2f, "#c4622d", "SOPORTE TÉCNICO", 0.05f);
        Cartel(new Vector3(4.5f, 2.42f, PasilloSur - 0.075f), Mathf.Pi, 1.25f, 0.2f, "#23406b", "SERVIDORES Y REDES", 0.05f);
        // directorio del piso
        Cartel(new Vector3(1.4f, 1.55f, FO + 0.075f), 0, 0.9f, 0.78f, "#1c1e20",
            "DIRECTORIO · PISO 3\n\nAnálisis de datos  ↑\nSoporte técnico  ↓ izquierda\nServidores y redes  ↓ derecha\nRecepción  ← · Almacén de equipos  →\n\nPiso 4 (ascensor →):\nDesarrollo · Ciberseguridad\nGerencia · Sala de reuniones", 0.034f, "#f2f1ec");
        // banca, planta y bebedero
        var banca = Grupo(-6.2f, FO + 0.35f);
        Caja(banca, new Vector3(1.6f, 0.05f, 0.4f), new Vector3(0, 0.45f, 0), Materiales.Get("madera"));
        foreach (var s in new[] { -0.7f, 0.7f }) Caja(banca, new Vector3(0.05f, 0.43f, 0.36f), new Vector3(s, 0.215f, 0), Materiales.Get("metal"));
        Solido(banca, new Vector3(1.6f, 0.5f, 0.42f), new Vector3(0, 0.25f, 0));
        Modelo("potted_plant_02", 7.9f, 0, FO + 0.45f, 1.3f, 1.15f);
        Solido(this, new Vector3(0.45f, 1.2f, 0.45f), new Vector3(7.9f, 0.6f, FO + 0.45f));
        // extintor del pasillo
        var ext = Grupo(-2.4f, PasilloSur - 0.18f);
        Cilindro(ext, 0.08f, 0.08f, 0.5f, new Vector3(0, 0.65f, 0), Materiales.Get("rojo"), 18);
        Cilindro(ext, 0.03f, 0.04f, 0.08f, new Vector3(0, 0.94f, 0), Materiales.Get("negro"), 10);
        Cartel(new Vector3(-2.4f, 1.35f, PasilloSur - 0.075f), Mathf.Pi, 0.22f, 0.3f, "#c8201d", "EXTINTOR", 0.032f);
        Cartel(new Vector3(-7.5f, 2.2f, PasilloSur - 0.075f), Mathf.Pi, 0.5f, 0.18f, "#0a8f3c", "RUTA DE EVACUACIÓN", 0.05f);
    }

    // ---------- soporte técnico ----------

    void Soporte()
    {
        // mesa de ayuda: dos puestos de técnicos y el de Patricia, jefa de soporte
        var (g1, _) = Escritorio(-3.0f, 13.2f, 0, "tabla");
        var (g2, _) = Escritorio(-1.55f, 13.2f, 0, "grafico");
        Cartel(new Vector3(-2.3f, 1.0f, 12.79f), Mathf.Pi, 0.9f, 0.15f, "#c4622d", "MESA DE AYUDA", 0.045f);
        _ = g1;
        // el puesto libre de la mesa de ayuda: desde aquí se atiende a las PC por asistencia remota (Fase 7)
        Usable(g2, "puesto_remoto", new Vector3(1.4f, 0.9f, 0.9f), new Vector3(0, 1.1f, 0));
        Texto(g2, "Asistencia remota", new Vector3(0, 0.8f, 0.42f), 0.04f, Materiales.Hex("#1c1e20"));

        // banco de trabajo (pared oeste): computadora abierta para el diagnóstico de hardware
        var banco = Grupo(-8.35f, 13.2f, Mathf.Pi / 2);
        Caja(banco, new Vector3(2.6f, 0.05f, 0.85f), new Vector3(0, 0.9f, 0), Materiales.Get("madera"));
        Caja(banco, new Vector3(2.0f, 0.004f, 0.6f), new Vector3(0, 0.927f, 0.05f), Materiales.Get("goma_esd"), 0, false);
        foreach (var s in new[] { -1.25f, 1.25f }) Caja(banco, new Vector3(0.05f, 0.88f, 0.78f), new Vector3(s, 0.44f, 0), Materiales.Get("metal"));
        Caja(banco, new Vector3(2.5f, 0.03f, 0.6f), new Vector3(0, 0.25f, 0), Materiales.Get("metal_oscuro"));
        Caja(banco, new Vector3(2.6f, 0.7f, 0.02f), new Vector3(0, 1.5f, -0.42f), Materiales.Get("tabique"));
        // herramientas colgadas en el panel
        for (var i = 0; i < 6; i++)
            Caja(banco, new Vector3(0.03f, 0.18f + (i % 3) * 0.04f, 0.02f), new Vector3(-0.9f + i * 0.12f, 1.5f, -0.4f), Materiales.Get(i % 2 == 0 ? "rojo" : "negro"), 0, false);
        var pc = new Equipo3D { Clave = "banco_pc", Nodo = new Node3D { Name = "PcBanco", Position = new Vector3(0.1f, 0.93f, 0.05f) } };
        banco.AddChild(pc.Nodo);
        // torre abierta: lateral retirado, placa base y componentes visibles
        Caja(pc.Nodo, new Vector3(0.2f, 0.45f, 0.42f), new Vector3(0, 0.225f, 0), Materiales.Get("negro"));
        Caja(pc.Nodo, new Vector3(0.01f, 0.36f, 0.32f), new Vector3(0.096f, 0.24f, 0), Materiales.Color3("#1f5a3a", 0.6f), 0, false);   // placa base
        Caja(pc.Nodo, new Vector3(0.012f, 0.03f, 0.13f), new Vector3(0.105f, 0.32f, -0.05f), Materiales.Get("metal_oscuro"), 0, false); // RAM
        Cilindro(pc.Nodo, 0.045f, 0.045f, 0.02f, new Vector3(0.11f, 0.28f, 0.07f), Materiales.Get("metal"), 16).Rotation = new Vector3(0, 0, Mathf.Pi / 2); // ventilador
        Caja(pc.Nodo, new Vector3(0.012f, 0.09f, 0.14f), new Vector3(0.105f, 0.08f, 0.08f), Materiales.Get("metal_oscuro"), 0, false); // fuente
        pc.Leds.Add(Caja(pc.Nodo, new Vector3(0.008f, 0.012f, 0.012f), new Vector3(-0.07f, 0.41f, 0.212f), Materiales.Get("led_azul"), 0, false));
        Caja(banco, new Vector3(0.22f, 0.002f, 0.42f), new Vector3(0.1f, 0.93f, 0.05f), Materiales.Get("plastico"), 0, false);
        // lateral apoyado al costado, monitor de pruebas, multímetro y caja de tornillos
        var lateral = Caja(banco, new Vector3(0.42f, 0.45f, 0.01f), new Vector3(0.55f, 1.15f, -0.25f), Materiales.Get("metal_oscuro"));
        lateral.Rotation = new Vector3(-0.25f, 0, 0);
        var mon = new Node3D { Position = new Vector3(-0.7f, 0.93f, -0.15f) };
        banco.AddChild(mon);
        Caja(mon, new Vector3(0.2f, 0.015f, 0.14f), new Vector3(0, 0.008f, 0), Materiales.Get("plastico"));
        Caja(mon, new Vector3(0.04f, 0.22f, 0.03f), new Vector3(0, 0.12f, -0.02f), Materiales.Get("plastico"));
        Caja(mon, new Vector3(0.5f, 0.3f, 0.03f), new Vector3(0, 0.36f, 0), Materiales.Get("negro"));
        pc.Pantalla = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.47f, 0.27f) }, Position = new Vector3(0, 0.36f, 0.016f), MaterialOverride = Materiales.Emisivo("#0b1a2b", 0.6f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        mon.AddChild(pc.Pantalla);
        pc.Texto = Texto(mon, "Sin señal", new Vector3(0, 0.36f, 0.018f), 0.025f, Materiales.Hex("#9fb3c8"));
        Caja(banco, new Vector3(0.1f, 0.04f, 0.17f), new Vector3(-0.25f, 0.95f, 0.2f), Materiales.Color3("#e8c21c", 0.6f));
        Caja(banco, new Vector3(0.18f, 0.05f, 0.12f), new Vector3(0.7f, 0.95f, 0.22f), Materiales.Get("rojo"));
        Usable(banco, "banco_pc", new Vector3(2.2f, 0.7f, 0.9f), new Vector3(0, 1.2f, 0));
        Solido(banco, new Vector3(2.6f, 0.95f, 0.85f), new Vector3(0, 0.475f, 0));
        Equipos[pc.Clave] = pc;
        Cartel(new Vector3(-AN + 0.075f, 2.1f, 11.6f), Mathf.Pi / 2, 0.9f, 0.18f, "#1c1e20", "BANCO DE PRUEBAS · usar pulsera antiestática", 0.035f, "#f2f1ec");

        // almacén de repuestos: estantes con cajas rotuladas
        foreach (var (x, etiqueta) in new[] { (-6.6f, "RAM · DISCOS · FUENTES"), (-4.4f, "TÓNER · CABLES · SWITCHES") })
        {
            Modelo("steel_frame_shelves_01", x, 0, Sur - 0.35f, Mathf.Pi, 1.9f, null, true);
            var rnd = new RandomNumberGenerator { Seed = (ulong)(x * -100) };
            for (var nivel = 0; nivel < 3; nivel++)
                for (var i = 0; i < 3; i++)
                {
                    var tam = new Vector3(rnd.RandfRange(0.25f, 0.38f), rnd.RandfRange(0.14f, 0.24f), 0.3f);
                    Caja(this, tam, new Vector3(x - 0.45f + i * 0.45f, 0.42f + nivel * 0.55f + tam.Y / 2, Sur - 0.35f), Materiales.Get("carton"));
                }
            Cartel(new Vector3(x, 2.05f, Sur - 0.11f), Mathf.Pi, 1.0f, 0.16f, "#1c1e20", etiqueta, 0.04f, "#f2f1ec");
        }
        Usable(this, "almacen", new Vector3(3.6f, 1.9f, 0.6f), new Vector3(-5.5f, 0.95f, Sur - 0.4f));

        // impresora multifunción de soporte
        var imp = Grupo(-1.0f, 16.45f, Mathf.Pi);
        Equipos["impresora_soporte"] = ArmarImpresora(imp, "impresora_soporte");

        // tablero de tickets (en el tabique, mirando al oeste)
        var t = new Node3D { Position = new Vector3(-0.08f, 1.6f, 15.2f), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) };
        AddChild(t);
        Caja(t, new Vector3(1.9f, 1.0f, 0.03f), new Vector3(0, 0, -0.015f), Materiales.Get("aluminio"));
        Caja(t, new Vector3(1.82f, 0.92f, 0.01f), new Vector3(0, 0, 0.005f), Materiales.Color3("#fbfbf9", 0.25f), 0, false);
        TableroTickets = Texto(t, "Tickets de hoy\n\nSin tickets por ahora.", new Vector3(-0.85f, 0.4f, 0.012f), 0.05f, Materiales.Hex("#1b2a3a"), 0, 1700);
        TableroTickets.HorizontalAlignment = HorizontalAlignment.Left;
        TableroTickets.VerticalAlignment = VerticalAlignment.Top;
        TableroTickets.Font = GD.Load<FontFile>("res://assets/fonts/Inter-SemiBold.ttf");
        Usable(t, "tablero", new Vector3(1.9f, 1.0f, 0.1f), Vector3.Zero);

        // afiche del proceso de soporte y planta
        Cartel(new Vector3(-6.0f, 1.6f, PasilloSur + 0.075f), 0, 1.4f, 0.5f, "#ffffff",
            "CÓMO ATENDEMOS UN TICKET\n1. Escuchar   2. Reproducir   3. Diagnosticar\n4. Reparar   5. Verificar   6. Documentar", 0.04f, "#c4622d");
        Modelo("potted_plant_02", -8.4f, 0, 16.4f, 0.7f, 1.2f);
        Solido(this, new Vector3(0.45f, 1.2f, 0.45f), new Vector3(-8.4f, 0.6f, 16.4f));
    }

    /// <summary>Impresora láser multifunción con bandeja, panel con pantalla y tres luces (lista, papel, tóner).</summary>
    Equipo3D ArmarImpresora(Node3D g, string clave)
    {
        var e = new Equipo3D { Clave = clave, Nodo = g };
        // mueble
        Caja(g, new Vector3(0.7f, 0.6f, 0.6f), new Vector3(0, 0.3f, 0), Materiales.Get("plastico"));
        // cuerpo, escáner y bandejas
        Caja(g, new Vector3(0.6f, 0.38f, 0.55f), new Vector3(0, 0.79f, 0), Materiales.Get("plastico_claro"));
        Caja(g, new Vector3(0.6f, 0.1f, 0.5f), new Vector3(0, 1.03f, -0.02f), Materiales.Color3("#3a3d42", 0.4f));
        Caja(g, new Vector3(0.5f, 0.02f, 0.3f), new Vector3(0, 0.97f, 0.05f), Materiales.Get("blanco"), 0, false);   // salida de hojas
        Caja(g, new Vector3(0.5f, 0.08f, 0.02f), new Vector3(0, 0.66f, 0.28f), Materiales.Color3("#bdbdb8", 0.5f), 0, false); // bandeja
        Caja(g, new Vector3(0.2f, 0.07f, 0.1f), new Vector3(0.17f, 1.06f, 0.24f), Materiales.Get("negro")).Rotation = new Vector3(-0.5f, 0, 0);
        e.Pantalla = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.11f, 0.045f) }, Position = new Vector3(0.15f, 1.08f, 0.281f), Rotation = new Vector3(-0.5f, 0, 0), MaterialOverride = Materiales.Emisivo("#2b6a8f", 0.9f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        g.AddChild(e.Pantalla);
        foreach (var (i, mat) in new[] { (0, "led_verde"), (1, "led_ambar"), (2, "led_ambar") })
            e.Leds.Add(Caja(g, new Vector3(0.012f, 0.012f, 0.01f), new Vector3(0.24f + i * 0.02f, 1.06f, 0.285f), Materiales.Get(mat), 0, false));
        Usable(g, clave, new Vector3(0.7f, 0.6f, 0.7f), new Vector3(0, 0.9f, 0));
        Solido(g, new Vector3(0.7f, 1.1f, 0.62f), new Vector3(0, 0.55f, 0));
        return e;
    }

    // ---------- centro de servidores y redes ----------

    void Redes()
    {
        const float zr = Sur - 0.6f;
        // fila de racks contra la pared sur, de frente al norte
        for (var i = 0; i < 4; i++)
        {
            var x = 3.2f + i * 0.85f;
            var rack = Grupo(x, zr, Mathf.Pi);
            Caja(rack, new Vector3(0.62f, 2.1f, 0.95f), new Vector3(0, 1.05f, 0), Materiales.Get("rack"));
            Solido(rack, new Vector3(0.62f, 2.1f, 0.95f), new Vector3(0, 1.05f, 0));
            if (i == 0)
            {
                // rack de red: patch panel, switch central y router de borde
                var eq = new Equipo3D { Clave = "rack_red", Nodo = rack };
                Caja(rack, new Vector3(0.56f, 0.05f, 0.02f), new Vector3(0, 1.75f, 0.48f), Materiales.Get("metal_oscuro"));
                for (var p = 0; p < 12; p++) Caja(rack, new Vector3(0.025f, 0.018f, 0.01f), new Vector3(-0.24f + p * 0.043f, 1.75f, 0.492f), Materiales.Get("negro"), 0, false);
                Caja(rack, new Vector3(0.56f, 0.05f, 0.02f), new Vector3(0, 1.6f, 0.48f), Materiales.Color3("#2b3036", 0.5f, 0.3f));
                for (var p = 0; p < 8; p++)
                    eq.Leds.Add(Caja(rack, new Vector3(0.014f, 0.01f, 0.01f), new Vector3(-0.2f + p * 0.05f, 1.615f, 0.492f), Materiales.Get("led_verde"), 0, false));
                // cables de colores del patch panel al switch
                for (var p = 0; p < 8; p++)
                    Caja(rack, new Vector3(0.008f, 0.16f, 0.008f), new Vector3(-0.2f + p * 0.05f, 1.68f, 0.5f), Materiales.Get(p % 3 == 0 ? "cable_amarillo" : "cable_azul"), 0, false);
                Caja(rack, new Vector3(0.5f, 0.06f, 0.3f), new Vector3(0, 1.38f, 0.33f), Materiales.Get("blanco"));   // router de borde
                for (var p = 0; p < 4; p++)
                    eq.Leds.Add(Caja(rack, new Vector3(0.014f, 0.014f, 0.01f), new Vector3(-0.09f + p * 0.06f, 1.39f, 0.485f), Materiales.Get("led_verde"), 0, false));
                Usable(rack, "rack_red", new Vector3(0.7f, 1.0f, 1.1f), new Vector3(0, 1.5f, 0.1f));
                Equipos[eq.Clave] = eq;
            }
            else if (i == 3)
            {
                // rack A4: el servidor Linux srv-archivos01 (2U) más discos; se atiende por SSH (Fase 7)
                Caja(rack, new Vector3(0.56f, 0.18f, 0.02f), new Vector3(0, 1.3f, 0.48f), Materiales.Get("metal_oscuro"));
                for (var b = 0; b < 8; b++) Caja(rack, new Vector3(0.05f, 0.14f, 0.01f), new Vector3(-0.24f + b * 0.06f, 1.3f, 0.492f), Materiales.Get("negro"), 0, false);
                for (var l = 0; l < 3; l++) LedsRack.Add(Caja(rack, new Vector3(0.016f, 0.012f, 0.01f), new Vector3(0.18f + l * 0.025f, 1.36f, 0.492f), Materiales.Get(l == 2 ? "led_azul" : "led_verde"), 0, false));
                for (var k = 0; k < 4; k++) Caja(rack, new Vector3(0.56f, 0.17f, 0.02f), new Vector3(0, 0.3f + k * 0.21f, 0.48f), Materiales.Get("metal_oscuro"));
                Texto(rack, "SRV-ARCHIVOS01", new Vector3(0, 1.48f, 0.495f), 0.035f, Materiales.Hex("#e0f7ff"));
                Usable(rack, "servidor_linux", new Vector3(0.7f, 1.0f, 1.1f), new Vector3(0, 1.3f, 0.1f));
            }
            else
            {
                for (var k = 0; k < 8; k++)
                {
                    var y = 0.3f + k * 0.21f;
                    Caja(rack, new Vector3(0.56f, 0.17f, 0.02f), new Vector3(0, y, 0.48f), Materiales.Get("metal_oscuro"));
                    for (var l = 0; l < 3; l++)
                        LedsRack.Add(Caja(rack, new Vector3(0.018f, 0.012f, 0.01f), new Vector3(-0.22f + l * 0.03f, y + 0.04f, 0.491f), Materiales.Get(l == 2 ? "led_azul" : "led_verde"), 0, false));
                }
            }
        }
        Cartel(new Vector3(4.5f, 2.45f, Sur - 0.075f), Mathf.Pi, 1.4f, 0.2f, "#23406b", "RACKS A1 · A2 · A3 · A4", 0.05f);
        // bandeja portacables sobre los racks
        Caja(this, new Vector3(3.6f, 0.06f, 0.3f), new Vector3(4.5f, 2.5f, zr), Materiales.Get("metal"));
        Caja(this, new Vector3(0.3f, 0.06f, 3.0f), new Vector3(2.65f, 2.5f, zr - 1.65f), Materiales.Get("metal"));

        // gabinete del proveedor de internet (pared este)
        var gab = Grupo(AN - 0.25f, 12.2f, -Mathf.Pi / 2);
        Caja(gab, new Vector3(0.6f, 0.7f, 0.35f), new Vector3(0, 1.4f, 0), Materiales.Color3("#d2d4d6", 0.5f, 0.2f));
        Caja(gab, new Vector3(0.3f, 0.05f, 0.18f), new Vector3(0, 1.35f, 0.12f), Materiales.Get("negro"));
        var modem = new Equipo3D { Clave = "modem_isp", Nodo = gab };
        for (var p = 0; p < 3; p++) modem.Leds.Add(Caja(gab, new Vector3(0.012f, 0.012f, 0.01f), new Vector3(-0.06f + p * 0.04f, 1.36f, 0.215f), Materiales.Get("led_verde"), 0, false));
        Cartel(new Vector3(0, 1.85f, 0.18f), 0, 0.55f, 0.12f, "#1c1e20", "PROVEEDOR DE INTERNET (fibra)", 0.028f, "#f2f1ec").Reparent(gab, false);
        Equipos[modem.Clave] = modem;

        // consola de monitoreo de Julio y UPS grande
        Escritorio(1.6f, 12.8f, 0, "grafico", false);
        var ups = Grupo(AN - 0.45f, 15.8f, -Mathf.Pi / 2);
        Caja(ups, new Vector3(0.6f, 1.2f, 0.7f), new Vector3(0, 0.6f, 0), Materiales.Get("negro"));
        Caja(ups, new Vector3(0.16f, 0.08f, 0.01f), new Vector3(0, 1.0f, 0.351f), Materiales.Emisivo("#2b6a8f", 0.8f), 0, false);
        Solido(ups, new Vector3(0.62f, 1.2f, 0.72f), new Vector3(0, 0.6f, 0));
        // aire acondicionado de precisión y aviso del sistema de extinción
        Caja(this, new Vector3(0.25f, 1.9f, 0.9f), new Vector3(AN - 0.2f, 0.95f, 14.2f), Materiales.Get("blanco"));
        for (var k = 0; k < 8; k++) Caja(this, new Vector3(0.01f, 0.02f, 0.8f), new Vector3(AN - 0.33f, 1.2f + k * 0.07f, 14.2f), Materiales.Get("metal_oscuro"), 0, false);
        Solido(this, new Vector3(0.3f, 1.9f, 0.92f), new Vector3(AN - 0.2f, 0.95f, 14.2f));
        Cartel(new Vector3(0.075f, 1.75f, 11.2f), Mathf.Pi / 2, 0.55f, 0.32f, "#c8201d", "SISTEMA DE\nEXTINCIÓN FM-200\nno obstruir", 0.035f);
        Cartel(new Vector3(0.075f, 1.75f, 15.0f), Mathf.Pi / 2, 0.7f, 0.42f, "#ffffff", "ANTES DE TOCAR UN RACK\n• Avisar a redes\n• Revisar el monitoreo\n• Etiquetar cada cable", 0.032f, "#23406b");
    }

    // ---------- navegación ----------

    void Navegacion()
    {
        // celdas más finas que las de fábrica (0,25 m): las puertas miden 1,2 m
        var mapa = GetWorld3D().NavigationMap;
        NavigationServer3D.MapSetCellSize(mapa, 0.1f);
        NavigationServer3D.MapSetCellHeight(mapa, 0.05f);
        var malla = new NavigationMesh
        {
            CellSize = 0.1f, CellHeight = 0.05f, AgentRadius = 0.3f, AgentHeight = 1.75f, AgentMaxClimb = 0.1f, AgentMaxSlope = 20,
            GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders, GeometryCollisionMask = CapaMundo,
            FilterBakingAabb = new Aabb(new Vector3(-AN - AlaAncho, -0.5f, -FO), new Vector3((AN + AlaAncho) * 2, AlturaPiso4 + ALTO, Sur + FO)),   // los dos pisos y las alas
        };
        var fuente = new NavigationMeshSourceGeometryData3D();
        NavigationServer3D.ParseSourceGeometryData(malla, fuente, this);
        NavigationServer3D.BakeFromSourceGeometryData(malla, fuente);
        Navegable = new NavigationRegion3D { Name = "Navegable", NavigationMesh = malla };
        AddChild(Navegable);
    }

    void Puertas()
    {
        // la puerta sur de Análisis de datos se abre sola cuando alguien se acerca (va después de hornear la navegación)
        var p = new PuertaAutomatica { Name = "PuertaDatos", Position = new Vector3(-1, 0, FO + 0.09f) };
        AddChild(p);
        PuertasAuto.Add(p);
    }
}

/// <summary>
/// Puerta corrediza de vidrio esmerilado: se abre cuando el jugador o una persona está a menos de 1,6 m
/// y se cierra sola. La hoja es un AnimatableBody3D, así la colisión se mueve con ella.
/// </summary>
public partial class PuertaAutomatica : Node3D
{
    public const float Ancho = 1.2f;
    AnimatableBody3D _hoja = null!;
    float _abierta;   // 0 = cerrada, 1 = abierta
    public bool Abierta => _abierta > 0.95f;
    public bool ForzarAbierta;

    public override void _Ready()
    {
        _hoja = new AnimatableBody3D { CollisionLayer = Oficina.CapaMundo, CollisionMask = 0, SyncToPhysics = true };
        _hoja.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Ancho, 2.18f, 0.05f) }, Position = new Vector3(0, 1.09f, 0) });
        AddChild(_hoja);
        var vidrio = new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.9f, 0.92f, 0.55f), Roughness = 0.35f, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        Oficina.Caja(_hoja, new Vector3(Ancho - 0.06f, 2.12f, 0.02f), new Vector3(0, 1.09f, 0), vidrio, 0, false);
        foreach (var x in new[] { -Ancho / 2 + 0.02f, Ancho / 2 - 0.02f }) Oficina.Caja(_hoja, new Vector3(0.04f, 2.18f, 0.05f), new Vector3(x, 1.09f, 0), Materiales.Get("aluminio"));
        Oficina.Caja(_hoja, new Vector3(Ancho, 0.04f, 0.05f), new Vector3(0, 2.16f, 0), Materiales.Get("aluminio"));
        Oficina.Caja(_hoja, new Vector3(Ancho - 0.1f, 0.12f, 0.022f), new Vector3(0, 1.1f, 0), Materiales.Get("aluminio"), 0, false);
        // riel y sensor
        Oficina.Caja(this, new Vector3(Ancho * 2.1f, 0.1f, 0.1f), new Vector3(Ancho / 2, 2.27f, 0.02f), Materiales.Get("aluminio"));
        Oficina.Caja(this, new Vector3(0.1f, 0.03f, 0.03f), new Vector3(0, 2.21f, 0.06f), Materiales.Get("negro"), 0, false);
    }

    public override void _PhysicsProcess(double delta)
    {
        var cerca = ForzarAbierta;
        var centro = GlobalPosition;
        if (!cerca)
            foreach (var n in GetTree().GetNodesInGroup("caminantes"))
                if (n is Node3D q && new Vector2(q.GlobalPosition.X - centro.X, q.GlobalPosition.Z - centro.Z).Length() < 1.7f) { cerca = true; break; }
        _abierta = Mathf.MoveToward(_abierta, cerca ? 1 : 0, (float)delta * (cerca ? 1.8f : 0.9f));
        var t = _abierta * _abierta * (3 - 2 * _abierta);   // suave al empezar y al terminar
        _hoja.Position = new Vector3(t * (Ancho - 0.05f), 0, 0);
    }
}
