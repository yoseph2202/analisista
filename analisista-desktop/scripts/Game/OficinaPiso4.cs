using System.Collections.Generic;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Fase 7 · otros departamentos: el piso 4 (el directorio del pasillo ya lo anunciaba "en obras"). Está encima
/// del piso 3, con el mismo contorno, y se llega por el ascensor del pasillo. Tiene Desarrollo de software y el
/// centro de operaciones de Ciberseguridad (al norte), Gerencia y la Sala de reuniones (al sur). Se arma con los
/// mismos ayudantes que el resto de la oficina, dentro de un nodo propio que se oculta cuando el jugador está en
/// el piso 3 (así no se gasta en dibujarlo).
/// </summary>
public partial class Oficina
{
    /// <summary>Altura del piso 4 respecto del piso 3.</summary>
    public const float AlturaPiso4 = 3.6f;
    public Node3D Piso4 { get; private set; } = null!;
    public readonly List<Light3D> LucesPiso4 = new();

    static Vector3 P4(float x, float z) => new(x, AlturaPiso4, z);

    static readonly Dictionary<string, Lugar> LugaresPiso4 = new()
    {
        ["ascensor"] = new(new(6.5f, 0, 7.9f), new(6.5f, 7.0f)),
        ["ascensor4"] = new(P4(6.5f, 7.9f), new(6.5f, 7.0f)),
        ["pasillo4"] = new(P4(-1f, 8.5f), new(-1f, 9.5f)),
        ["desarrollo"] = new(P4(-4.5f, 5.4f), new(-4.5f, 2f)),
        ["ciberseguridad"] = new(P4(4.5f, 5.4f), new(4.5f, 2f)),
        ["gerencia"] = new(P4(-4.5f, 11.2f), new(-4.5f, 14f)),
        ["reuniones"] = new(P4(4.5f, 11.2f), new(4.5f, 14f)),
        ["valeria"] = new(P4(-2.9f, 2.7f), new(-4.0f, 2.2f)),
        ["andres"] = new(P4(3.0f, -0.6f), new(3.0f, -1.7f)),
        ["elena"] = new(P4(-4.5f, 12.5f), new(-4.5f, 15.0f)),
        ["reunion"] = new(P4(4.5f, Sur - 2.6f), new(4.5f, Sur - 0.1f)),
        ["indicadores"] = new(P4(-1.6f, 13.6f), new(-0.12f, 13.6f)),
        ["dev_puesto"] = new(P4(-5.6f, 2.75f), new(-5.6f, 1.6f)),
        ["soc_consola"] = new(P4(4.4f, -1.15f), new(4.4f, -2.3f)),
    };

    static void SumarLugaresPiso4()
    {
        foreach (var (k, v) in LugaresPiso4) Lugares[k] = v;
    }

    /// <summary>¿Este punto está en el piso 4?</summary>
    public static bool EnPiso4(Vector3 p) => p.Y > AlturaPiso4 - 1.2f;

    void ArmarPiso4()
    {
        SumarLugaresPiso4();
        Piso4 = new Node3D { Name = "Piso4", Position = new Vector3(0, AlturaPiso4, 0), Visible = false };
        AddChild(Piso4);
        _raiz = Piso4;
        try
        {
            EstructuraPiso4();
            LucesDePiso4();
            PasilloPiso4();
            Desarrollo();
            Ciberseguridad();
            Gerencia();
            SalaReuniones();
        }
        finally { _raiz = null; }
        // ascensor del piso 3: en la pared norte del pasillo (frente a Servidores y redes)
        Ascensor(this, "ascensor", "PISO 4 · Desarrollo, Ciberseguridad, Gerencia y Reuniones");
    }

