using Godot;

namespace Analisista.UI;

/// <summary>Colores, letras y estilos de la interfaz (misma identidad que el juego HTML).</summary>
public static class Tema
{
    public static readonly Color Tinta = Color.FromHtml("#06222e");
    public static readonly Color Panel = Color.FromHtml("#ffffff");
    public static readonly Color Fondo = Color.FromHtml("#dff1f7");
    public static readonly Color Suave = Color.FromHtml("#46636f");
    public static readonly Color Linea = Color.FromHtml("#b9dbe6");
    public static readonly Color Acento = Color.FromHtml("#ff2e7e");
    public static readonly Color Azul = Color.FromHtml("#1b7a9a");
    public static readonly Color Ok = Color.FromHtml("#0f7b4f");
    public static readonly Color Aviso = Color.FromHtml("#a45a00");
    public static readonly Color Chip = Color.FromHtml("#eef8fb");
    public static readonly Color CodigoFondo = Color.FromHtml("#06222e");
    public static readonly Color CodigoTinta = Color.FromHtml("#e3f3f8");

    public static FontFile Regular => GD.Load<FontFile>("res://assets/fonts/Inter-Regular.ttf");
    public static FontFile SemiBold => GD.Load<FontFile>("res://assets/fonts/Inter-SemiBold.ttf");
    public static FontFile Bold => GD.Load<FontFile>("res://assets/fonts/Inter-Bold.ttf");
    public static FontFile Mono => GD.Load<FontFile>("res://assets/fonts/JetBrainsMono-Regular.ttf");
    public static FontFile MonoBold => GD.Load<FontFile>("res://assets/fonts/JetBrainsMono-Bold.ttf");

    static Theme? _tema;

    public static StyleBoxFlat Caja(Color fondo, int radio = 10, Color? borde = null, int grosor = 0, int margen = 12)
    {
        var s = new StyleBoxFlat { BgColor = fondo, ContentMarginLeft = margen, ContentMarginRight = margen, ContentMarginTop = margen * 0.7f, ContentMarginBottom = margen * 0.7f };
        s.SetCornerRadiusAll(radio);
        if (borde is { } b) { s.BorderColor = b; s.SetBorderWidthAll(grosor); }
        s.AntiAliasing = true;
        return s;
    }

    /// <summary>Tema general: letra Inter, botones redondeados, foco visible para teclado.</summary>
    public static Theme Base()
    {
        if (_tema is not null) return _tema;
        var t = new Theme { DefaultFont = Regular, DefaultFontSize = 17 };
        t.SetColor("font_color", "Label", Tinta);
        t.SetColor("default_color", "RichTextLabel", Tinta);
        t.SetFont("bold_font", "RichTextLabel", SemiBold);
        t.SetFont("mono_font", "RichTextLabel", Mono);
        t.SetFont("normal_font", "RichTextLabel", Regular);
        t.SetFontSize("mono_font_size", "RichTextLabel", 15);

        var normal = Caja(Panel, 10, Tinta, 2, 14);
        var hover = Caja(Chip, 10, Tinta, 2, 14);
        var pulsado = Caja(Linea, 10, Tinta, 2, 14);
        var foco = Caja(new Color(0, 0, 0, 0), 12, Acento, 3, 14);
        foco.SetExpandMarginAll(3);
        var apagado = Caja(new Color(Panel, 0.6f), 10, new Color(Tinta, 0.3f), 2, 14);
        t.SetStylebox("normal", "Button", normal);
        t.SetStylebox("hover", "Button", hover);
        t.SetStylebox("pressed", "Button", pulsado);
        t.SetStylebox("focus", "Button", foco);
        t.SetStylebox("disabled", "Button", apagado);
        t.SetColor("font_color", "Button", Tinta);
        t.SetColor("font_hover_color", "Button", Tinta);
        t.SetColor("font_pressed_color", "Button", Tinta);
        t.SetColor("font_focus_color", "Button", Tinta);
        t.SetColor("font_disabled_color", "Button", new Color(Tinta, 0.45f));
        t.SetFont("font", "Button", SemiBold);
        t.SetFontSize("font_size", "Button", 16);

        var campo = Caja(Panel, 10, Linea, 2, 12);
        var campoFoco = Caja(Panel, 10, Acento, 2, 12);
        t.SetStylebox("normal", "LineEdit", campo);
        t.SetStylebox("focus", "LineEdit", campoFoco);
        t.SetColor("font_color", "LineEdit", Tinta);
        t.SetColor("font_placeholder_color", "LineEdit", new Color(Suave, 0.8f));
        t.SetColor("caret_color", "LineEdit", Tinta);

        t.SetStylebox("panel", "PanelContainer", Caja(Panel, 16, Linea, 1, 18));
        t.SetStylebox("panel", "PopupMenu", Caja(Panel, 8, Linea, 1, 6));
        t.SetColor("font_color", "PopupMenu", Tinta);
        t.SetColor("font_hover_color", "PopupMenu", Tinta);
        t.SetStylebox("hover", "PopupMenu", Caja(Chip, 6, null, 0, 6));
        t.SetStylebox("normal", "OptionButton", normal);
        t.SetStylebox("hover", "OptionButton", hover);
        t.SetStylebox("pressed", "OptionButton", pulsado);
        t.SetStylebox("focus", "OptionButton", foco);
        t.SetColor("font_color", "OptionButton", Tinta);
        t.SetColor("font_hover_color", "OptionButton", Tinta);
        t.SetColor("font_color", "CheckBox", Tinta);
        t.SetColor("font_hover_color", "CheckBox", Tinta);
        t.SetColor("font_pressed_color", "CheckBox", Tinta);
        t.SetColor("font_hover_pressed_color", "CheckBox", Tinta);
        t.SetColor("font_focus_color", "CheckBox", Tinta);
        t.SetStylebox("focus", "CheckBox", foco);
        t.SetColor("font_color", "TabBar", Suave);
        t.SetStylebox("scroll", "VScrollBar", Caja(new Color(Linea, 0.4f), 6, null, 0, 2));
        t.SetStylebox("grabber", "VScrollBar", Caja(new Color(Suave, 0.6f), 6, null, 0, 2));
        t.SetStylebox("grabber_highlight", "VScrollBar", Caja(Suave, 6, null, 0, 2));
        t.SetStylebox("scroll", "HScrollBar", Caja(new Color(Linea, 0.4f), 6, null, 0, 2));
        t.SetStylebox("grabber", "HScrollBar", Caja(new Color(Suave, 0.6f), 6, null, 0, 2));
        t.SetColor("font_color", "Tree", Tinta);
        t.SetColor("title_button_color", "Tree", Tinta);
        t.SetFont("font", "Tree", Mono);
        t.SetFontSize("font_size", "Tree", 14);
        t.SetStylebox("panel", "Tree", Caja(Panel, 8, Linea, 1, 2));
        t.SetStylebox("title_button_normal", "Tree", Caja(Chip, 0, Linea, 1, 4));
        t.SetColor("guide_color", "Tree", Linea);
        t.SetStylebox("panel", "TooltipPanel", Caja(Tinta, 6, null, 0, 8));
        t.SetColor("font_color", "TooltipLabel", CodigoTinta);
        _tema = t;
        return t;
    }

