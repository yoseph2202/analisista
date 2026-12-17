using System.Collections.Generic;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Fase 7: los dos ambientes del fondo del pasillo del piso 3, que antes estaban «en remodelación»:
/// la recepción (oeste, con Milagros y la sala de espera) y el almacén de equipos (este, donde llegan
/// los pedidos de repuestos). Son alas pegadas al edificio, fuera de x = ±9.
/// </summary>
public partial class Oficina
{
    public const float AlaZ0 = 7f, AlaZ1 = 13f, AlaAncho = 4.5f, PuertaAlaZ = 8.5f;

    static readonly Dictionary<string, Lugar> LugaresAlas = new()
    {
        ["recepcion"] = new(new(-AN - 1.3f, 0, PuertaAlaZ + 0.3f), new(-AN - 3.6f, 10.2f)),
        ["milagros"] = new(new(-AN - 1.6f, 0, 10.4f), new(-AN - 3.6f, 10.4f)),
        ["visitas"] = new(new(-AN - 1.7f, 0, 9.2f), new(-AN - 2.6f, 9.2f)),
        ["almacen_equipos"] = new(new(AN + 1.3f, 0, PuertaAlaZ + 0.3f), new(AN + 3.6f, 10.5f)),
        ["inventario"] = new(new(AN + 1.6f, 0, 11.3f), new(AN + 1.6f, 12.6f)),
    };

    void Alas()
    {
        foreach (var (k, v) in LugaresAlas) Lugares[k] = v;
        foreach (var lado in new[] { -1, 1 }) EstructuraAla(lado);
        Recepcion();
        AlmacenEquipos();
    }

