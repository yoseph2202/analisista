using System;
using System.Threading.Tasks;
using Analisista.Core;
using Analisista.Game;
using Godot;

namespace Analisista.UI;

/// <summary>
/// Capa de ayuda sobre la oficina: quién soy y mis puntos, qué tengo que hacer ahora,
/// qué estoy mirando (tecla E), flecha guía, botones "Ir directo" y fundidos.
/// </summary>
public partial class Hud : CanvasLayer
{
    [Signal] public delegate void IrDirectoEventHandler(string lugar);
    [Signal] public delegate void EntrarEventHandler();

    Label _nombre = null!, _cargo = null!, _puntos = null!, _objetivo = null!, _uso = null!, _flechaTxt = null!, _fps = null!;
    ProgressBar _barra = null!;
    Control _flecha = null!, _flechaIcono = null!, _entrar = null!;
    ColorRect _mira = null!;
    PanelContainer _usoCaja = null!, _toast = null!;
    ColorRect _fundido = null!;
    Label _toastTit = null!, _toastSub = null!;

    public override void _Ready()
    {
        Callable.From(() => Tema.ArreglarEnvoltura(this)).CallDeferred();
        Layer = 5;
        var raiz = new Control { Theme = Tema.Base(), MouseFilter = Control.MouseFilterEnum.Ignore };
        raiz.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(raiz);

        // tarjeta del jugador (arriba a la izquierda)
        var yo = new PanelContainer { Position = new Vector2(20, 18), MouseFilter = Control.MouseFilterEnum.Ignore };
        yo.AddThemeStyleboxOverride("panel", Tema.Caja(new Color(Tema.Tinta, 0.82f), 14, null, 0, 14));
        var yoV = new VBoxContainer { CustomMinimumSize = new Vector2(250, 0) };
        yoV.AddThemeConstantOverride("separation", 3);
        _nombre = Tema.Etiqueta("", 19, Tema.Bold, Tema.CodigoTinta);
        _cargo = Tema.Etiqueta("", 14, Tema.SemiBold, Tema.Acento);
        _barra = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8), MaxValue = 1 };
        _barra.AddThemeStyleboxOverride("background", Tema.Caja(new Color(1, 1, 1, 0.18f), 4, null, 0, 0));
        _barra.AddThemeStyleboxOverride("fill", Tema.Caja(Tema.Acento, 4, null, 0, 0));
        _puntos = Tema.Etiqueta("", 13, null, new Color(Tema.CodigoTinta, 0.85f));
        yoV.AddChild(_nombre); yoV.AddChild(_cargo); yoV.AddChild(_barra); yoV.AddChild(_puntos);
        yo.AddChild(yoV);
        raiz.AddChild(yo);

        // objetivo (arriba al centro)
        var obj = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        obj.AddThemeStyleboxOverride("panel", Tema.Caja(new Color(Tema.Panel, 0.92f), 14, null, 0, 16));
        obj.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        obj.GrowHorizontal = Control.GrowDirection.Both;
        obj.Position = new Vector2(0, 18);
        var objV = new VBoxContainer();
        objV.AddChild(Tema.Etiqueta("Lo que tengo que hacer ahora", 12, Tema.SemiBold, Tema.Suave));
        _objetivo = Tema.Etiqueta("", 18, Tema.SemiBold);
        _objetivo.CustomMinimumSize = new Vector2(380, 0);
        _objetivo.HorizontalAlignment = HorizontalAlignment.Center;
        objV.AddChild(_objetivo);
        obj.AddChild(objV);
        raiz.AddChild(obj);
        obj.Resized += () => obj.OffsetLeft = -obj.Size.X / 2;

        // mira y lo que estoy apuntando
        _mira = new ColorRect { Color = new Color(1, 1, 1, 0.85f), Size = new Vector2(6, 6), MouseFilter = Control.MouseFilterEnum.Ignore };
        _mira.SetAnchorsPreset(Control.LayoutPreset.Center);
        _mira.OffsetLeft = -3; _mira.OffsetTop = -3; _mira.OffsetRight = 3; _mira.OffsetBottom = 3;
        raiz.AddChild(_mira);
        _usoCaja = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _usoCaja.AddThemeStyleboxOverride("panel", Tema.Caja(new Color(Tema.Tinta, 0.85f), 10, null, 0, 12));
        _usoCaja.SetAnchorsPreset(Control.LayoutPreset.Center);
        _usoCaja.GrowHorizontal = Control.GrowDirection.Both;
        _usoCaja.OffsetTop = 34;
        _uso = Tema.Etiqueta("", 17, Tema.SemiBold, Tema.CodigoTinta);
        _usoCaja.AddChild(_uso);
        _usoCaja.Resized += () => { _usoCaja.OffsetLeft = -_usoCaja.Size.X / 2; _usoCaja.OffsetRight = _usoCaja.Size.X / 2; };
        raiz.AddChild(_usoCaja);

        // flecha guía (abajo al centro)
        _flecha = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _flecha.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _flecha.OffsetTop = -150; _flecha.OffsetLeft = -120; _flecha.OffsetRight = 120;
        _flechaIcono = new Flecha { CustomMinimumSize = new Vector2(54, 54), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, PivotOffset = new Vector2(27, 27) };
        _flechaTxt = Tema.Etiqueta("", 15, Tema.SemiBold, Colors.White);
        _flechaTxt.HorizontalAlignment = HorizontalAlignment.Center;
        _flechaTxt.AddThemeColorOverride("font_outline_color", new Color(Tema.Tinta, 0.9f));
        _flechaTxt.AddThemeConstantOverride("outline_size", 6);
        _flecha.AddChild(_flechaIcono); _flecha.AddChild(_flechaTxt);
        raiz.AddChild(_flecha);

        // "Haz clic para entrar" + ayuda de controles + Ir directo
        _entrar = CrearEntrar();
        raiz.AddChild(_entrar);

        _fps = Tema.Etiqueta("", 13, Tema.Mono, Colors.White);
        _fps.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _fps.OffsetLeft = -140; _fps.OffsetTop = 8;
        _fps.AddThemeColorOverride("font_outline_color", Colors.Black);
        _fps.AddThemeConstantOverride("outline_size", 4);
        raiz.AddChild(_fps);

        // aviso flotante (por ejemplo, "Nuevo correo de Carla")
        _toast = new PanelContainer { Visible = false };
        _toast.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Panel, 12, Tema.Linea, 1, 16));
        _toast.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _toast.OffsetLeft = -380; _toast.OffsetTop = 18; _toast.OffsetRight = -20;
        var tv = new VBoxContainer();
        _toastTit = Tema.Etiqueta("", 16, Tema.SemiBold);
        _toastSub = Tema.Etiqueta("", 14, null, Tema.Suave);
        tv.AddChild(_toastTit); tv.AddChild(_toastSub);
        _toast.AddChild(tv);
        raiz.AddChild(_toast);

        // aviso de incidente (debajo del objetivo): se queda hasta que se resuelve
        _aviso = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _aviso.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _aviso.GrowHorizontal = Control.GrowDirection.Both;
        _aviso.OffsetTop = 122;
        var av = new VBoxContainer { CustomMinimumSize = new Vector2(560, 0) };
        _avisoTit = Tema.Etiqueta("", 19, Tema.Bold, Colors.White);
        _avisoTxt = Tema.Etiqueta("", 15, null, Colors.White);
        _avisoTxt.CustomMinimumSize = new Vector2(560, 0);
        av.AddChild(_avisoTit); av.AddChild(_avisoTxt);
        _aviso.AddChild(av);
        _aviso.Resized += () => { _aviso.OffsetLeft = -_aviso.Size.X / 2; _aviso.OffsetRight = _aviso.Size.X / 2; };
        raiz.AddChild(_aviso);

        _fundido = new ColorRect { Color = new Color(Tema.Tinta, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _fundido.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        raiz.AddChild(_fundido);
        _fundidoTexto = new CenterContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _fundidoTexto.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var fv = new VBoxContainer { CustomMinimumSize = new Vector2(720, 0) };
        fv.AddThemeConstantOverride("separation", 14);
        _fundidoTit = Tema.Etiqueta("", 34, Tema.Bold, Colors.White);
        _fundidoTit.HorizontalAlignment = HorizontalAlignment.Center;
        _fundidoTxt = Tema.Etiqueta("", 18, null, new Color(1, 1, 1, 0.9f));
        _fundidoTxt.HorizontalAlignment = HorizontalAlignment.Center;
        _fundidoTxt.CustomMinimumSize = new Vector2(720, 0);
        fv.AddChild(_fundidoTit); fv.AddChild(_fundidoTxt);
        _fundidoTexto.AddChild(fv);
        raiz.AddChild(_fundidoTexto);

        Juego.I.MarcadorCambio += PintarMarcador;
        PintarMarcador();
    }

    Control CrearEntrar()
    {
        var c = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        c.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var fondo = new ColorRect { Color = new Color(Tema.Tinta, 0.35f), MouseFilter = Control.MouseFilterEnum.Ignore };
        fondo.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        c.AddChild(fondo);
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Tema.Caja(new Color(Tema.Panel, 0.96f), 18, null, 0, 26));
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(560, 0) };
        v.AddThemeConstantOverride("separation", 12);
        var boton = Tema.Primario("Entrar a la oficina");
        boton.CustomMinimumSize = new Vector2(0, 54);
        boton.Pressed += () => EmitSignal(SignalName.Entrar);
        v.AddChild(boton);
        v.AddChild(Tema.Rico("[b]Ratón:[/b] mirar   ·   [b]W A S D[/b] o flechas: caminar   ·   [b]Shift:[/b] caminar rápido\n[b]E:[/b] hablar o usar   ·   [b]C:[/b] agacharte   ·   [b]Esc:[/b] pausa y opciones", 15));
        v.AddChild(Tema.Etiqueta("Si prefieres no caminar, ve directo:", 14, Tema.SemiBold, Tema.Suave));
        var fila = new HFlowContainer();
        fila.AddThemeConstantOverride("h_separation", 8);
        fila.AddThemeConstantOverride("v_separation", 8);
        foreach (var (k, t) in new[] { ("carla", "Con Carla"), ("diego", "Con Diego"), ("pc", "A mi computadora"), ("cafe", "A la cafetera"), ("servidor", "Al cuarto de servidores") })
        {
            var b = new Button { Text = t };
            b.AddThemeStyleboxOverride("normal", Tema.Caja(Tema.Panel, 10, Tema.Linea, 2, 12));
            var clave = k;
            b.Pressed += () => EmitSignal(SignalName.IrDirecto, clave);
            fila.AddChild(b);
        }
        v.AddChild(fila);
        p.AddChild(v);
        c.AddChild(p);
        return c;
    }

    public void PintarMarcador()
    {
        var e = Juego.I.E;
        var pts = e.Total();
        var i = Puntaje.CargoDe(pts);
        _nombre.Text = string.IsNullOrEmpty(Juego.I.NombreJugador) ? "Tú" : Juego.I.NombreJugador;
        _cargo.Text = Puntaje.Cargos[i].Nombre;
        if (i + 1 < Puntaje.Cargos.Length)
        {
            var sig = Puntaje.Cargos[i + 1];
            _puntos.Text = $"{pts} puntos · {sig.Desde - pts} para {sig.Nombre}";
            _barra.Value = (pts - Puntaje.Cargos[i].Desde) / (double)(sig.Desde - Puntaje.Cargos[i].Desde);
        }
        else { _puntos.Text = $"{pts} puntos"; _barra.Value = 1; }
    }

    public void Objetivo(string t) => _objetivo.Text = t;

    public void Apuntando(string clave)
    {
        _usoCaja.Visible = clave != "";
        _uso.Text = clave != "" && Conversaciones.Acciones.TryGetValue(clave, out var a) ? $"E  ·  {a}" : "";
        _mira.Color = clave != "" ? Tema.Acento : new Color(1, 1, 1, 0.85f);
    }

    public void MostrarEntrar(bool si) => _entrar.Visible = si;
    public bool EntrarVisible => _entrar.Visible;

    public void MostrarMira(bool si)
    {
        _mira.Visible = si;
        if (!si) _usoCaja.Visible = false;
    }

    /// <summary>Flecha que apunta al objetivo. angulo en radianes, 0 = adelante.</summary>
    public void Flecha(bool ver, float angulo = 0, string texto = "")
    {
        _flecha.Visible = ver;
        if (!ver) return;
        _flechaIcono.Rotation = angulo;
        _flechaTxt.Text = texto;
    }

    public void Fps(bool ver)
    {
        _fps.Visible = ver;
        if (ver) _fps.Text = $"{Engine.GetFramesPerSecond():0} FPS";
    }

    /// <summary>Oscurece la pantalla, hace algo y vuelve a aclarar.</summary>
    public async Task Fundido(Action enMedio, float seg = 0.38f)
    {
        if (Juego.I.Graficos.MenosMovimiento) seg = 0.05f;
        var tw = CreateTween();
        tw.TweenProperty(_fundido, "color:a", 1f, seg);
        await ToSignal(tw, Tween.SignalName.Finished);
        enMedio();
        var tw2 = CreateTween();
        tw2.TweenProperty(_fundido, "color:a", 0f, seg);
        await ToSignal(tw2, Tween.SignalName.Finished);
    }

    PanelContainer _aviso = null!;
    Label _avisoTit = null!, _avisoTxt = null!;
    CenterContainer _fundidoTexto = null!;
    Label _fundidoTit = null!, _fundidoTxt = null!;

    /// <summary>Aviso de incidente. tipo: alerta (ámbar), trabajo (azul), ok (verde), sismo (rojo).</summary>
    public void Aviso(string titulo, string texto, string tipo = "alerta")
    {
        var color = tipo switch
        {
            "ok" => Color.FromHtml("#1f8a4c"), "trabajo" => Color.FromHtml("#1b5e8c"), "sismo" => Color.FromHtml("#b3261e"), _ => Color.FromHtml("#a35d00"),
        };
        _aviso.AddThemeStyleboxOverride("panel", Tema.Caja(new Color(color, 0.95f), 14, null, 0, 16));
        _avisoTit.Text = titulo;
        _avisoTxt.Text = texto;
        _aviso.Visible = true;
    }

    public void QuitarAviso() => _aviso.Visible = false;
    public bool AvisoVisible => _aviso.Visible;
    public string AvisoTitulo => _aviso.Visible ? _avisoTit.Text : "";

    /// <summary>Pantalla oscura con un texto (por ejemplo, el punto de reunión después del sismo).</summary>
    public async Task FundidoConTexto(string titulo, string texto, float segundos, Action enMedio)
    {
        var tw = CreateTween();
        tw.TweenProperty(_fundido, "color:a", 1f, 0.5f);
        await ToSignal(tw, Tween.SignalName.Finished);
        _fundidoTit.Text = titulo;
        _fundidoTxt.Text = texto;
        _fundidoTexto.Visible = true;
        enMedio();
        await ToSignal(GetTree().CreateTimer(segundos), SceneTreeTimer.SignalName.Timeout);
        _fundidoTexto.Visible = false;
        var tw2 = CreateTween();
        tw2.TweenProperty(_fundido, "color:a", 0f, 0.5f);
        await ToSignal(tw2, Tween.SignalName.Finished);
    }

    public async void Notificar(string titulo, string sub)
    {
        _toastTit.Text = titulo;
        _toastSub.Text = sub;
        _toast.Visible = true;
        await ToSignal(GetTree().CreateTimer(6), SceneTreeTimer.SignalName.Timeout);
        _toast.Visible = false;
    }
}

/// <summary>Flecha dibujada (sin imágenes externas).</summary>
public partial class Flecha : Control
{
    public override void _Draw()
    {
        var c = Size / 2;
        var pts = new[] { c + new Vector2(0, -24), c + new Vector2(18, 10), c + new Vector2(0, 2), c + new Vector2(-18, 10) };
        DrawColoredPolygon(pts, Tema.Acento);
        DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[0] }, Colors.White, 3, true);
    }
}
