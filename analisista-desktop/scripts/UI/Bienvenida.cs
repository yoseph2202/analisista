using System;
using Analisista.Core;
using Analisista.Game;
using Godot;

namespace Analisista.UI;

/// <summary>Crear o cambiar mi personaje: nombre y avatar. También permite empezar de cero.</summary>
public partial class Bienvenida : CanvasLayer
{
    [Signal] public delegate void ListoEventHandler();

    LineEdit _nombre = null!;
    Label _falta = null!, _titulo = null!;
    Button _empezar = null!, _deCero = null!;
    HBoxContainer _avatares = null!;
    int _elegido;
    Control _confirmar = null!;

    public override void _Ready()
    {
        Callable.From(() => Tema.ArreglarEnvoltura(this)).CallDeferred();
        Layer = 20;
        Visible = false;
        var raiz = new Control { Theme = Tema.Base() };
        raiz.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(raiz);
        var velo = new ColorRect { Color = new Color(Tema.Tinta, 0.6f) };
        velo.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        raiz.AddChild(velo);
        var centro = new CenterContainer();
        centro.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        raiz.AddChild(centro);
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Panel, 22, null, 0, 30));
        centro.AddChild(p);
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(620, 0) };
        v.AddThemeConstantOverride("separation", 14);
        p.AddChild(v);
        _titulo = Tema.Etiqueta("Tu primer día en Andes Data", 34, Tema.Bold);
        v.AddChild(_titulo);
        v.AddChild(Tema.Rico("Vas a trabajar como analista de datos en una consultora de Lima. [b]Carla[/b], tu jefa, te da los casos; en tu computadora, [b]Dato[/b] te explica todo paso a paso. Equivocarse no resta puntos.", 17));
        v.AddChild(Tema.Etiqueta("¿Cómo te llamas?", 16, Tema.SemiBold));
        _nombre = new LineEdit { PlaceholderText = "Escribe tu nombre", MaxLength = 20, CustomMinimumSize = new Vector2(0, 46) };
        _nombre.TextSubmitted += _ => Empezar();
        v.AddChild(_nombre);
        v.AddChild(Tema.Etiqueta("Elige tu personaje", 16, Tema.SemiBold));
        _avatares = new HBoxContainer();
        _avatares.AddThemeConstantOverride("separation", 10);
        for (var i = 0; i < Avatar.Lista.Length; i++)
        {
            var b = new Button { CustomMinimumSize = new Vector2(84, 84), ToggleMode = true, TooltipText = $"Personaje {i + 1}" };
            var av = new Avatar { Indice = i };
            av.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            av.OffsetLeft = 6; av.OffsetTop = 6; av.OffsetRight = -6; av.OffsetBottom = -6;
            b.AddChild(av);
            var k = i;
            b.Pressed += () => Elegir(k);
            _avatares.AddChild(b);
        }
        v.AddChild(_avatares);
        _falta = Tema.Etiqueta("Escribe tu nombre para empezar.", 15, null, Color.FromHtml("#b3123f"));
        _falta.Visible = false;
        v.AddChild(_falta);
        var botones = new HBoxContainer();
        botones.AddThemeConstantOverride("separation", 10);
        _empezar = Tema.Primario("Empezar mi primer día");
        _empezar.CustomMinimumSize = new Vector2(0, 50);
        _empezar.Pressed += Empezar;
        _deCero = new Button { Text = "Empezar el juego de cero" };
        _deCero.Pressed += () => _confirmar.Visible = true;
        botones.AddChild(_empezar); botones.AddChild(_deCero);
        v.AddChild(botones);

        // confirmación para empezar de cero
        _confirmar = new VBoxContainer { Visible = false };
        _confirmar.AddChild(Tema.Rico("[b]¿Empezar de cero?[/b] Se borran tus puntos y tus casos resueltos. Esto no se puede deshacer.", 16));
        var fila = new HBoxContainer();
        fila.AddThemeConstantOverride("separation", 10);
        var no = new Button { Text = "Cancelar" };
        no.Pressed += () => _confirmar.Visible = false;
        var si = Tema.Primario("Sí, empezar de cero");
        si.Pressed += () => { Juego.I.EmpezarDeCero(); _confirmar.Visible = false; Abrir(); };
        fila.AddChild(no); fila.AddChild(si);
        _confirmar.AddChild(fila);
        v.AddChild(_confirmar);
    }

    void Elegir(int i)
    {
        _elegido = i;
        for (var k = 0; k < _avatares.GetChildCount(); k++)
        {
            var b = _avatares.GetChild<Button>(k);
            b.ButtonPressed = k == i;
            b.AddThemeStyleboxOverride("normal", Tema.Caja(Tema.Panel, 12, k == i ? Tema.Acento : Tema.Linea, k == i ? 4 : 2, 4));
        }
    }

    public void Abrir()
    {
        var j = Juego.I.E.Jugador;
        _nombre.Text = j?.Nombre ?? "";
        Elegir(j?.Avatar ?? 0);
        _empezar.Text = j is null ? "Empezar mi primer día" : "Guardar y volver";
        _titulo.Text = j is null ? "Tu primer día en Andes Data" : "Mi personaje";
        _deCero.Visible = j is not null;
        _falta.Visible = false;
        _confirmar.Visible = false;
        Visible = true;
        _nombre.GrabFocus();
    }

    void Empezar()
    {
        var n = _nombre.Text.Trim();
        if (n.Length == 0) { _falta.Visible = true; _nombre.GrabFocus(); return; }
        var e = Juego.I.E;
        e.Jugador = new Core.Jugador { Nombre = n, Avatar = _elegido };
        e.VioBienvenida = true;
        Juego.I.Guardar();
        Visible = false;
        EmitSignal(SignalName.Listo);
    }
}