    /// <summary>Piso, techo, paredes y luces de un ala (lado -1 = oeste, 1 = este).</summary>
    void EstructuraAla(int lado)
    {
        float x0 = lado * AN, x1 = lado * (AN + AlaAncho), xc = (x0 + x1) / 2, largo = AlaZ1 - AlaZ0, zc = (AlaZ0 + AlaZ1) / 2;
        Caja(this, new Vector3(AlaAncho, 0.02f, largo), new Vector3(xc, -0.01f, zc), Materiales.Get(lado < 0 ? "madera" : "piso_tecnico"), 0, false);
        Solido(this, new Vector3(AlaAncho + 0.4f, 0.2f, largo + 0.4f), new Vector3(xc, -0.1f, zc));
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(AlaAncho, largo), FlipFaces = true }, MaterialOverride = Materiales.Get("techo"), Position = new Vector3(xc, ALTO, zc) });
        Caja(this, new Vector3(AlaAncho + 0.4f, 0.1f, largo + 0.4f), new Vector3(xc, ALTO + 0.06f, zc), Materiales.Get("concreto"));
        Pared(x1, AlaZ0, x1, AlaZ1);
        Pared(x0, AlaZ0, x1, AlaZ0);
        Pared(x0, AlaZ1, x1, AlaZ1);
        Caja(this, new Vector3(AlaAncho, 0.1f, 0.02f), new Vector3(xc, 0.05f, AlaZ0 + 0.07f), Materiales.Get("plastico"), 0, false);
        Caja(this, new Vector3(AlaAncho, 0.1f, 0.02f), new Vector3(xc, 0.05f, AlaZ1 - 0.07f), Materiales.Get("plastico"), 0, false);
        foreach (var z in new[] { 8.8f, 11.4f })
        {
            Caja(this, new Vector3(0.6f, 0.03f, 1.2f), new Vector3(xc, ALTO - 0.015f, z), Materiales.Get("panel_luz"), 0, false);
            var l = new SpotLight3D
            {
                Position = new Vector3(xc, ALTO - 0.04f, z), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0), LightEnergy = 1.4f, SpotRange = 5.2f, SpotAngle = 72,
                SpotAngleAttenuation = 0.6f, SpotAttenuation = 1.1f, LightColor = Materiales.Hex(lado < 0 ? "#fff1dc" : "#f2f6ff"), ShadowEnabled = false, LightSpecular = 0.35f,
            };
            AddChild(l);
            LucesTecho.Add(l);
        }
        AddChild(new OmniLight3D { Position = new Vector3(xc, 2.2f, zc), LightEnergy = 0.25f, OmniRange = 5.5f, OmniAttenuation = 1.5f, LightColor = Materiales.Hex("#fff6e8"), ShadowEnabled = false, LightSpecular = 0 });
    }

    void Recepcion()
    {
        const float xw = -AN - AlaAncho;   // pared oeste del ala (-13.5)
        // logo de la empresa en la pared del fondo, detrás del mostrador
        Caja(this, new Vector3(0.04f, 1.1f, 3.0f), new Vector3(xw + 0.08f, 1.75f, 10.4f), Materiales.Color3("#0f4a5e", 0.8f), 0, false);
        Texto(this, "ANDES DATA", new Vector3(xw + 0.105f, 1.92f, 10.4f), 0.3f, Materiales.Hex("#e3f3f8"), Mathf.Pi / 2);
        Texto(this, "Bienvenidos · piso 3", new Vector3(xw + 0.105f, 1.55f, 10.4f), 0.12f, Materiales.Hex("#ff8ab5"), Mathf.Pi / 2);
        // mostrador curvo (tres tramos) con tablero y una PC
        var m = Grupo(-AN - 2.4f, 10.4f);
        Caja(m, new Vector3(0.55f, 1.05f, 2.4f), new Vector3(0, 0.525f, 0), Materiales.Get("blanco"));
        Caja(m, new Vector3(0.7f, 0.04f, 2.5f), new Vector3(0.05f, 1.07f, 0), Materiales.Get("madera"));
        Caja(m, new Vector3(0.6f, 0.03f, 2.3f), new Vector3(-0.35f, 0.76f, 0), Materiales.Get("madera"));
        Caja(m, new Vector3(0.02f, 0.25f, 2.3f), new Vector3(0.29f, 0.7f, 0), Materiales.Color3("#0f4a5e", 0.8f), 0, false);
        Solido(m, new Vector3(0.7f, 1.1f, 2.5f), new Vector3(0.05f, 0.55f, 0));
        var mon = Grupo(-0.4f, -0.5f, -Mathf.Pi / 2, m);
        Caja(mon, new Vector3(0.5f, 0.3f, 0.03f), new Vector3(0, 1.05f, 0), Materiales.Get("negro"));
        Caja(mon, new Vector3(0.05f, 0.25f, 0.05f), new Vector3(0, 0.88f, -0.03f), Materiales.Get("metal_oscuro"));
        Silla(-AN - 3.3f, 10.4f, -Mathf.Pi / 2, Raiz);
        // libro de visitas y credenciales sobre el mostrador
        var libro = Grupo(-AN - 2.35f, 9.5f);
        Caja(libro, new Vector3(0.3f, 0.03f, 0.4f), new Vector3(0, 1.105f, 0), Materiales.Color3("#7f1d1d", 0.7f));
        Caja(libro, new Vector3(0.28f, 0.005f, 0.38f), new Vector3(0, 1.122f, 0), Materiales.Get("blanco"), 0, false);
        Caja(libro, new Vector3(0.15f, 0.06f, 0.1f), new Vector3(0, 1.11f, 0.35f), Materiales.Color3("#23406b", 0.6f));
        Usable(libro, "visitas", new Vector3(0.6f, 0.4f, 0.9f), new Vector3(0, 1.15f, 0.15f));
        // sala de espera: sofá, sillones, mesa de centro y plantas
        Modelo("sofa_02", -AN - 2.2f, 0, AlaZ1 - 0.55f, Mathf.Pi, 0.8f, colision: true);
        Modelo("modern_arm_chair_01", -AN - 0.8f, 0, 11.3f, -Mathf.Pi / 2, 0.8f, colision: true);
        Modelo("modern_coffee_table_01", -AN - 1.9f, 0, 11.4f, 0, 0.42f, colision: true);
        Modelo("potted_plant_02", -AN - 4.1f, 0, AlaZ1 - 0.45f, 0.4f, 1.2f);
        Solido(this, new Vector3(0.45f, 1.2f, 0.45f), new Vector3(-AN - 4.1f, 0.6f, AlaZ1 - 0.45f));
        Modelo("potted_plant_02", -AN - 4.1f, 0, AlaZ0 + 0.45f, 1.2f, 1.2f);
        Solido(this, new Vector3(0.45f, 1.2f, 0.45f), new Vector3(-AN - 4.1f, 0.6f, AlaZ0 + 0.45f));
        // puerta de vidrio hacia las escaleras y el ascensor de visitas (decorativa) y un cartel de wifi de visitas
        Caja(this, new Vector3(1.6f, 2.2f, 0.04f), new Vector3(-AN - 2.4f, 1.1f, AlaZ0 + 0.08f), Materiales.Get("vidrio"), 0, false);
        Caja(this, new Vector3(1.7f, 0.06f, 0.08f), new Vector3(-AN - 2.4f, 2.22f, AlaZ0 + 0.08f), Materiales.Get("aluminio"));
        Cartel(new Vector3(-AN - 2.4f, 2.5f, AlaZ0 + 0.1f), 0, 1.4f, 0.18f, "#1c1e20", "ESCALERAS · SALIDA DEL EDIFICIO", 0.04f, "#f2f1ec");
        Cartel(new Vector3(-AN - 0.9f, 1.55f, AlaZ1 - 0.08f), Mathf.Pi, 0.7f, 0.5f, "#23406b", "WI-FI DE VISITAS\n\nRed: AndesData-Visitas\nPide la clave en recepción", 0.03f);
    }

    void AlmacenEquipos()
    {
        const float xe = AN + AlaAncho;   // pared este del ala (13.5)
        // estantes metálicos con cajas de equipos nuevos (rotuladas)
        var etiquetas = new[] { "MONITORES 24\"", "PC DE ESCRITORIO", "LAPTOPS · TECLADOS", "IMPRESORAS · TÓNER" };
        for (var i = 0; i < 2; i++)
        {
            var z = 9.3f + i * 2.2f;
            Modelo("steel_frame_shelves_01", xe - 0.4f, 0, z, -Mathf.Pi / 2, 1.9f, null, true);
            var rnd = new RandomNumberGenerator { Seed = (ulong)(100 + i) };
            for (var nivel = 0; nivel < 3; nivel++)
                for (var j = 0; j < 3; j++)
                {
                    var tam = new Vector3(0.28f, rnd.RandfRange(0.16f, 0.28f), rnd.RandfRange(0.2f, 0.27f));
                    Caja(this, tam, new Vector3(xe - 0.4f, 0.42f + nivel * 0.55f + tam.Y / 2, z - 0.3f + j * 0.3f), Materiales.Get("carton"));
                }
            Cartel(new Vector3(xe - 0.11f, 2.05f, z), -Mathf.Pi / 2, 1.1f, 0.16f, "#1c1e20", etiquetas[i * 2] + " · " + etiquetas[i * 2 + 1], 0.035f, "#f2f1ec");
        }
        // mesa de recepción de pedidos con cajas recién llegadas y una tablet de inventario
        var mesa = Grupo(AN + 1.6f, AlaZ1 - 0.5f);
        Caja(mesa, new Vector3(1.8f, 0.05f, 0.7f), new Vector3(0, 0.9f, 0), Materiales.Get("madera"));
        foreach (var (x, z) in new[] { (-0.85f, -0.3f), (0.85f, -0.3f), (-0.85f, 0.3f), (0.85f, 0.3f) }) Caja(mesa, new Vector3(0.05f, 0.88f, 0.05f), new Vector3(x, 0.44f, z), Materiales.Get("metal"));
        Caja(mesa, new Vector3(0.5f, 0.35f, 0.4f), new Vector3(-0.5f, 1.1f, 0), Materiales.Get("carton"));
        Caja(mesa, new Vector3(0.35f, 0.22f, 0.3f), new Vector3(0.05f, 1.035f, 0.05f), Materiales.Get("carton"));
        var tablet = Caja(mesa, new Vector3(0.3f, 0.02f, 0.22f), new Vector3(0.55f, 0.935f, 0), Materiales.Emisivo("#0b2545", 0.9f), 0, false);
        tablet.Rotation = new Vector3(-0.25f, 0, 0);
        Solido(mesa, new Vector3(1.8f, 0.95f, 0.7f), new Vector3(0, 0.47f, 0));
        Usable(mesa, "inventario", new Vector3(1.8f, 0.6f, 0.9f), new Vector3(0, 1.1f, 0));
        Cartel(new Vector3(AN + 1.6f, 1.75f, AlaZ1 - 0.08f), Mathf.Pi, 1.2f, 0.4f, "#c4622d", "RECEPCIÓN DE PEDIDOS\nLo que pide soporte llega aquí", 0.035f);
        // pallet con cajas y un carro (cajas en el piso)
        var pallet = Grupo(AN + 1.0f, 10.3f);
        Caja(pallet, new Vector3(1.0f, 0.12f, 1.0f), new Vector3(0, 0.06f, 0), Materiales.Get("madera"));
        Caja(pallet, new Vector3(0.9f, 0.5f, 0.9f), new Vector3(0, 0.37f, 0), Materiales.Get("carton"));
        Caja(pallet, new Vector3(0.6f, 0.35f, 0.6f), new Vector3(0.1f, 0.795f, -0.05f), Materiales.Get("carton"));
        Solido(pallet, new Vector3(1.0f, 1.0f, 1.0f), new Vector3(0, 0.5f, 0));
        Modelo("WetFloorSign_01", AN + 0.5f, 0, AlaZ0 + 0.5f, 0.6f, 0.6f);
    }

    /// <summary>Abre el paso entre el pasillo y cada ala (antes eran puertas «en remodelación»).</summary>
    void PuertasAlas()
    {
        foreach (var (x, rot, texto, color) in new[] { (-AN, Mathf.Pi / 2, "RECEPCIÓN", "#0f4a5e"), (AN, -Mathf.Pi / 2, "ALMACÉN DE EQUIPOS", "#c4622d") })
        {
            // marco de la puerta y letrero hacia el pasillo
            var g = new Node3D { Position = new Vector3(x + (x < 0 ? 0.075f : -0.075f), 0, PuertaAlaZ), Rotation = new Vector3(0, rot, 0) };
            AddChild(g);
            foreach (var s in new[] { -0.65f, 0.65f }) Caja(g, new Vector3(0.08f, 2.2f, 0.16f), new Vector3(s, 1.1f, 0), Materiales.Get("aluminio"));
            Caja(g, new Vector3(1.38f, 0.08f, 0.16f), new Vector3(0, 2.2f, 0), Materiales.Get("aluminio"));
            Cartel(new Vector3(0, 2.5f, 0.04f), 0, 1.25f, 0.18f, color, texto, 0.045f, "#f2f1ec").Reparent(g, false);
        }
    }
}
