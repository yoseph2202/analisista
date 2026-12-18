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
        Layer = 5;
        var raiz = new Control { Theme = Tema.Base(), MouseFilter = Control.MouseFilterEnum.Ignore };
        raiz.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(raiz);

        // Todo el HUD vive dentro de márgenes seguros y se reorganiza cuando cambia el tamaño de la
        // ventana o la escala de la interfaz (ver Acomodar). Los textos de una línea no hacen salto de
        // línea; los largos van en columnas de ancho fijo, así nunca se aplastan.
        _capa = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _capa.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach (var lado in new[] { "left", "right", "top", "bottom" }) _capa.AddThemeConstantOverride("margin_" + lado, Margen);
        raiz.AddChild(_capa);
        var area = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _capa.AddChild(area);

        // columna izquierda: tarjeta del jugador y, debajo, las notificaciones
        _izq = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _izq.AddThemeConstantOverride("separation", 12);
        _izq.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        area.AddChild(_izq);
        var yo = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Name = "Tarjeta" };
        yo.AddThemeStyleboxOverride("panel", Tema.Caja(new Color(Tema.Tinta, 0.82f), 14, null, 0, 14));
        var yoV = new VBoxContainer();
        yoV.AddThemeConstantOverride("separation", 3);
        _nombre = Tema.Etiqueta("", 19, Tema.Bold, Tema.CodigoTinta);
        _nombre.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _cargo = Tema.Etiqueta("", 14, Tema.SemiBold, Tema.Acento);
        _barra = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8), MaxValue = 1 };
        _barra.AddThemeStyleboxOverride("background", Tema.Caja(new Color(1, 1, 1, 0.18f), 4, null, 0, 0));
        _barra.AddThemeStyleboxOverride("fill", Tema.Caja(Tema.Acento, 4, null, 0, 0));
        _puntos = Tema.Etiqueta("", 13, null, new Color(Tema.CodigoTinta, 0.85f));
        yoV.AddChild(_nombre); yoV.AddChild(_cargo); yoV.AddChild(_barra); yoV.AddChild(_puntos);
        yo.AddChild(yoV);
        _izq.AddChild(yo);

        _toast = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, Name = "Notificacion" };
        _toast.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Panel, 12, Tema.Linea, 1, 16));
        var tv = new VBoxContainer();
        _toastTit = Tema.Parrafo("", 16, Tema.SemiBold);
        _toastSub = Tema.Parrafo("", 14, null, Tema.Suave);
        tv.AddChild(_toastTit); tv.AddChild(_toastSub);
        _toast.AddChild(tv);
        _izq.AddChild(_toast);

        // columna central de arriba: objetivo y, debajo, el aviso del incidente (nunca se tapan)
        _centro = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _centro.AddThemeConstantOverride("separation", 10);
        _centro.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _centro.GrowHorizontal = Control.GrowDirection.Both;
        area.AddChild(_centro);
        var obj = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Name = "Objetivo" };
        obj.AddThemeStyleboxOverride("panel", Tema.Caja(new Color(Tema.Panel, 0.94f), 14, null, 0, 16));
        var objV = new VBoxContainer();
        var objTit = Tema.Etiqueta("Lo que tengo que hacer ahora", 12, Tema.SemiBold, Tema.Suave);
        objTit.HorizontalAlignment = HorizontalAlignment.Center;
        objV.AddChild(objTit);
        _objetivo = Tema.Parrafo("", 18, Tema.SemiBold);
        _objetivo.HorizontalAlignment = HorizontalAlignment.Center;
        objV.AddChild(_objetivo);
        obj.AddChild(objV);
        _centro.AddChild(obj);

        _aviso = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, Name = "Aviso" };
        var av = new VBoxContainer();
        _avisoTit = Tema.Parrafo("", 19, Tema.Bold, Colors.White);
        _avisoTxt = Tema.Parrafo("", 15, null, Colors.White);
        av.AddChild(_avisoTit); av.AddChild(_avisoTxt);
        _aviso.AddChild(av);
        _centro.AddChild(_aviso);

        // mira en el centro exacto
        _mira = new ColorRect { Color = new Color(1, 1, 1, 0.85f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _mira.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _mira.OffsetLeft = -3; _mira.OffsetTop = -3; _mira.OffsetRight = 3; _mira.OffsetBottom = 3;
        raiz.AddChild(_mira);

        // lo que estoy apuntando: [E] Hablar con Carla, debajo de la mira y centrado
        _usoCaja = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, Name = "Interaccion" };
        _usoCaja.AddThemeStyleboxOverride("panel", Tema.Caja(new Color(Tema.Tinta, 0.86f), 12, null, 0, 10));
        _usoCaja.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _usoCaja.GrowHorizontal = Control.GrowDirection.Both;
        _usoCaja.GrowVertical = Control.GrowDirection.End;
        _usoCaja.OffsetTop = 40; _usoCaja.OffsetBottom = 40;
        var usoFila = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        usoFila.AddThemeConstantOverride("separation", 12);
        _tecla = TeclaVisual("E");
        usoFila.AddChild(_tecla);
        _uso = Tema.Etiqueta("", 17, Tema.SemiBold, Tema.CodigoTinta);
        _uso.VerticalAlignment = VerticalAlignment.Center;
        _uso.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        usoFila.AddChild(_uso);
        _usoCaja.AddChild(usoFila);
        raiz.AddChild(_usoCaja);

        // flecha guía (abajo al centro)
        _flecha = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false, Name = "Flecha" };
        _flecha.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        _flecha.GrowHorizontal = Control.GrowDirection.Both;
        _flecha.GrowVertical = Control.GrowDirection.Begin;
        _flecha.OffsetBottom = -Margen - 8; _flecha.OffsetTop = -Margen - 8;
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
        _fps.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _fps.GrowHorizontal = Control.GrowDirection.Begin;
        _fps.OffsetRight = -8; _fps.OffsetTop = 6;
        _fps.AddThemeColorOverride("font_outline_color", Colors.Black);
        _fps.AddThemeConstantOverride("outline_size", 4);
        raiz.AddChild(_fps);

        _fundido = new ColorRect { Color = new Color(Tema.Tinta, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _fundido.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        raiz.AddChild(_fundido);
        _fundidoTexto = new CenterContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _fundidoTexto.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var fv = new VBoxContainer { CustomMinimumSize = new Vector2(_anchoFundido, 0) };
        _fundidoCol = fv;
        fv.AddThemeConstantOverride("separation", 14);
        _fundidoTit = Tema.Parrafo("", 34, Tema.Bold, Colors.White);
        _fundidoTit.HorizontalAlignment = HorizontalAlignment.Center;
        _fundidoTxt = Tema.Parrafo("", 18, null, new Color(1, 1, 1, 0.9f));
        _fundidoTxt.HorizontalAlignment = HorizontalAlignment.Center;
        fv.AddChild(_fundidoTit); fv.AddChild(_fundidoTxt);
        _fundidoTexto.AddChild(fv);
        raiz.AddChild(_fundidoTexto);

        Juego.I.MarcadorCambio += PintarMarcador;
        PintarMarcador();
        GetViewport().SizeChanged += Acomodar;
        Acomodar();
    }

    const int Margen = 18;
    MarginContainer _capa = null!;
    VBoxContainer _izq = null!, _centro = null!, _fundidoCol = null!, _entrarCol = null!;
    PanelContainer _tecla = null!;
    float _anchoFundido = 720;
    public const float AnchoTarjeta = 290;

    /// <summary>Tecla dibujada como una tecla real ("E"), separada del texto de la acción.</summary>
    public static PanelContainer TeclaVisual(string tecla)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        var st = Tema.Caja(Tema.CodigoTinta, 7, Colors.White, 0, 0);
        st.ContentMarginLeft = st.ContentMarginRight = 10; st.ContentMarginTop = 3; st.ContentMarginBottom = 5;
        st.BorderWidthBottom = 3; st.BorderColor = new Color(0.55f, 0.66f, 0.72f);
        p.AddThemeStyleboxOverride("panel", st);
        var l = Tema.Etiqueta(tecla, 16, Tema.Bold, Tema.Tinta);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.CustomMinimumSize = new Vector2(16, 0);
        p.AddChild(l);
        return p;
    }

    /// <summary>
    /// Reparte el espacio según el tamaño visible (que ya incluye la escala de la interfaz):
    /// columna izquierda fija, columna central tan ancha como quepa sin tocarla, textos largos con
    /// ancho de columna. Se llama al abrir y cada vez que cambia la ventana o la escala.
    /// </summary>
    public void Acomodar()
    {
        var vista = GetViewport().GetVisibleRect().Size;
        _izq.CustomMinimumSize = new Vector2(AnchoTarjeta, 0);
        _izq.Size = new Vector2(AnchoTarjeta, 0);
        // la columna central queda centrada y no puede invadir la columna izquierda (ni su reflejo a la derecha)
        var libre = vista.X - 2 * (Margen + AnchoTarjeta + 16);
        var ancho = Mathf.Clamp(libre, 300, 640);
        _centro.CustomMinimumSize = new Vector2(ancho, 0);
        _centro.OffsetLeft = -ancho / 2; _centro.OffsetRight = ancho / 2;
        _anchoFundido = Mathf.Min(720, vista.X - 2 * Margen - 40);
        if (_fundidoCol is not null) _fundidoCol.CustomMinimumSize = new Vector2(_anchoFundido, 0);
        if (_entrarCol is not null) _entrarCol.CustomMinimumSize = new Vector2(Mathf.Min(600, vista.X - 2 * Margen - 60), 0);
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
        _entrarCol = v;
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
        foreach (var (k, t) in new[] { ("carla", "Con Carla"), ("diego", "Con Diego"), ("pc", "A mi computadora"), ("cafe", "A la cafetera"), ("servidor", "Al cuarto de servidores"), ("soporte", "A Soporte técnico"), ("redes", "A Servidores y redes"), ("pasillo4", "Al piso 4") })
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
    public string ObjetivoTexto => _objetivo.Text;

    public void Apuntando(string clave)
    {
        _usoCaja.Visible = clave != "";
        _uso.Text = clave != "" && Conversaciones.Acciones.TryGetValue(clave, out var a) ? a : "";
        _usoCaja.Visible = _uso.Text != "";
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
