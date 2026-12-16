using System;
using System.Collections.Generic;
using Analisista.Core;
using Analisista.Game;
using Godot;

namespace Analisista.UI;

/// <summary>
/// Conversaciones en la parte de abajo de la pantalla, con el retrato EN VIVO de quien habla
/// (una cámara pequeña apunta a su cara) y el texto que aparece letra por letra.
/// E, Enter o Espacio: siguiente. "Saltar" lleva a la última línea.
/// </summary>
public partial class DialogoUI : CanvasLayer
{
    public Func<string, Persona?> BuscarPersona = _ => null;
    public bool Abierto => _caja.Visible;

    PanelContainer _caja = null!;
    Label _quien = null!;
    RichTextLabel _texto = null!;
    Button _sig = null!, _saltar = null!;
    SubViewport _vista = null!;
    Camera3D _camRetrato = null!;
    TextureRect _retrato = null!;
    Avatar _avatarYo = null!;
    readonly List<Linea> _lineas = new();
    Action? _fin;
    Persona? _hablando;
    Tween? _escribe;

    public override void _Ready()
    {
        Layer = 8;
        var raiz = new Control { Theme = Tema.Base(), MouseFilter = Control.MouseFilterEnum.Ignore };
        raiz.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(raiz);
        _caja = new PanelContainer { Visible = false };
        _caja.AddThemeStyleboxOverride("panel", Tema.Caja(new Color(Tema.Panel, 0.97f), 18, Tema.Linea, 1, 20));
        _caja.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _caja.OffsetTop = -250; _caja.OffsetBottom = -24;
        void Acomodar()
        {
            var ancho = Mathf.Min(920, GetViewport().GetVisibleRect().Size.X - 40);
            _caja.OffsetLeft = -ancho / 2; _caja.OffsetRight = ancho / 2;
        }
        GetViewport().SizeChanged += Acomodar;
        Acomodar();
        raiz.AddChild(_caja);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 18);
        _caja.AddChild(h);

        // retrato en vivo
        _vista = new SubViewport { Size = new Vector2I(256, 256), TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, Msaa3D = Viewport.Msaa.Msaa2X };
        _camRetrato = new Camera3D { Fov = 26, Near = 0.05f, Far = 30 };
        _vista.AddChild(_camRetrato);
        AddChild(_vista);
        var marco = new Panel { CustomMinimumSize = new Vector2(150, 150), ClipChildren = CanvasItem.ClipChildrenMode.Only };
        marco.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Chip, 75, null, 0, 0));
        _retrato = new TextureRect { Texture = _vista.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered };
        _retrato.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        marco.AddChild(_retrato);
        _avatarYo = new Avatar { Visible = false };
        _avatarYo.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        marco.AddChild(_avatarYo);
        var col = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        col.AddChild(marco);
        h.AddChild(col);

        var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 8);
        _quien = Tema.Etiqueta("", 20, Tema.Bold, Tema.Acento);
        _texto = Tema.Rico("", 19);
        _texto.FitContent = false;
        _texto.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        _texto.CustomMinimumSize = new Vector2(0, 110);
        _texto.ScrollActive = true;
        var botones = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        botones.AddThemeConstantOverride("separation", 10);
        _saltar = new Button { Text = "Saltar" };
        _saltar.AddThemeStyleboxOverride("normal", Tema.Caja(Tema.Panel, 10, Tema.Linea, 2, 14));
        _sig = Tema.Primario("Siguiente  (E)");
        _sig.CustomMinimumSize = new Vector2(170, 46);
        _saltar.Pressed += () => { if (_lineas.Count > 1) _lineas.RemoveRange(0, _lineas.Count - 1); Mostrar(); };
        _sig.Pressed += Avanzar;
        botones.AddChild(_saltar); botones.AddChild(_sig);
        v.AddChild(_quien); v.AddChild(_texto); v.AddChild(botones);
        h.AddChild(v);
    }

    public void Decir(IEnumerable<Linea> lineas, Action? fin = null)
    {
        _lineas.Clear();
        _lineas.AddRange(lineas);
        _fin = fin;
        if (_lineas.Count == 0) { Cerrar(); return; }
        _caja.Visible = true;
        Mostrar();
    }

    void Mostrar()
    {
        if (_hablando is not null) _hablando.Hablando = false;
        var l = _lineas[0];
        var yo = l.Quien == "yo";
        var nombre = Juego.I.NombreJugador;
        _quien.Text = yo ? $"{(string.IsNullOrEmpty(nombre) ? "Yo" : nombre)} (yo)" : Conversaciones.Nombres.GetValueOrDefault(l.Quien, l.Quien);
        _texto.Text = Bb.Esc(l.Texto);
        _texto.VisibleRatio = 0;
        _escribe?.Kill();
        _escribe = CreateTween();
        var seg = Juego.I.Graficos.MenosMovimiento ? 0.01f : Mathf.Clamp(l.Texto.Length / 70f, 0.25f, 2.2f);
        _escribe.TweenProperty(_texto, "visible_ratio", 1f, seg);
        _sig.Text = _lineas.Count > 1 ? "Siguiente  (E)" : "Listo  (E)";
        _saltar.Visible = _lineas.Count > 2;
        _avatarYo.Visible = yo;
        _retrato.Visible = !yo;
        _hablando = yo ? null : BuscarPersona(l.Quien);
        if (_hablando is not null) _hablando.Hablando = true;
        _vista.RenderTargetUpdateMode = _hablando is null ? SubViewport.UpdateMode.Disabled : SubViewport.UpdateMode.Always;
        if (yo) _avatarYo.Indice = Juego.I.E.Jugador?.Avatar ?? 0;
        _sig.GrabFocus();
    }

    public override void _Process(double delta)
    {
        if (_hablando is null || !_caja.Visible) return;
        var cara = _hablando.PuntoCara();
        var frente = _hablando.Frente;
        var pos = cara + frente * 0.85f + Vector3.Up * 0.02f;
        _camRetrato.LookAtFromPosition(pos, cara, Vector3.Up);
    }

    public void Avanzar()
    {
        if (!_caja.Visible) return;
        if (_texto.VisibleRatio < 1) { _escribe?.Kill(); _texto.VisibleRatio = 1; return; }
        _lineas.RemoveAt(0);
        if (_lineas.Count == 0) { Cerrar(); return; }
        Mostrar();
    }

    void Cerrar()
    {
        if (_hablando is not null) _hablando.Hablando = false;
        _hablando = null;
        _vista.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _caja.Visible = false;
        var f = _fin;
        _fin = null;
        f?.Invoke();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_caja.Visible) return;
        if (e.IsActionPressed(Entradas.Avanzar) && !e.IsEcho())
        {
            GetViewport().SetInputAsHandled();
            Avanzar();
        }
    }
}
