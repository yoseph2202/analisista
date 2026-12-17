using System;
using Analisista.Core;
using Analisista.Game;
using Godot;

namespace Analisista.UI;

/// <summary>Pausa (Esc): continuar, ir directo, opciones de gráficos/controles/sonido, glosario, importar progreso y salir.</summary>
public partial class MenuPausa : CanvasLayer
{
    [Signal] public delegate void ContinuarEventHandler();
    [Signal] public delegate void IrDirectoEventHandler(string lugar);
    [Signal] public delegate void MiPersonajeEventHandler();
    [Signal] public delegate void AjustesCambiaronEventHandler();

    Control _principal = null!, _opciones = null!, _glosario = null!;
    Label _estadoImport = null!;
    FileDialog _archivo = null!;

    public override void _Ready()
    {
        Layer = 15;
        Visible = false;
        ProcessMode = ProcessModeEnum.Always;
        var raiz = new Control { Theme = Tema.Base() };
        raiz.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(raiz);
        var velo = new ColorRect { Color = new Color(Tema.Tinta, 0.55f) };
        velo.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        raiz.AddChild(velo);
        var centro = new CenterContainer();
        centro.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        raiz.AddChild(centro);
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Panel, 22, null, 0, 28));
        centro.AddChild(p);
        // el contenido se desplaza si no cabe en pantallas bajas o con la interfaz grande
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        p.AddChild(_scroll);
        _pilas = new VBoxContainer { CustomMinimumSize = new Vector2(640, 0), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _scroll.AddChild(_pilas);
        var pilas = _pilas;
        pilas.MinimumSizeChanged += Acomodar;
        GetViewport().SizeChanged += Acomodar;
        _principal = Principal();
        _opciones = Opciones();
        _glosario = Glosario();
        pilas.AddChild(_principal); pilas.AddChild(_opciones); pilas.AddChild(_glosario);

        _archivo = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile, Access = FileDialog.AccessEnum.Filesystem, Title = "Elige el archivo de progreso (.json)",
            Filters = new[] { "*.json ; Progreso de Analisista" }, UseNativeDialog = true, Size = new Vector2I(900, 600),
        };
        _archivo.FileSelected += ruta =>
        {
            var error = Juego.I.Importar(ruta);
            _estadoImport.Text = error is null ? "¡Listo! Progreso importado." : "No pude leer ese archivo: " + error;
        };
        AddChild(_archivo);
    }

    Control Principal()
    {
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        v.AddChild(Tema.Etiqueta("Pausa", 32, Tema.Bold));
        var seguir = Tema.Primario("Continuar");
        seguir.CustomMinimumSize = new Vector2(0, 50);
        seguir.Pressed += () => EmitSignal(SignalName.Continuar);
        v.AddChild(seguir);
        v.AddChild(Tema.Etiqueta("Ir directo", 15, Tema.SemiBold, Tema.Suave));
        var fila = new HFlowContainer();
        fila.AddThemeConstantOverride("h_separation", 8);
        fila.AddThemeConstantOverride("v_separation", 8);
        foreach (var (k, t) in new[] { ("carla", "Con Carla"), ("diego", "Con Diego"), ("pc", "A mi computadora"), ("cafe", "A la cafetera"), ("servidor", "Cuarto de servidores"), ("soporte", "Soporte técnico"), ("redes", "Servidores y redes"), ("recepcion", "Recepción"), ("almacen_equipos", "Almacén de equipos"), ("desarrollo", "Desarrollo (piso 4)"), ("ciberseguridad", "Ciberseguridad (piso 4)"), ("gerencia", "Gerencia (piso 4)"), ("reuniones", "Sala de reuniones (piso 4)"), ("salida", "A la salida") })
        {
            var b = new Button { Text = t };
            var clave = k;
            b.Pressed += () => EmitSignal(SignalName.IrDirecto, clave);
            fila.AddChild(b);
        }
        v.AddChild(fila);
        v.AddChild(new HSeparator());
        var opciones = new HFlowContainer();
        opciones.AddThemeConstantOverride("h_separation", 8);
        opciones.AddThemeConstantOverride("v_separation", 8);
        var bOpc = new Button { Text = "Opciones" };
        bOpc.Pressed += () => Ver(_opciones);
        var bPer = new Button { Text = "Mi personaje" };
        bPer.Pressed += () => EmitSignal(SignalName.MiPersonaje);
        var bGlo = new Button { Text = "Glosario" };
        bGlo.Pressed += () => Ver(_glosario);
        var bImp = new Button { Text = "Importar progreso del juego web", TooltipText = "Trae tus puntos y casos de la versión HTML (archivo .json)" };
        bImp.Pressed += () => _archivo.PopupCentered();
        var bSalir = new Button { Text = "Salir del juego" };
        bSalir.Pressed += () => { Juego.I.Guardar(); GetTree().Quit(); };
        foreach (var b in new[] { bOpc, bPer, bGlo, bImp, bSalir }) opciones.AddChild(b);
        v.AddChild(opciones);
        _estadoImport = Tema.Parrafo("Tu progreso se guarda solo, cada vez que avanzas.", 14, null, Tema.Suave);
        v.AddChild(_estadoImport);
        return v;
    }

    Control Opciones()
    {
        var g = Juego.I.Graficos;
        var v = new VBoxContainer { Visible = false };
        v.AddThemeConstantOverride("separation", 10);
        v.AddChild(Tema.Etiqueta("Opciones", 30, Tema.Bold));
        var grilla = new GridContainer { Columns = 2 };
        grilla.AddThemeConstantOverride("h_separation", 18);
        grilla.AddThemeConstantOverride("v_separation", 8);
        v.AddChild(grilla);

        void Fila(string texto, Control c) { grilla.AddChild(Tema.Etiqueta(texto, 16)); c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; grilla.AddChild(c); }
        void Cambio() { g.Guardar(); EmitSignal(SignalName.AjustesCambiaron); }

        var calidad = new OptionButton();
        foreach (var n in Graficos.NombresCalidad) calidad.AddItem(n);
        calidad.Selected = (int)g.Nivel;
        calidad.ItemSelected += i => { g.Nivel = (Graficos.Calidad)(int)i; Cambio(); };
        Fila("Calidad gráfica", calidad);

        var fps = new OptionButton();
        foreach (var f in Graficos.OpcionesFps) fps.AddItem(f == 0 ? "Sin límite" : $"{f} FPS");
        fps.Selected = Math.Max(0, Array.IndexOf(Graficos.OpcionesFps, g.MaxFps));
        fps.ItemSelected += i => { g.MaxFps = Graficos.OpcionesFps[i]; Cambio(); };
        Fila("Límite de cuadros", fps);

        Fila("Tamaño de la interfaz", Deslizador(0.8, 1.5, 0.05, g.EscalaUi, x => { g.EscalaUi = (float)x; Cambio(); }, x => $"{x * 100:0} %"));
        Fila("Escala de resolución", Deslizador(0.5, 1, 0.05, g.EscalaRender, x => { g.EscalaRender = (float)x; Cambio(); }, x => $"{x * 100:0} %"));
        Fila("Campo de visión", Deslizador(60, 95, 1, g.Fov, x => { g.Fov = (float)x; Cambio(); }, x => $"{x:0}°"));
        Fila("Sensibilidad del ratón", Deslizador(0.3, 2.5, 0.05, g.Sensibilidad, x => { g.Sensibilidad = (float)x; Cambio(); }, x => $"{x:0.00}"));
        Fila("Volumen", Deslizador(0, 1, 0.05, g.Volumen, x => { g.Volumen = (float)x; Cambio(); }, x => $"{x * 100:0} %"));
        Fila("Sincronía vertical (VSync)", Casilla(g.VSync, b => { g.VSync = b; Cambio(); }));
        Fila("Pantalla completa", Casilla(g.PantallaCompleta, b => { g.PantallaCompleta = b; Cambio(); }));
        Fila("Invertir eje vertical", Casilla(g.InvertirY, b => { g.InvertirY = b; Cambio(); }));
        Fila("Balanceo al caminar", Casilla(g.Balanceo, b => { g.Balanceo = b; Cambio(); }));
        Fila("Menos movimiento", Casilla(g.MenosMovimiento, b => { g.MenosMovimiento = b; Cambio(); }));
        Fila("Mostrar FPS", Casilla(g.MostrarFps, b => { g.MostrarFps = b; Cambio(); }));
        v.AddChild(Tema.Parrafo("Si tu computadora tiene dos tarjetas gráficas, en Windows ve a Configuración › Sistema › Pantalla › Gráficos y elige «Alto rendimiento» para Analisista.", 13, null, Tema.Suave));
        var volver = Tema.Primario("Volver");
        volver.Pressed += () => Ver(_principal);
        v.AddChild(volver);
        return v;
    }

    static Control Deslizador(double min, double max, double paso, double valor, Action<double> cambio, Func<double, string> fmt)
    {
        var h = new HBoxContainer();
        var s = new HSlider { MinValue = min, MaxValue = max, Step = paso, Value = valor, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        var l = Tema.Etiqueta(fmt(valor), 15, Tema.Mono);
        l.CustomMinimumSize = new Vector2(70, 0);
        s.ValueChanged += x => { l.Text = fmt(x); cambio(x); };
        h.AddChild(s); h.AddChild(l);
        return h;
    }

    static Control Casilla(bool valor, Action<bool> cambio)
    {
        var c = new CheckBox { ButtonPressed = valor, Text = valor ? "Sí" : "No" };
        c.Toggled += b => { c.Text = b ? "Sí" : "No"; cambio(b); };
        return c;
    }

    Control Glosario()
    {
        var v = new VBoxContainer { Visible = false };
        v.AddThemeConstantOverride("separation", 10);
        v.AddChild(Tema.Etiqueta("Glosario", 30, Tema.Bold));
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 460), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var lista = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (var (t, d) in Dato.Glosario)
            lista.AddChild(Tema.Rico($"[b]{Bb.Esc(t)}[/b]\n{Escritorio.ConCodigoBonito(Dato.FmtCode(d))}\n", 16));
        scroll.AddChild(lista);
        v.AddChild(scroll);
        var volver = Tema.Primario("Volver");
        volver.Pressed += () => Ver(_principal);
        v.AddChild(volver);
        return v;
    }

    ScrollContainer _scroll = null!;
    VBoxContainer _pilas = null!;

    void Acomodar() => Callable.From(() =>
    {
        var vista = GetViewport().GetVisibleRect().Size;
        var ancho = Mathf.Min(640, vista.X - 120);
        _pilas.CustomMinimumSize = new Vector2(ancho, 0);
        var alto = Mathf.Min(_pilas.GetCombinedMinimumSize().Y, vista.Y - 110);
        _scroll.CustomMinimumSize = new Vector2(ancho + 14, alto);
    }).CallDeferred();

    void Ver(Control c)
    {
        _principal.Visible = c == _principal;
        _opciones.Visible = c == _opciones;
        _glosario.Visible = c == _glosario;
        Acomodar();
    }

    public void Abrir()
    {
        Ver(_principal);
        Visible = true;
    }

    public void Cerrar() => Visible = false;
    /// <summary>Para pruebas de interfaz.</summary>
    public void VerOpciones() { Visible = true; Ver(_opciones); }
    public void VerGlosario() { Visible = true; Ver(_glosario); }
}
