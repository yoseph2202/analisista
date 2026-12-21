using System;
using System.Collections.Generic;
using System.Linq;
using Analisista.Core;
using Analisista.Game;
using Godot;

namespace Analisista.UI;

/// <summary>
/// Fase 8: app «Mi carrera» de la computadora del jugador. Muestra los puntos de habilidad (de dónde salen y
/// cuántos quedan) y el árbol en cuatro ramas. Cada habilidad se aprende o mejora con un clic; reiniciar el
/// árbol es gratis y devuelve todos los puntos.
/// </summary>
public partial class MiCarrera : VBoxContainer
{
    /// <summary>Se compró o se reinició algo: el escritorio vuelve a aplicar los efectos.</summary>
    public event Action? Cambio;

    Label _disp = null!, _resumen = null!;
    Button _verFuentes = null!, _reiniciar = null!;
    VBoxContainer _fuentes = null!;
    HBoxContainer _ramas = null!;
    bool _confirmarReinicio;

    static Estado E => Juego.I.E;
    static CatalogoHabilidades Arbol => Juego.I.Arbol;

    public override void _Ready()
    {
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 0);
        var cab = new PanelContainer();
        cab.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Chip, 0, null, 0, 14));
        var cv = new VBoxContainer();
        cv.AddThemeConstantOverride("separation", 6);
        cab.AddChild(cv);
        var fila = new HBoxContainer();
        fila.AddThemeConstantOverride("separation", 14);
        var tit = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _disp = Tema.Etiqueta("", 22, Tema.Bold);
        _resumen = Tema.Parrafo("", 14, null, Tema.Suave);
        tit.AddChild(_disp);
        tit.AddChild(_resumen);
        fila.AddChild(tit);
        _verFuentes = new Button { Text = "¿Cómo gano puntos?", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _verFuentes.Pressed += () => { _fuentes.Visible = !_fuentes.Visible; _verFuentes.Text = _fuentes.Visible ? "Ocultar" : "¿Cómo gano puntos?"; };
        _reiniciar = new Button { Text = "Reiniciar árbol", SizeFlagsVertical = SizeFlags.ShrinkCenter, TooltipText = "Devuelve todos los puntos gastados para repartirlos de nuevo. Es gratis." };
        _reiniciar.Pressed += Reiniciar;
        fila.AddChild(_verFuentes);
        fila.AddChild(_reiniciar);
        cv.AddChild(fila);
        _fuentes = new VBoxContainer { Visible = false };
        _fuentes.AddThemeConstantOverride("separation", 2);
        cv.AddChild(_fuentes);
        AddChild(cab);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var m = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var (k, v) in new[] { ("margin_left", 14), ("margin_right", 14), ("margin_top", 12), ("margin_bottom", 14) }) m.AddThemeConstantOverride(k, v);
        _ramas = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _ramas.AddThemeConstantOverride("separation", 12);
        m.AddChild(_ramas);
        scroll.AddChild(m);
        AddChild(scroll);
        Pintar();
    }

    public void Pintar()
    {
        if (!IsInsideTree()) return;
        var casos = Juego.I.Casos;
        var ganados = Habilidades.Ganados(E, casos);
        var disp = ganados - Habilidades.Gastados(E);
        _disp.Text = disp == 1 ? "1 punto de habilidad disponible" : $"{disp} puntos de habilidad disponibles";
        _resumen.Text = ganados == 0
            ? "Ganas puntos al resolver misiones, subir de nivel en la mesa de ayuda y con los ascensos. Aprender el nivel 1 de una habilidad cuesta 1 punto; el nivel 2, 2 puntos; el nivel 3, 3 puntos."
            : $"Ganaste {ganados} en total. El nivel 1 de una habilidad cuesta 1 punto, el 2 cuesta 2 y el 3 cuesta 3. Puedes reiniciar el árbol gratis cuando quieras.";
        _confirmarReinicio = false;
        _reiniciar.Text = "Reiniciar árbol";
        _reiniciar.Disabled = Habilidades.Gastados(E) == 0;

        foreach (var n in _fuentes.GetChildren()) { _fuentes.RemoveChild(n); n.QueueFree(); }
        var fuentes = Habilidades.Fuentes(E, casos);
        if (fuentes.Count == 0) _fuentes.AddChild(Tema.Parrafo("Todavía no ganaste puntos. Resuelve tu primera misión con Dato para ganar el primero.", 14, null, Tema.Suave));
        foreach (var f in fuentes) _fuentes.AddChild(Tema.Parrafo($"+{f.Puntos}   {f.Concepto}", 14));
        _fuentes.AddChild(Tema.Parrafo("También: +1 por cada misión resuelta sin pedir la última pista, +1 por cada nivel de especialidad de soporte, +2 por cada ascenso con Elena y +1 por logros (tres jornadas seguidas sin reaperturas; tres áreas con 70 % de satisfacción).", 13, null, Tema.Suave));

        foreach (var n in _ramas.GetChildren()) { _ramas.RemoveChild(n); n.QueueFree(); }
        foreach (var r in Arbol.Ramas) _ramas.AddChild(Rama(r, disp));
    }

    Control Rama(RamaDef r, int disp)
    {
        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(210, 0) };
        col.AddThemeConstantOverride("separation", 8);
        var color = Color.FromHtml(r.Color);
        var cab = new PanelContainer();
        cab.AddThemeStyleboxOverride("panel", Tema.Caja(color, 10, null, 0, 10));
        var cv = new VBoxContainer();
        cv.AddChild(Tema.Etiqueta(r.Nombre, 17, Tema.Bold, Colors.White));
        cv.AddChild(Tema.Parrafo(r.Descripcion, 13, null, new Color(1, 1, 1, 0.9f)));
        cab.AddChild(cv);
        col.AddChild(cab);
        // primero las de entrada, después las que dependen de ellas
        var orden = Arbol.DeRama(r.Id).OrderBy(h => h.Requiere.Count).ThenBy(h => Arbol.Habilidades.IndexOf(h));
        foreach (var h in orden) col.AddChild(Tarjeta(h, color));
        return col;
    }

    Control Tarjeta(HabilidadDef h, Color color)
    {
        var n = E.Nivel(h.Id);
        var imp = Habilidades.Impedimento(E, Arbol, Juego.I.Casos, h.Id);
        var p = new PanelContainer { Name = "hab_" + h.Id };
        p.AddThemeStyleboxOverride("panel", Tema.Caja(n > 0 ? new Color(color, 0.1f) : Tema.Panel, 10, n > 0 ? color : Tema.Linea, n > 0 ? 2 : 1, 10));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 4);
        p.AddChild(v);
        var cab = new HBoxContainer();
        var nom = Tema.Parrafo((h.Requiere.Count > 0 ? "↳ " : "") + h.Nombre, 15, Tema.Bold);
        nom.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        cab.AddChild(nom);
        cab.AddChild(Tema.Etiqueta(new string('●', n) + new string('○', h.Maximo - n), 14, null, n > 0 ? color : Tema.Suave));
        v.AddChild(cab);
        v.AddChild(Tema.Parrafo(h.Resumen, 13, null, Tema.Suave));
        if (n > 0) v.AddChild(Tema.Parrafo("Ahora: " + h.Niveles[n - 1].Descripcion, 13, null, Tema.Tinta));
        if (n < h.Maximo) v.AddChild(Tema.Parrafo((n == 0 ? "" : "Siguiente nivel: ") + h.Niveles[n].Descripcion, 13, null, n == 0 ? Tema.Tinta : Tema.Suave));
        if (n >= h.Maximo) { v.AddChild(Tema.Etiqueta("✓ Al máximo", 13, Tema.SemiBold, Tema.Ok)); return p; }
        var costo = Habilidades.Costo(n + 1);
        var b = new Button { Text = $"{(n == 0 ? "Aprender" : "Mejorar")} · {costo} punto{(costo == 1 ? "" : "s")}", Disabled = imp is not null, TooltipText = imp ?? "" };
        b.AddThemeFontSizeOverride("font_size", 14);
        var id = h.Id;
        b.Pressed += () => Mejorar(id);
        v.AddChild(b);
        if (imp is not null && !imp.StartsWith("Cuesta")) v.AddChild(Tema.Parrafo(imp, 12, null, Tema.Aviso));
        return p;
    }

    /// <summary>Para pruebas y para el botón de cada tarjeta.</summary>
    public bool Mejorar(string id)
    {
        if (!Habilidades.Mejorar(E, Arbol, Juego.I.Casos, id)) return false;
        Juego.I.Guardar();
        Pintar();
        Cambio?.Invoke();
        return true;
    }

    void Reiniciar()
    {
        // Dos pasos para que un clic sin querer no borre el árbol (igual es gratis y se rehace).
        if (!_confirmarReinicio)
        {
            _confirmarReinicio = true;
            _reiniciar.Text = "¿Seguro? Pulsa otra vez";
            return;
        }
        Habilidades.Reiniciar(E);
        Juego.I.Guardar();
        Pintar();
        Cambio?.Invoke();
    }
}