    void Ascensor(Node3D padre, string clave, string destino)
    {
        var g = new Node3D { Position = new Vector3(6.5f, 0, FO + 0.075f) };
        padre.AddChild(g);
        Caja(g, new Vector3(1.5f, 2.4f, 0.03f), new Vector3(0, 1.2f, 0), Materiales.Get("aluminio"));
        foreach (var s in new[] { -0.3f, 0.3f }) Caja(g, new Vector3(0.58f, 2.1f, 0.02f), new Vector3(s, 1.05f, 0.02f), Materiales.Color3("#b9c2c7", 0.25f, 0.9f));
        Caja(g, new Vector3(0.012f, 2.1f, 0.025f), new Vector3(0, 1.05f, 0.025f), Materiales.Get("negro"));
        // botonera e indicador
        var bot = new Node3D { Position = new Vector3(0.95f, 1.15f, 0.02f) };
        g.AddChild(bot);
        Caja(bot, new Vector3(0.12f, 0.24f, 0.015f), Vector3.Zero, Materiales.Get("metal"));
        Cilindro(bot, 0.025f, 0.025f, 0.01f, new Vector3(0, 0.05f, 0.01f), Materiales.Get("led_ambar"), 16).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        Cilindro(bot, 0.025f, 0.025f, 0.01f, new Vector3(0, -0.05f, 0.01f), Materiales.Get("led_ambar"), 16).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        Texto(g, clave == "ascensor" ? "3" : "4", new Vector3(0, 2.25f, 0.03f), 0.12f, Materiales.Hex("#ff6a3d"));
        var cartel = Texto(g, destino, new Vector3(0, 2.52f, 0.03f), 0.05f, Materiales.Hex("#f2f1ec"));
        cartel.HorizontalAlignment = HorizontalAlignment.Center;
        Usable(g, clave, new Vector3(1.6f, 2.3f, 0.4f), new Vector3(0, 1.15f, 0.15f));
    }

    // ---------- estructura ----------

