using Godot;

namespace Analisista.UI;

/// <summary>Los 6 avatares del juego HTML (avatarSVG), dibujados con primitivas 2D.</summary>
public partial class Avatar : Control
{
    public record Estilo(string Piel, string Pelo, string Fondo, string Tipo);

    public static readonly Estilo[] Lista =
    {
        new("#f1c7a1", "#2b1d14", "#ff2e7e", "corto"),
        new("#c98e62", "#1a1210", "#1b7a9a", "largo"),
        new("#8d5a3b", "#120c08", "#ffb44d", "rizos"),
        new("#f6d5b8", "#c4682b", "#4fd69c", "mono"),
        new("#5e3a26", "#0d0907", "#7a5cff", "rapado"),
        new("#e0ac80", "#5a3a22", "#06222e", "gorro"),
    };

    int _indice;
    public int Indice { get => _indice; set { _indice = Mathf.Clamp(value, 0, Lista.Length - 1); QueueRedraw(); } }
    public bool Circular = true;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        var a = Lista[_indice];
        var k = Mathf.Min(Size.X, Size.Y) / 80f;
        var o = (Size - new Vector2(80, 80) * k) / 2;
        Vector2 P(float x, float y) => o + new Vector2(x, y) * k;
        var piel = Color.FromHtml(a.Piel);
        var pelo = Color.FromHtml(a.Pelo);
        if (Circular) DrawCircle(P(40, 40), 40 * k, Color.FromHtml(a.Fondo));
        else DrawRect(new Rect2(P(0, 0), new Vector2(80, 80) * k), Color.FromHtml(a.Fondo));
        // hombros (camisa blanca)
        var hombros = new Vector2[20];
        for (var i = 0; i < 20; i++) { var t = Mathf.Pi + i / 19f * Mathf.Pi; hombros[i] = P(40 + Mathf.Cos(t) * 26, 80 + Mathf.Sin(t) * 20); }
        DrawColoredPolygon(hombros, new Color(1, 1, 1, 0.9f));
        DrawRect(new Rect2(P(34, 52), new Vector2(12, 10) * k), piel);
        if (a.Tipo == "largo") DrawRect(new Rect2(P(17, 40), new Vector2(46, 30) * k), pelo);
        DrawCircle(P(40, 42), 18 * k, piel);
        switch (a.Tipo)
        {
            case "corto": Gorra(P, k, pelo, 22, 30); break;
            case "largo": Gorra(P, k, pelo, 24, 31); break;
            case "mono": Gorra(P, k, pelo, 22, 32); DrawCircle(P(40, 13), 8 * k, pelo); break;
            case "rapado": Gorra(P, k, new Color(pelo, 0.85f), 19, 33); break;
            case "rizos":
                foreach (var (x, y, r) in new[] { (24f, 30f, 9f), (34f, 22f, 9f), (46f, 22f, 9f), (56f, 30f, 9f), (20f, 40f, 7f), (60f, 40f, 7f) }) DrawCircle(P(x, y), r * k, pelo);
                break;
            case "gorro":
                Gorra(P, k, Color.FromHtml("#ff2e7e"), 23, 38);
                DrawRect(new Rect2(P(14, 35), new Vector2(52, 7) * k), Colors.White);
                break;
        }
        DrawCircle(P(33, 44), 2.2f * k, Color.FromHtml("#1a1210"));
        DrawCircle(P(47, 44), 2.2f * k, Color.FromHtml("#1a1210"));
        DrawArc(P(40, 47), 6 * k, 0.5f, Mathf.Pi - 0.5f, 12, Color.FromHtml("#1a1210"), 2 * k, true);
    }

    /// <summary>Casquete de pelo sobre la cabeza.</summary>
    void Gorra(System.Func<float, float, Vector2> P, float k, Color c, float radio, float baseY)
    {
        var pts = new Vector2[24];
        for (var i = 0; i < 24; i++) { var t = Mathf.Pi + i / 23f * Mathf.Pi; pts[i] = P(40 + Mathf.Cos(t) * radio, baseY + Mathf.Sin(t) * (radio * 0.75f)); }
        DrawColoredPolygon(pts, c);
    }
}