    /// <summary>Botón principal (magenta).</summary>
    public static Button Primario(string texto)
    {
        var b = new Button { Text = texto };
        b.AddThemeStyleboxOverride("normal", Caja(Acento, 10, Acento, 2, 14));
        b.AddThemeStyleboxOverride("hover", Caja(Acento.Lightened(0.1f), 10, Acento, 2, 14));
        b.AddThemeStyleboxOverride("pressed", Caja(Acento.Darkened(0.15f), 10, Acento, 2, 14));
        foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) b.AddThemeColorOverride(c, Colors.White);
        return b;
    }

    public static Label Etiqueta(string texto, int tam = 17, FontFile? fuente = null, Color? color = null)
    {
        var l = new Label { Text = texto, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        l.AddThemeFontSizeOverride("font_size", tam);
        if (fuente is not null) l.AddThemeFontOverride("font", fuente);
        if (color is { } c) l.AddThemeColorOverride("font_color", c);
        return l;
    }

    public static RichTextLabel Rico(string bbcode, int tam = 16)
    {
        var r = new RichTextLabel { BbcodeEnabled = true, Text = bbcode, FitContent = true, ScrollActive = false, SelectionEnabled = true };
        r.AddThemeFontSizeOverride("normal_font_size", tam);
        r.AddThemeFontSizeOverride("bold_font_size", tam);
        return r;
    }

    /// <summary>
    /// Una etiqueta que hace salto de línea no pide ancho mínimo: dentro de una fila (HBox) que no la
    /// estira se encoge a una letra por línea. Aquí se corrige en todo el árbol: si nadie le da ancho,
    /// se apaga el salto de línea (los textos de una fila son cortos).
    /// </summary>
    public static void ArreglarEnvoltura(Node raiz)
    {
        foreach (var n in raiz.GetChildren())
        {
            if (n is Label l && l.AutowrapMode != TextServer.AutowrapMode.Off && l.CustomMinimumSize.X <= 0 && SinAncho(l))
                l.AutowrapMode = TextServer.AutowrapMode.Off;
            ArreglarEnvoltura(n);
        }
    }

    static bool SinAncho(Control c)
    {
        Node? n = c;
        while (n is Control x && x.GetParent() is Control padre)
        {
            if (x.CustomMinimumSize.X > 0) return false;
            if (padre is CenterContainer) return true;
            if (padre is HBoxContainer && (x.SizeFlagsHorizontal & Control.SizeFlags.Expand) == 0) return true;
            if (padre is HBoxContainer || padre is ScrollContainer || padre is Window) return false;
            if (padre is not (VBoxContainer or MarginContainer or PanelContainer)) return false;
            n = padre;
        }
        return false;
    }
}