    void EstructuraPiso4()
    {
        const float z0 = -FO, z1 = Sur;
        var largo = z1 - z0;
        var p = Piso4;
        // losa entre pisos (también tapa el techo del piso 3 desde arriba)
        Caja(p, new Vector3(AN * 2, 0.5f, largo), new Vector3(0, -0.25f, (z0 + z1) / 2), Materiales.Get("concreto"));
        Solido(p, new Vector3(AN * 2 + 2, 0.2f, largo + 2), new Vector3(0, -0.1f, (z0 + z1) / 2));
        // pisos: alfombra en desarrollo y gerencia, vinílico en pasillo, piso técnico en el SOC
        Caja(p, new Vector3(AN, 0.02f, FO * 2), new Vector3(-AN / 2, 0.01f, 0), Materiales.Get("alfombra"), 0, false);
        Caja(p, new Vector3(AN, 0.02f, FO * 2), new Vector3(AN / 2, 0.01f, 0), Materiales.Get("piso_tecnico"), 0, false);
        Caja(p, new Vector3(AN * 2, 0.02f, PasilloSur - FO), new Vector3(0, 0.01f, (FO + PasilloSur) / 2), Materiales.Get("vinilo"), 0, false);
        Caja(p, new Vector3(AN, 0.02f, Sur - PasilloSur), new Vector3(-AN / 2, 0.01f, (PasilloSur + Sur) / 2), Materiales.Get("madera"), 0, false);
        Caja(p, new Vector3(AN, 0.02f, Sur - PasilloSur), new Vector3(AN / 2, 0.01f, (PasilloSur + Sur) / 2), Materiales.Get("alfombra"), 0, false);
        var techo = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(AN * 2, largo), FlipFaces = true }, MaterialOverride = Materiales.Get("techo"), Position = new Vector3(0, ALTO, (z0 + z1) / 2) };
        p.AddChild(techo);
        Caja(p, new Vector3(AN * 2 + 0.4f, 0.1f, largo + 0.4f), new Vector3(0, ALTO + 0.06f, (z0 + z1) / 2), Materiales.Get("concreto"));

        // contorno: ventanal al norte (como el piso 3), paredes al resto
        Solido(p, new Vector3(AN * 2, ALTO, 0.12f), new Vector3(0, ALTO / 2, -FO));
        Pared(-AN, -FO, AN, -FO, 0, 0.88f);
        Pared(-AN, -FO, AN, -FO, 2.52f, ALTO);
        for (var x = -AN; x <= AN + 0.01f; x += 1.8f) Caja(p, new Vector3(0.08f, 1.7f, 0.14f), new Vector3(x, 1.7f, -FO), Materiales.Get("aluminio"));
        Caja(p, new Vector3(AN * 2, 1.64f, 0.02f), new Vector3(0, 1.7f, -FO), Materiales.Get("vidrio"), 0, false);
        Pared(-AN, -FO, -AN, Sur);
        Pared(AN, -FO, AN, Sur);
        Pared(-AN, Sur, AN, Sur);
        // pasillo: pared norte (puertas a desarrollo x=-4.5 y ciberseguridad x=4.5; el ascensor en x=6.5)
        Pared(-AN, FO, -5.1f, FO);
        Pared(-3.9f, FO, 3.9f, FO);
        Pared(5.1f, FO, AN, FO, mat: "pared_redes");
        Pared(-5.1f, FO, -3.9f, FO, 2.2f, ALTO, colision: false);
        Pared(3.9f, FO, 5.1f, FO, 2.2f, ALTO, colision: false);
        // pared sur del pasillo (gerencia x=-4.5, sala de reuniones x=4.5 con vidrio)
        Pared(-AN, PasilloSur, -5.1f, PasilloSur);
        Pared(-3.9f, PasilloSur, 1.0f, PasilloSur);
        Pared(5.1f, PasilloSur, AN, PasilloSur);
        Pared(-5.1f, PasilloSur, -3.9f, PasilloSur, 2.2f, ALTO, colision: false);
        Pared(1.0f, PasilloSur, 3.9f, PasilloSur, 0, 0.9f, colision: false);
        Pared(1.0f, PasilloSur, 3.9f, PasilloSur, 2.3f, ALTO, colision: false);
        Pared(3.9f, PasilloSur, 5.1f, PasilloSur, 2.2f, ALTO, colision: false);
        Solido(p, new Vector3(2.9f, ALTO, 0.12f), new Vector3(2.45f, ALTO / 2, PasilloSur));
        Caja(p, new Vector3(2.9f, 1.4f, 0.02f), new Vector3(2.45f, 1.6f, PasilloSur), Materiales.Get("vidrio"), 0, false);
        // tabiques entre departamentos
        Pared(0, -FO, 0, FO);
        Pared(0, PasilloSur, 0, Sur);
        // zócalos del pasillo
        Caja(p, new Vector3(AN * 2, 0.1f, 0.02f), new Vector3(0, 0.05f, FO + 0.07f), Materiales.Get("plastico"), 0, false);
        Caja(p, new Vector3(AN * 2, 0.1f, 0.02f), new Vector3(0, 0.05f, PasilloSur - 0.07f), Materiales.Get("plastico"), 0, false);
    }

    void LucesDePiso4()
    {
        var panel = Materiales.Get("panel_luz");
        var puntos = new List<(Vector2 p, string color)>();
        for (var x = -6f; x <= 6.01f; x += 4) puntos.Add((new Vector2(x, 8.5f), "#fff4e4"));
        foreach (var x in new[] { -6.5f, -2.5f }) foreach (var z in new[] { -4.5f, 0f, 4.5f }) puntos.Add((new Vector2(x, z), "#fff4e4"));
        foreach (var x in new[] { 2.5f, 6.5f }) foreach (var z in new[] { -4.5f, 0f, 4.5f }) puntos.Add((new Vector2(x, z), "#dfe8ff"));
        foreach (var x in new[] { -6.5f, -2.5f, 2.5f, 6.5f }) foreach (var z in new[] { 12.2f, 15.2f }) puntos.Add((new Vector2(x, z), "#fff1dc"));
        foreach (var (q, color) in puntos)
        {
            Caja(Piso4, new Vector3(0.6f, 0.03f, 1.2f), new Vector3(q.X, ALTO - 0.015f, q.Y), panel, q.Y > FO && q.Y < PasilloSur ? Mathf.Pi / 2 : 0, false);
            var l = new SpotLight3D
            {
                Position = new Vector3(q.X, ALTO - 0.04f, q.Y), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0),
                LightEnergy = color == "#dfe8ff" ? 1.05f : 1.4f, SpotRange = 5.2f, SpotAngle = 72, SpotAngleAttenuation = 0.6f, SpotAttenuation = 1.1f,
                LightColor = Materiales.Hex(color), ShadowEnabled = false, LightSpecular = 0.35f,
            };
            Piso4.AddChild(l);
            LucesPiso4.Add(l);
        }
        foreach (var c in new[] { new Vector3(-4.5f, 2.2f, 0), new Vector3(4.5f, 2.2f, 0), new Vector3(0, 2.2f, 8.5f), new Vector3(-4.5f, 2.2f, 13.5f), new Vector3(4.5f, 2.2f, 13.5f) })
            Piso4.AddChild(new OmniLight3D { Position = c, LightEnergy = 0.25f, OmniRange = 7f, OmniAttenuation = 1.5f, LightColor = Materiales.Hex("#fff6e8"), ShadowEnabled = false, LightSpecular = 0 });
    }

    void PasilloPiso4()
    {
        Ascensor(Piso4, "ascensor4", "PISO 3 · Análisis de datos, Soporte técnico, Servidores y redes");
        Cartel(new Vector3(-4.5f, 2.42f, FO + 0.075f), 0, 1.1f, 0.2f, "#2d6a4f", "DESARROLLO DE SOFTWARE", 0.05f);
        Cartel(new Vector3(4.5f, 2.42f, FO + 0.075f), 0, 1.1f, 0.2f, "#5a189a", "CIBERSEGURIDAD · SOC", 0.05f);
        Cartel(new Vector3(-4.5f, 2.42f, PasilloSur - 0.075f), Mathf.Pi, 0.95f, 0.2f, "#1c1e20", "GERENCIA", 0.05f);
        Cartel(new Vector3(4.5f, 2.42f, PasilloSur - 0.075f), Mathf.Pi, 1.1f, 0.2f, "#8a5a00", "SALA DE REUNIONES", 0.05f);
        Cartel(new Vector3(-1.4f, 1.55f, FO + 0.075f), 0, 0.9f, 0.6f, "#1c1e20",
            "PISO 4\n\nDesarrollo de software  ↑ izquierda\nCiberseguridad (SOC)  ↑ derecha\nGerencia  ↓ izquierda\nSala de reuniones  ↓ derecha", 0.034f, "#f2f1ec");
        Modelo("potted_plant_02", -7.9f, 0, FO + 0.45f, 0.4f, 1.15f);
        Solido(Piso4, new Vector3(0.45f, 1.2f, 0.45f), new Vector3(-7.9f, 0.6f, FO + 0.45f));
        var banca = Grupo(-1.2f, PasilloSur - 0.35f);
        Caja(banca, new Vector3(1.6f, 0.05f, 0.4f), new Vector3(0, 0.45f, 0), Materiales.Get("madera"));
        foreach (var s in new[] { -0.7f, 0.7f }) Caja(banca, new Vector3(0.05f, 0.43f, 0.36f), new Vector3(s, 0.215f, 0), Materiales.Get("metal"));
        Solido(banca, new Vector3(1.6f, 0.5f, 0.42f), new Vector3(0, 0.25f, 0));
    }

    // ---------- departamentos ----------

    void Desarrollo()
    {
        // dos islas de tres puestos con doble monitor de código
        foreach (var z in new[] { -2.8f, 1.6f })
            foreach (var x in new[] { -7.2f, -5.6f, -4.0f })
            {
                var (g, _) = Escritorio(x, z, 0, "codigo");
                // el puesto libre donde se atienden los casos de código (Fase 7: departamentos)
                if (x == -5.6f && z == 1.6f)
                {
                    Usable(g, "dev_puesto", new Vector3(1.4f, 0.9f, 0.9f), new Vector3(0, 1.1f, 0));
                    Texto(g, "Puesto libre · casos de código", new Vector3(0, 0.8f, 0.42f), 0.04f, Materiales.Hex("#1c1e20"));
                }
            }
        // pizarra del sprint
        var piz = Grupo(-1.6f, -FO + 0.1f);
        Caja(piz, new Vector3(2.4f, 1.2f, 0.03f), new Vector3(0, 1.55f, 0), Materiales.Get("blanco"));
        Texto(piz, "SPRINT 14 · Portal de clientes\n\nPOR HACER   ·   EN CURSO   ·   EN REVISIÓN   ·   HECHO", new Vector3(0, 1.98f, 0.02f), 0.06f, Materiales.Hex("#1c1e20"));
        var colores = new[] { "#ffd166", "#06d6a0", "#ef476f", "#118ab2" };
        for (var i = 0; i < 14; i++)
            Caja(piz, new Vector3(0.18f, 0.14f, 0.01f), new Vector3(-1.0f + (i % 4) * 0.62f + (i / 4) * 0.04f, 1.65f - (i / 4) * 0.2f, 0.02f), Materiales.Color3(colores[(i * 3) % 4], 0.8f), 0, false);
        Usable(piz, "sprint", new Vector3(2.4f, 1.3f, 0.3f), new Vector3(0, 1.55f, 0.15f));
        // sillones de descanso y estante de libros técnicos
        Modelo("sofa_02", -1.6f, 0, 4.6f, Mathf.Pi, 0.8f, colision: true);
        var libros = Grupo(-8.7f, -5.2f, Mathf.Pi / 2);
        Caja(libros, new Vector3(1.6f, 1.8f, 0.35f), new Vector3(0, 0.9f, 0), Materiales.Get("madera"));
        for (var i = 0; i < 4; i++) Caja(libros, new Vector3(1.4f, 0.24f, 0.25f), new Vector3(0, 0.35f + i * 0.42f, 0.02f), Materiales.Color3(i % 2 == 0 ? "#2d6a4f" : "#7f5539", 0.8f), 0, false);
        Solido(libros, new Vector3(1.6f, 1.8f, 0.35f), new Vector3(0, 0.9f, 0));
    }

    void Ciberseguridad()
    {
        // muro de video del SOC: mapa de amenazas, alertas y tráfico (pantallas emisivas)
        var muro = Grupo(4.5f, -FO + 0.12f);
        Caja(muro, new Vector3(5.6f, 1.7f, 0.06f), new Vector3(0, 1.65f, 0), Materiales.Get("negro"));
        var pantallas = new[] { ("mapa", "#0b2545"), ("alertas", "#3c096c"), ("trafico", "#03312e") };
        for (var i = 0; i < 3; i++)
        {
            var (tipo, fondo) = pantallas[i];
            var mi = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.75f, 1.5f) }, Position = new Vector3(-1.82f + i * 1.82f, 1.65f, 0.035f), MaterialOverride = Materiales.Emisivo(fondo, 1.2f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            muro.AddChild(mi);
            var txt = tipo switch
            {
                "mapa" => "MAPA DE AMENAZAS\n\n● Lima  ● São Paulo\n● Fráncfort  ● Virginia\nIntentos bloqueados hoy: 1 284",
                "alertas" => "ALERTAS ABIERTAS\n\nALTA  · Correo sospechoso (3)\nMEDIA · Inicio de sesión raro\nBAJA  · Escaneo de puertos",
                _ => "TRÁFICO DE RED\n\nEntrante 184 Mbps\nSaliente  62 Mbps\nFirewall: 12 reglas activas",
            };
            var t = Texto(muro, txt, new Vector3(-1.82f + i * 1.82f, 1.7f, 0.04f), 0.075f, Materiales.Hex("#e0f7ff"));
            t.HorizontalAlignment = HorizontalAlignment.Center;
        }
        Usable(muro, "soc_muro", new Vector3(5.6f, 1.8f, 0.3f), new Vector3(0, 1.65f, 0.2f));
        // puestos de analistas frente al muro (en gradas suaves no: misma altura) y un puesto de jefe
        foreach (var x in new[] { 1.6f, 3.0f, 4.4f, 5.8f })
        {
            var (g, _) = Escritorio(x, -2.3f, 0, "alertas");
            if (x == 4.4f)
            {
                Usable(g, "soc_consola", new Vector3(1.4f, 0.9f, 0.9f), new Vector3(0, 1.1f, 0));
                Texto(g, "Consola de turno", new Vector3(0, 0.8f, 0.42f), 0.04f, Materiales.Hex("#1c1e20"));
            }
        }
        foreach (var x in new[] { 2.3f, 5.1f })
        {
            var (g, _) = Escritorio(x, 1.2f, 0, "grafico");
            _ = g;
        }
        // rack de seguridad (firewall) con luces y un cartel de política de contraseñas
        var rack = Grupo(8.4f, 4.8f, -Mathf.Pi / 2);
        Caja(rack, new Vector3(0.6f, 1.9f, 0.9f), new Vector3(0, 0.95f, 0), Materiales.Get("metal_oscuro"));
        for (var i = 0; i < 6; i++) Caja(rack, new Vector3(0.012f, 0.012f, 0.01f), new Vector3(-0.2f + i * 0.08f, 1.5f, 0.455f), Materiales.Get(i == 3 ? "led_ambar" : "led_verde"), 0, false);
        Texto(rack, "FIREWALL", new Vector3(0, 1.7f, 0.46f), 0.06f, Materiales.Hex("#e0f7ff"));
        Solido(rack, new Vector3(0.6f, 1.9f, 0.9f), new Vector3(0, 0.95f, 0));
        Usable(rack, "firewall", new Vector3(0.7f, 1.9f, 1.0f), new Vector3(0, 0.95f, 0.1f));
        Cartel(new Vector3(AN - 0.075f, 1.6f, 1.5f), -Mathf.Pi / 2, 0.8f, 0.6f, "#5a189a", "CONTRASEÑAS SEGURAS\n\n12+ caracteres · frase larga\nNunca la compartas\nActiva la doble verificación", 0.035f);
    }

    void Gerencia()
    {
        // escritorio de la gerente, credenza, sillas de visita y una mesa pequeña
        var (g, _) = Escritorio(-4.5f, 14.4f, 0, "grafico", conSilla: false);
        _ = g;
        Silla(-4.5f, 15.0f, 0, Piso4);
        foreach (var x in new[] { -5.4f, -3.6f }) Silla(x, 13.4f, Mathf.Pi, Piso4);
        var cred = Grupo(-4.5f, Sur - 0.3f);
        Caja(cred, new Vector3(2.2f, 0.75f, 0.45f), new Vector3(0, 0.375f, 0), Materiales.Get("madera"));
        Solido(cred, new Vector3(2.2f, 0.75f, 0.45f), new Vector3(0, 0.375f, 0));
        Cartel(new Vector3(-4.5f, 1.75f, Sur - 0.08f), Mathf.Pi, 1.4f, 0.75f, "#1c1e20", "ANDES DATA\n\nMisión: datos claros para\ndecisiones mejores", 0.045f, "#f2f1ec");
        Modelo("potted_plant_02", -8.3f, 0, 16.3f, 0.7f, 1.3f);
        Solido(Piso4, new Vector3(0.45f, 1.2f, 0.45f), new Vector3(-8.3f, 0.6f, 16.3f));
        Modelo("sofa_02", -7.9f, 0, 12.4f, Mathf.Pi / 2, 0.8f, colision: true);
        // tablero de indicadores del área (lo que mira la gerencia)
        var kpi = Grupo(-0.12f, 13.6f, -Mathf.Pi / 2);
        Caja(kpi, new Vector3(1.6f, 0.9f, 0.04f), new Vector3(0, 1.6f, 0), Materiales.Get("negro"));
        var mi = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.52f, 0.82f) }, Position = new Vector3(0, 1.6f, 0.025f), MaterialOverride = Materiales.Emisivo("#10304a", 1.0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        kpi.AddChild(mi);
        IndicadoresGerencia = Texto(kpi, "Indicadores del mes", new Vector3(0, 1.62f, 0.03f), 0.05f, Materiales.Hex("#e0f7ff"));
        IndicadoresGerencia.HorizontalAlignment = HorizontalAlignment.Center;
        Usable(kpi, "indicadores", new Vector3(1.6f, 1.0f, 0.3f), new Vector3(0, 1.6f, 0.15f));
    }

    public Label3D IndicadoresGerencia { get; private set; } = null!;

    void SalaReuniones()
    {
        // mesa larga para 10 personas, pantalla y pizarra
        var mesa = Grupo(4.5f, 13.6f);
        Caja(mesa, new Vector3(4.2f, 0.05f, 1.3f), new Vector3(0, 0.74f, 0), Materiales.Get("madera"));
        foreach (var x in new[] { -1.6f, 0f, 1.6f }) Caja(mesa, new Vector3(0.12f, 0.72f, 0.5f), new Vector3(x, 0.36f, 0), Materiales.Get("metal"));
        Solido(mesa, new Vector3(4.2f, 0.76f, 1.3f), new Vector3(0, 0.38f, 0));
        for (var i = 0; i < 4; i++)
        {
            var x = 3.0f + i * 1.0f;
            Silla(x, 12.6f, 0, Piso4);
            Silla(x, 14.6f, Mathf.Pi, Piso4);
        }
        var tv = Grupo(4.5f, Sur - 0.1f, Mathf.Pi);
        Caja(tv, new Vector3(2.0f, 1.15f, 0.05f), new Vector3(0, 1.55f, 0), Materiales.Get("negro"));
        var pan = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.92f, 1.07f) }, Position = new Vector3(0, 1.55f, 0.03f), MaterialOverride = Materiales.Emisivo("#1b4965", 0.9f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        tv.AddChild(pan);
        PantallaReuniones = Texto(tv, "Reunión diaria · 9:00\nEstado de los equipos de cada área", new Vector3(0, 1.58f, 0.04f), 0.06f, Materiales.Hex("#f2f1ec"));
        PantallaReuniones.HorizontalAlignment = HorizontalAlignment.Center;
        Usable(tv, "reunion", new Vector3(2.0f, 1.2f, 0.3f), new Vector3(0, 1.55f, 0.15f));
        Cartel(new Vector3(AN - 0.075f, 1.6f, 13.6f), -Mathf.Pi / 2, 1.2f, 0.7f, "#8a5a00", "AGENDA DE HOY\n\n9:00 Reunión diaria\n12:30 Revisión de incidentes\n17:00 Cierre de la jornada", 0.04f);
    }

    public Label3D PantallaReuniones { get; private set; } = null!;
}
