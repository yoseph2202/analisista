using System;
using System.Collections.Generic;
using Analisista.Core.Soporte;
using Godot;

namespace Analisista.UI;

/// <summary>
/// Base de los equipos dibujados del taller: dibuja en un lienzo virtual de 1000×620 que se escala al espacio
/// disponible, y maneja zonas clicables (con menú si hay varias acciones), resaltado al pasar el ratón y
/// arrastrar y soltar (por ejemplo, un cable a un puerto).
/// </summary>
public abstract partial class VistaEquipo : Control
{
    public Taller Taller = null!;
    protected EstadoEquipo E => Taller.E;
    protected Ticket T => Taller.T!;

    public static readonly Vector2 Lienzo = new(1000, 620);

    /// <summary>Una parte del equipo con la que se puede hacer algo.</summary>
    protected sealed class Zona
    {
        public Rect2 R;
        public string Nombre = "";
        /// <summary>Opciones del menú (texto, acción). Con una sola, se hace directo al hacer clic.</summary>
        public List<(string texto, Action hacer)> Opciones = new();
        /// <summary>Si no es null, la zona se puede arrastrar; al soltar sobre una zona destino se llama con su id.</summary>
        public Action<string>? AlSoltar;
        public string? Destino;
    }

    protected readonly List<Zona> Zonas = new();
    Zona? _sobre;
    Zona? _arrastre;
    Vector2 _raton;
    bool _movio;
    PopupMenu _menu = null!;
    List<(string texto, Action hacer)> _menuOps = new();
    protected double Tiempo;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        _menu = new PopupMenu();
        _menu.AddThemeFontSizeOverride("font_size", 15);
        _menu.IdPressed += id => { if (id >= 0 && id < _menuOps.Count) _menuOps[(int)id].hacer(); };
        AddChild(_menu);
    }

    public override void _Process(double delta)
    {
        Tiempo += delta;
        QueueRedraw();   // luces que parpadean
    }

    /// <summary>Escala y desplazamiento del lienzo virtual al tamaño real.</summary>
    protected (float esc, Vector2 off) Ajuste()
    {
        var esc = Mathf.Min(Size.X / Lienzo.X, Size.Y / Lienzo.Y);
        var off = (Size - Lienzo * esc) / 2;
        return (esc, off);
    }

    Vector2 ALienzo(Vector2 p) { var (s, o) = Ajuste(); return (p - o) / s; }

    public override void _Draw()
    {
        var (s, o) = Ajuste();
        DrawSetTransform(o, 0, new Vector2(s, s));
        Zonas.Clear();
        Dibujar();
        // resaltado
        _sobre = ZonaEn(_raton, _arrastre);
        if (_arrastre is not null && _sobre?.Destino is not null) DrawRect(_sobre.R.Grow(3), new Color(1, 0.18f, 0.5f), false, 3);
        else if (_sobre is not null && _arrastre is null)
        {
            DrawRect(_sobre.R.Grow(3), new Color(1, 0.18f, 0.5f, 0.9f), false, 2.5f);
            var txt = _sobre.Nombre;
            var f = Tema.SemiBold;
            var ancho = f.GetStringSize(txt, HorizontalAlignment.Left, -1, 15).X + 16;
            var pos = new Vector2(Mathf.Clamp(_raton.X + 14, 0, Lienzo.X - ancho), Mathf.Clamp(_raton.Y + 18, 0, Lienzo.Y - 26));
            DrawRect(new Rect2(pos, new Vector2(ancho, 24)), new Color(0.02f, 0.13f, 0.18f, 0.92f));
            DrawString(f, pos + new Vector2(8, 17), txt, HorizontalAlignment.Left, -1, 15, Colors.White);
        }
        if (_arrastre is not null) DibujarArrastre(_raton);
        Encima();
        DrawSetTransform(Vector2.Zero);
    }

    Zona? ZonaEn(Vector2 p, Zona? excepto)
    {
        for (var i = Zonas.Count - 1; i >= 0; i--)
        {
            var z = Zonas[i];
            if (z == excepto || !z.R.HasPoint(p)) continue;
            if (excepto is not null && z.Destino is null) continue;
            return z;
        }
        return null;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm)
        {
            _raton = ALienzo(mm.Position);
            if (_arrastre is not null) _movio = true;
            QueueRedraw();
        }
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) return;
        _raton = ALienzo(mb.Position);
        if (mb.Pressed)
        {
            if (_arrastre is not null) { Soltar(); return; }   // segundo clic: soltar lo que llevaba
            var z = ZonaEn(_raton, null);
            if (z is null) return;
            AcceptEvent();
            if (z.AlSoltar is not null) { _arrastre = z; _movio = false; return; }
            Usar(z, mb.Position);
        }
        else if (_arrastre is not null && _movio) Soltar();
    }

    void Soltar()
    {
        var a = _arrastre;
        _arrastre = null;
        var destino = ZonaEn(_raton, a);
        if (a?.AlSoltar is not null && destino?.Destino is not null) a.AlSoltar(destino.Destino);
        QueueRedraw();
    }

    void Usar(Zona z, Vector2 enPantalla)
    {
        if (z.Opciones.Count == 1) { z.Opciones[0].hacer(); return; }
        if (z.Opciones.Count == 0) return;
        _menu.Clear();
        _menuOps = z.Opciones;
        _menu.AddSeparator(z.Nombre);
        for (var i = 0; i < z.Opciones.Count; i++) _menu.AddItem(z.Opciones[i].texto, i);
        _menu.Position = (Vector2I)(GetScreenPosition() + enPantalla);
        _menu.Popup();
    }

    /// <summary>Para las pruebas automáticas: usar la primera opción de la zona con ese nombre.</summary>
    public bool UsarZona(string nombre, int opcion = 0)
    {
        foreach (var z in Zonas)
            if (z.Nombre == nombre && opcion < z.Opciones.Count) { z.Opciones[opcion].hacer(); return true; }
        return false;
    }

    public IEnumerable<string> NombresDeZonas() { foreach (var z in Zonas) yield return z.Nombre; }

    /// <summary>Para las pruebas: soltar lo arrastrable de una zona sobre un destino.</summary>
    public bool Arrastrar(string desde, string destino)
    {
        foreach (var z in Zonas)
            if (z.Nombre == desde && z.AlSoltar is not null) { z.AlSoltar(destino); return true; }
        return false;
    }

    protected Zona Agregar(Rect2 r, string nombre, params (string, Action)[] ops)
    {
        var z = new Zona { R = r, Nombre = nombre, Opciones = new List<(string, Action)>(ops) };
        Zonas.Add(z);
        return z;
    }

    protected abstract void Dibujar();
    protected virtual void DibujarArrastre(Vector2 p) { }
    /// <summary>Se dibuja encima de todo (pantallas emergentes de la vista).</summary>
    protected virtual void Encima() { }
    /// <summary>Herramientas de diagnóstico propias del equipo (pestaña «Herramientas»).</summary>
    public abstract void Herramientas(VBoxContainer v);
    public virtual void Refrescar() { }

    // ---------- dibujo ----------

    protected void Caja(Rect2 r, Color c, Color? borde = null, float grosor = 2)
    {
        DrawRect(r, c);
        if (borde is { } b) DrawRect(r, b, false, grosor);
    }

    protected void Texto(Vector2 p, string t, int tam = 14, Color? c = null, FontFile? f = null, HorizontalAlignment al = HorizontalAlignment.Left, float ancho = -1) =>
        DrawString(f ?? Tema.SemiBold, p, t, al, ancho, tam, c ?? Tema.Tinta);

    protected void TextoMultilinea(Vector2 p, string t, int tam, Color c, float ancho, FontFile? f = null) =>
        DrawMultilineString(f ?? Tema.Regular, p, t, HorizontalAlignment.Left, ancho, tam, -1, c);

    /// <summary>Luz: "verde", "ambar", "rojo", "azul", "parpadeo" (verde que parpadea) o "apagado".</summary>
    protected void Led(Vector2 c, string estado, float radio = 7)
    {
        var on = estado switch { "parpadeo" or "ambar_parpadeo" => (int)(Tiempo * 5) % 2 == 0, "apagado" or "" => false, _ => true };
        var col = estado switch
        {
            "ambar" or "ambar_parpadeo" => new Color(1f, 0.66f, 0.1f),
            "rojo" => new Color(1f, 0.18f, 0.15f),
            "azul" => new Color(0.25f, 0.6f, 1f),
            _ => new Color(0.25f, 1f, 0.4f),
        };
        DrawCircle(c, radio + 2, new Color(0.08f, 0.08f, 0.08f));
        if (on)
        {
            DrawCircle(c, radio * 2.2f, new Color(col, 0.18f));
            DrawCircle(c, radio, col);
            DrawCircle(c - new Vector2(radio * 0.3f, radio * 0.3f), radio * 0.35f, new Color(1, 1, 1, 0.6f));
        }
        else DrawCircle(c, radio, new Color(0.22f, 0.24f, 0.22f));
    }

    /// <summary>Cable curvo entre dos puntos.</summary>
    protected void Cable(Vector2 a, Vector2 b, Color c, float grosor = 7, float caida = 60)
    {
        var pts = new Vector2[24];
        var m1 = a + new Vector2(0, caida);
        var m2 = b + new Vector2(0, caida);
        for (var i = 0; i < pts.Length; i++)
        {
            var t = i / (float)(pts.Length - 1);
            var u = 1 - t;
            pts[i] = u * u * u * a + 3 * u * u * t * m1 + 3 * u * t * t * m2 + t * t * t * b;
        }
        DrawPolyline(pts, c.Darkened(0.35f), grosor + 2, true);
        DrawPolyline(pts, c, grosor, true);
    }

    /// <summary>Puerto RJ45 (o USB) dibujado.</summary>
    protected void Puerto(Rect2 r, bool ocupado = false)
    {
        DrawRect(r, new Color(0.1f, 0.1f, 0.11f));
        DrawRect(new Rect2(r.Position + new Vector2(3, 3), r.Size - new Vector2(6, 8)), new Color(0.03f, 0.03f, 0.03f));
        DrawRect(new Rect2(r.Position + new Vector2(r.Size.X / 2 - 4, r.Size.Y - 6), new Vector2(8, 4)), new Color(0.03f, 0.03f, 0.03f));
        if (ocupado) DrawRect(new Rect2(r.Position + new Vector2(2, 2), r.Size - new Vector2(4, 4)), new Color(0.75f, 0.78f, 0.8f));
    }

    protected static Dictionary<string, string> P(params (string k, string v)[] ps)
    {
        var d = new Dictionary<string, string>();
        foreach (var (k, v) in ps) d[k] = v;
        return d;
    }
}
