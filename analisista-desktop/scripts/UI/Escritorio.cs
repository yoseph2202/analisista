using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Analisista.Core;
using Analisista.Game;
using Godot;

namespace Analisista.UI;

/// <summary>
/// La computadora del jugador: un escritorio propio con ventanas (Dato, editor de Python, correo,
/// visor de datos, glosario), barra de tareas y reloj. Todo es interfaz nativa de Godot (sin navegador).
/// Las reglas (lecciones, pistas, puntos, revisión) son las del juego HTML, en scripts/Core.
/// </summary>
public partial class Escritorio : CanvasLayer
{
    [Signal] public delegate void VolverOficinaEventHandler();
    [Signal] public delegate void MiPersonajeEventHandler();

    Control _raiz = null!, _area = null!;
    readonly Dictionary<string, Ventana> _v = new();
    readonly Dictionary<string, Button> _tareas = new();
    // chat
    VBoxContainer _feed = null!;
    ScrollContainer _feedScroll = null!;
    Button _btnExplica = null!, _btnQueHago = null!, _btnPista = null!;
    Label _pistaInfo = null!;
    LineEdit _chatIn = null!;
    readonly Label[] _pasos = new Label[3];
    // editor
    CodeEdit _codigo = null!;
    MenuButton _btnFragmentos = null!;
    Button _btnEjecutar = null!, _btnRevisar = null!, _btnDetener = null!;
    OptionButton _repaso = null!;
    HBoxContainer _repasoBox = null!;
    PanelContainer _aviso = null!;
    RichTextLabel _avisoTxt = null!;
    VBoxContainer _salida = null!;
    Label _salidaVacia = null!, _estadoLinea = null!, _estadoPy = null!, _trayPy = null!, _trayRed = null!, _trayYo = null!, _reloj = null!, _titEditor = null!;
    // correo y datos
    Label _tTitulo = null!, _tCliente = null!, _tDatos = null!, _tFuente = null!, _tNum = null!;
    RichTextLabel _tTexto = null!;
    Button _adjunto = null!;
    VBoxContainer _datosCont = null!;
    Label _datosTit = null!;
    // diálogos propios
    Control _exito = null!, _arranque = null!;
    Label _exitoMsg = null!, _exitoAsc = null!, _arrNombre = null!;
    VBoxContainer _exitoFilas = null!;
    Avatar _arrAvatar = null!;
    PanelContainer _toast = null!;
    Label _toastTit = null!, _toastSub = null!;
    PopupMenu _menuInicio = null!;
    CpuParticles2D _confeti = null!;

    Caso C => Juego.I.CasoActual;
    EstadoCaso S => Juego.I.E.Est(C.Id);
    bool _confirmarPista;
    int _versionChat;
    double _guardarEn = -1;
    ErrorPython? _ultimoError;
    readonly Queue<(string bb, string tipo)> _colaChat = new();
    bool _escribiendo;

    public bool Abierto => Visible;

    public override void _Ready()
    {
        Layer = 10;
        Visible = false;
        _raiz = new Control { Theme = Tema.Base() };
        _raiz.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_raiz);
        var fondo = new FondoEscritorio();
        fondo.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _raiz.AddChild(fondo);
        Iconos();
        _area = new Control();
        _area.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _area.OffsetLeft = 124; _area.OffsetRight = -14; _area.OffsetTop = 14; _area.OffsetBottom = -62;
        _raiz.AddChild(_area);
        CrearChat();
        CrearEditor();
        CrearCorreo();
        CrearDatos();
        CrearGlosario();
        CrearHelpDesk();
        CrearCarrera();
        BarraTareas();
        Dialogos();
        _area.Resized += Acomodar;
        Juego.I.Python.EstadoCambio += PintarPython;
        Juego.I.MarcadorCambio += PintarTray;
    }

    // ---------- estructura ----------

    void Iconos()
    {
        var v = new VBoxContainer { Position = new Vector2(14, 14) };
        v.AddThemeConstantOverride("separation", 8);
        foreach (var (k, t, c) in new[] { ("correo", "Correo", "#ff2e7e"), ("datos", "Datos del caso", "#0f7b4f"), ("glosario", "Glosario", "#ffb44d"), ("helpdesk", "Help Desk", "#c4622d"), ("carrera", "Mi carrera", "#7a5cff"), ("oficina", "Volver a la oficina", "#3d5a80") })
        {
            var b = new Button { Text = t, CustomMinimumSize = new Vector2(96, 0), IconAlignment = HorizontalAlignment.Center, VerticalIconAlignment = VerticalAlignment.Top, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            b.Icon = Icono(c);
            b.AddThemeStyleboxOverride("normal", Tema.Caja(new Color(0, 0, 0, 0), 8, null, 0, 6));
            b.AddThemeStyleboxOverride("hover", Tema.Caja(new Color(1, 1, 1, 0.12f), 8, new Color(1, 1, 1, 0.25f), 1, 6));
            b.AddThemeStyleboxOverride("pressed", Tema.Caja(new Color(1, 1, 1, 0.2f), 8, null, 0, 6));
            foreach (var n in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) b.AddThemeColorOverride(n, Colors.White);
            b.AddThemeFontSizeOverride("font_size", 13);
            b.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.5f));
            b.AddThemeConstantOverride("outline_size", 3);
            var clave = k;
            b.Pressed += () => { if (clave == "oficina") EmitSignal(SignalName.VolverOficina); else Abrir(clave); };
            v.AddChild(b);
        }
        _raiz.AddChild(v);
    }

    static ImageTexture Icono(string color)
    {
        var img = Image.CreateEmpty(40, 40, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        var c = Color.FromHtml(color);
        for (var y = 0; y < 40; y++)
            for (var x = 0; x < 40; x++)
            {
                var dx = Math.Max(0, Math.Max(9 - x, x - 30)); var dy = Math.Max(0, Math.Max(9 - y, y - 30));
                if (dx * dx + dy * dy <= 81) img.SetPixel(x, y, c);
            }
        img.FillRect(new Rect2I(11, 14, 18, 3), new Color(1, 1, 1, 0.9f));
        img.FillRect(new Rect2I(11, 20, 18, 3), new Color(1, 1, 1, 0.9f));
        img.FillRect(new Rect2I(11, 26, 12, 3), new Color(1, 1, 1, 0.9f));
        return ImageTexture.CreateFromImage(img);
    }

    Ventana NuevaVentana(string clave, string titulo, string color, bool flotante)
    {
        var w = new Ventana(titulo, Color.FromHtml(color), flotante);
        w.Cerrar += () => { w.Visible = false; PintarTareas(); };
        w.Minimizar += () => { w.Visible = false; PintarTareas(); };
        w.AlFrente += () => _area.MoveChild(w, -1);
        _area.AddChild(w);
        _v[clave] = w;
        return w;
    }

    void Acomodar()
    {
        var s = _area.Size;
        var izq = Mathf.Clamp(s.X * 0.36f, 340, 560);
        _anchoChat = izq;
        AjustarBurbujas();
        Fijar(_v["chat"], new Rect2(0, 0, izq, s.Y));
        Fijar(_v["editor"], new Rect2(izq + 14, 0, s.X - izq - 14, s.Y));
        // las ventanas flotantes (correo, datos, glosario) siempre caben dentro del escritorio
        foreach (var (k, w) in _v)
        {
            if (k is "chat" or "editor" || w.Maximizada) continue;
            var tam = new Vector2(Mathf.Min(w.Size.X, s.X - 20), Mathf.Min(w.Size.Y, s.Y - 20));
            w.Size = tam;
            w.Position = new Vector2(Mathf.Clamp(w.Position.X, 10, Mathf.Max(10, s.X - tam.X - 10)), Mathf.Clamp(w.Position.Y, 10, Mathf.Max(10, s.Y - tam.Y - 10)));
        }
    }

    static void Fijar(Ventana w, Rect2 r)
    {
        if (w.Maximizada) return;
        w.Position = r.Position;
        w.Size = r.Size;
    }

    /// <summary>Para pruebas de interfaz.</summary>
    public void AbrirApp(string app) => Abrir(app);
    /// <summary>Para pruebas: si el visor de datos muestra el resumen de columnas y si el editor sugiere.</summary>
    public bool VePerfilDeColumnas => _datosCont.FindChild("PerfilColumnas", false, false) is not null;
    public bool EditorSugiere => _codigo.CodeCompletionEnabled;
    public bool VeFragmentos => _btnFragmentos.Visible;

    static string MasAncho(Control c, int prof)
    {
        Control? max = null;
        foreach (var h in c.GetChildren().OfType<Control>().Where(x => x.Visible))
            if (max is null || h.GetCombinedMinimumSize().X > max.GetCombinedMinimumSize().X) max = h;
        var yo = $"{c.GetType().Name}({c.GetCombinedMinimumSize().X:0})";
        return max is null || prof > 12 ? yo : yo + " > " + MasAncho(max, prof + 1);
    }

    /// <summary>Para pruebas: problemas de acomodo de las ventanas (se tapan las fijas o alguna se sale).</summary>
    public IEnumerable<string> ProblemasDeVentanas()
    {
        var area = new Rect2(Vector2.Zero, _area.Size);
        foreach (var (k, w) in _v)
            if (w.Visible && !area.Grow(1).Encloses(w.GetRect())) yield return $"la ventana {k} se sale del escritorio ({w.GetRect()} en {area.Size})";
        if (_v["chat"].Visible && _v["editor"].Visible && !_v["chat"].Maximizada && !_v["editor"].Maximizada && _v["chat"].GetRect().Intersects(_v["editor"].GetRect()))
        {
            var culpable = MasAncho(_v["chat"], 0);
            yield return $"el chat ({_v["chat"].Size.X:0}px) tapa al editor; lo ensancha {culpable}";
        }
    }

    void Abrir(string app)
    {
        var w = _v[app];
        w.Visible = true;
        _area.MoveChild(w, -1);
        Acomodar();
        if (app == "datos") CargarDatos();
        if (app == "correo") _tareas["correo"].Text = "Correo";
        if (app == "helpdesk") HD.Pintar();
        if (app == "carrera") Carrera.Pintar();
        PintarTareas();
    }

    void PintarTareas()
    {
        foreach (var (k, b) in _tareas)
            b.AddThemeStyleboxOverride("normal", Tema.Caja(_v[k].Visible ? new Color(1, 1, 1, 0.18f) : new Color(0, 0, 0, 0), 6, null, 0, 10));
    }

    // ---------- Dato (chat) ----------

    void CrearChat()
    {
        var w = NuevaVentana("chat", "Dato · tu asistente", "#1b7a9a", false);
        var v = w.Cuerpo;
        var cab = new HBoxContainer();
        cab.AddThemeConstantOverride("separation", 10);
        cab.AddChild(new DatoRobot { CustomMinimumSize = new Vector2(44, 44) });
        var cv = new VBoxContainer();
        cv.AddChild(Tema.Etiqueta("Dato", 18, Tema.Bold));
        cv.AddChild(Tema.Etiqueta("● En línea · tu asistente", 13, null, Tema.Ok));
        cab.AddChild(cv);
        v.AddChild(Margen(cab, 12, 10));
        var pasos = new HFlowContainer();   // si la ventana es angosta, los pasos bajan a otra línea
        pasos.AddThemeConstantOverride("h_separation", 6);
        pasos.AddThemeConstantOverride("v_separation", 6);
        string[] nombres = { "Entender la misión", "Completar el código", "Revisar" };
        for (var i = 0; i < 3; i++)
        {
            _pasos[i] = Tema.Etiqueta($"{i + 1}. {nombres[i]}", 13, Tema.SemiBold);
            _pasos[i].AutowrapMode = TextServer.AutowrapMode.Off;
            var p = new PanelContainer();
            p.AddChild(_pasos[i]);
            pasos.AddChild(p);
        }
        v.AddChild(Margen(pasos, 12, 4));
        _feedScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _feedScroll.AddThemeStyleboxOverride("panel", Tema.Caja(new Color("#f4fafc"), 0, null, 0, 12));
        _feed = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _feed.AddThemeConstantOverride("separation", 10);
        _feedScroll.AddChild(_feed);
        v.AddChild(_feedScroll);
        var chips = new HFlowContainer();
        chips.AddThemeConstantOverride("h_separation", 8);
        chips.AddThemeConstantOverride("v_separation", 6);
        _btnExplica = Chip("Explícame", true);
        _btnQueHago = Chip("¿Qué hago ahora?");
        _btnPista = Chip("Pedir pista");
        _btnExplica.Pressed += Explicar;
        _btnQueHago.Pressed += () => { YoDigo("¿Qué hago ahora?"); Burbuja(Dato.SiguientePaso(C, S, _codigo.Text), "ojo"); };
        _btnPista.Pressed += () => PedirPista(true);
        chips.AddChild(_btnExplica); chips.AddChild(_btnQueHago); chips.AddChild(_btnPista);
        v.AddChild(Margen(chips, 12, 8));
        var entrada = new HBoxContainer();
        _chatIn = new LineEdit { PlaceholderText = "Escríbele a Dato… por ejemplo: ¿qué es un DataFrame?", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var enviar = new Button { Text = "Enviar" };
        _chatIn.TextSubmitted += _ => Enviar();
        enviar.Pressed += Enviar;
        entrada.AddChild(_chatIn); entrada.AddChild(enviar);
        v.AddChild(Margen(entrada, 12, 2));
        _pistaInfo = Tema.Parrafo("", 13, null, Tema.Suave);
        v.AddChild(Margen(_pistaInfo, 12, 6));
    }

    static Button Chip(string t, bool primario = false)
    {
        var b = primario ? Tema.Primario(t) : new Button { Text = t };
        b.AddThemeFontSizeOverride("font_size", 14);
        if (!primario) b.AddThemeStyleboxOverride("normal", Tema.Caja(Tema.Panel, 18, Tema.Linea, 2, 12));
        return b;
    }

    static MarginContainer Margen(Control c, int h, int v)
    {
        var m = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        m.AddThemeConstantOverride("margin_left", h); m.AddThemeConstantOverride("margin_right", h);
        m.AddThemeConstantOverride("margin_top", v); m.AddThemeConstantOverride("margin_bottom", v);
        m.AddChild(c);
        return m;
    }

    /// <summary>[code] con fondo, como los &lt;code&gt; del juego HTML.</summary>
    public static string ConCodigoBonito(string bb) =>
        bb.Replace("[code]", "[bgcolor=#e3f1f6][color=#06222e][code]").Replace("[/code]", "[/code][/color][/bgcolor]");

    void AgregarMsg(string bb, string tipo, bool yo)
    {
        var fila = new HBoxContainer { Alignment = yo ? BoxContainer.AlignmentMode.End : BoxContainer.AlignmentMode.Begin };
        var p = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
        var borde = tipo switch { "leccion" => Tema.Azul, "pista" => Color.FromHtml("#ffb44d"), "ok" => Tema.Ok, "ojo" => Tema.Acento, _ => Tema.Linea };
        var caja = Tema.Caja(yo ? Tema.Azul : Tema.Panel, 14, borde, 1, 12);
        if (!yo && tipo != "") { caja.BorderWidthLeft = 5; }
        p.AddThemeStyleboxOverride("panel", caja);
        var r = Tema.Rico(ConCodigoBonito(bb), 15);
        r.CustomMinimumSize = new Vector2(AnchoBurbuja(), 0);
        _burbujas.Add(r);
        if (yo) r.AddThemeColorOverride("default_color", Colors.White);
        p.AddChild(r);
        if (!yo) fila.AddChild(new DatoRobot { CustomMinimumSize = new Vector2(28, 28), SizeFlagsVertical = Control.SizeFlags.ShrinkEnd });
        fila.AddChild(p);
        _feed.AddChild(fila);
        BajarChat();
    }

    // Las burbujas tienen el ancho del chat (hasta 420): nunca lo ensanchan, así el chat no tapa al editor.
    readonly List<RichTextLabel> _burbujas = new();
    // se calcula con el ancho que el acomodo le asigna al chat, no con su tamaño actual (que las propias burbujas sostienen)
    float _anchoChat = 440;
    float AnchoBurbuja() => Mathf.Clamp(_anchoChat - 110, 160, 420);

    void AjustarBurbujas()
    {
        _burbujas.RemoveAll(b => !IsInstanceValid(b));
        var a = AnchoBurbuja();
        foreach (var b in _burbujas) b.CustomMinimumSize = new Vector2(a, 0);
    }

    async void BajarChat()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _feedScroll.ScrollVertical = (int)_feedScroll.GetVScrollBar().MaxValue;
    }

    void YoDigo(string t) => AgregarMsg(Bb.Esc(t), "", true);

    /// <summary>Dato "escribe" y luego aparece su mensaje, en orden.</summary>
    void Burbuja(string bb, string tipo = "", bool inmediato = false)
    {
        if (inmediato) { AgregarMsg(bb, tipo, false); return; }
        _colaChat.Enqueue((bb, tipo));
        if (!_escribiendo) _ = Escribir(_versionChat);
    }

    async Task Escribir(int version)
    {
        _escribiendo = true;
        while (_colaChat.Count > 0 && version == _versionChat)
        {
            var (bb, tipo) = _colaChat.Dequeue();
            var puntos = new Label { Text = "Dato está escribiendo…", Modulate = new Color(1, 1, 1, 0.7f) };
            puntos.AddThemeFontSizeOverride("font_size", 13);
            _feed.AddChild(puntos);
            BajarChat();
            var espera = Juego.I.Graficos.MenosMovimiento ? 0.0 : Math.Min(1.3, 0.4 + bb.Length * 0.003);
            await ToSignal(GetTree().CreateTimer(espera), SceneTreeTimer.SignalName.Timeout);
            if (IsInstanceValid(puntos)) puntos.QueueFree();
            if (version != _versionChat) break;
            AgregarMsg(bb, tipo, false);
        }
        _escribiendo = false;
    }

    void PintarAsistente()
    {
        _versionChat++;
        _colaChat.Clear();
        foreach (var n in _feed.GetChildren()) n.QueueFree();
        var c = C; var s = S; var tot = c.Leccion.Count;
        Burbuja($"¡Hola, {Bb.Esc(Juego.I.NombreJugador)}! Soy Dato, tu asistente. Te voy a decir todo lo que necesitas saber para esta misión.", "", true);
        if (s.Paso == 0) Burbuja($"Son {tot} cosas, y te las explico una por una comparándolas con Excel. Pulsa [b]Explícame[/b] cuando quieras.", "", true);
        for (var i = 0; i < Math.Min(s.Paso, tot); i++) Burbuja($"[b]{i + 1} de {tot}.[/b] {Dato.ConCodigo(c.Leccion[i])}", "leccion", true);
        for (var i = 0; i < Math.Min(s.Pistas, c.Pistas.Count); i++) Burbuja($"[b]Pista {i + 1}.[/b] {Dato.ConCodigo(c.Pistas[i])}", "pista", true);
        if (s.Paso >= tot) Burbuja(Dato.SiguientePaso(c, s, _codigo.Text), "ojo", true);
        PintarBotonesAsis();
    }

    void PintarPasos()
    {
        var ahora = Dato.PasoActual(C, S, _codigo.Text);
        for (var i = 0; i < 3; i++)
        {
            var p = (PanelContainer)_pasos[i].GetParent();
            var color = i < ahora ? Tema.Chip : i == ahora ? Tema.Acento : Tema.Chip;
            p.AddThemeStyleboxOverride("panel", Tema.Caja(color, 14, null, 0, 10));
            _pasos[i].AddThemeColorOverride("font_color", i == ahora ? Colors.White : i < ahora ? Tema.Ok : Tema.Suave);
            _pasos[i].Text = (i < ahora ? "✓ " : $"{i + 1}. ") + _pasos[i].Text[(_pasos[i].Text.IndexOf(' ') + 1)..];
        }
    }

    void PintarBotonesAsis()
    {
        PintarPasos();
        var v = S.Paso; var tot = C.Leccion.Count;
        _btnExplica.Text = v == 0 ? "Explícame" : v < tot ? $"Siguiente explicación ({v + 1} de {tot})" : "Repasar desde el inicio";
        PintarPistas();
    }

    void Explicar()
    {
        var c = C; var s = S; var tot = c.Leccion.Count;
        if (s.Paso >= tot) { s.Paso = 0; Juego.I.Guardar(); PintarAsistente(); return; }
        YoDigo(s.Paso > 0 ? "Siguiente explicación" : "Explícame, por favor");
        s.Paso++;
        Juego.I.Guardar();
        Burbuja($"[b]{s.Paso} de {tot}.[/b] {Dato.ConCodigo(c.Leccion[s.Paso - 1])}", "leccion");
        if (s.Paso >= tot) Burbuja("¡Eso es todo lo que necesitas! " + Dato.SiguientePaso(c, s, _codigo.Text), "ojo");
        PintarBotonesAsis();
    }

    void PintarPistas()
    {
        var n = S.Pistas; var max = C.Pistas.Count;
        _btnPista.Disabled = n >= max;
        _btnPista.Text = n >= max ? "No hay más pistas" : _confirmarPista ? "Sí, quiero la última pista" : n == 2 ? "Pedir la última pista" : "Pedir pista";
        _pistaInfo.Text = Puntaje.InfoPistas(C, S);
    }

    void PedirPista(bool hablar)
    {
        var s = S;
        if (s.Pistas >= C.Pistas.Count) return;
        if (s.Pistas == 2 && !s.Hecho && !_confirmarPista)
        {
            _confirmarPista = true;
            if (hablar) YoDigo("¿Me das la última pista?");
            Burbuja("La última pista casi te da la solución, y el caso pasaría a valer 70 puntos en lugar de 100. Si igual la quieres, pulsa [b]Sí, quiero la última pista[/b].", "pista");
            PintarPistas();
            return;
        }
        if (!_confirmarPista && hablar) YoDigo("¿Me das una pista?");
        _confirmarPista = false;
        s.Pistas++;
        Juego.I.Guardar();
        PintarPistas();
        Burbuja($"[b]Pista {s.Pistas}.[/b] {Dato.ConCodigo(C.Pistas[s.Pistas - 1])}", "pista");
    }

    void Enviar()
    {
        var t = _chatIn.Text.Trim();
        if (t.Length == 0) return;
        _chatIn.Text = "";
        YoDigo(t);
        Responder(t);
    }

    /// <summary>Respuestas de Dato a lo que escribe el jugador (responder() del HTML).</summary>
    void Responder(string txt)
    {
        var t = Puntaje.Norm(txt); var c = C; var s = S;
        var termino = Dato.Glosario.FirstOrDefault(g => Regex.Split(g.Termino, "[ ()]").Where(w => w.Length > 2).Any(w => t.Contains(Puntaje.Norm(w))));
        bool R(string patron) => Regex.IsMatch(t, patron);
        if (R("hola|buenas|hey")) { Burbuja($"¡Hola, {Bb.Esc(Juego.I.NombreJugador)}! ¿En qué te ayudo? Puedes pedirme una explicación, una pista o preguntarme qué significa algo."); return; }
        if (R("gracias")) { Burbuja("¡De nada! Para eso estoy."); return; }
        if (R("pista|no se|no entiendo|me trabe|atasc|ayuda"))
        {
            if (_btnPista.Disabled) Burbuja("Ya usaste todas las pistas de esta misión. Mira lo que te expliqué arriba o pregúntame qué hacer ahora.");
            else PedirPista(false);
            return;
        }
        if (R("que hago|ahora que|siguiente paso|como empiezo|por donde")) { Burbuja(Dato.SiguientePaso(c, s, _codigo.Text), "ojo"); return; }
        if (R("explica|leccion|aprend|que necesito"))
        {
            if (s.Paso < c.Leccion.Count)
            {
                s.Paso++; Juego.I.Guardar();
                Burbuja($"[b]{s.Paso} de {c.Leccion.Count}.[/b] {Dato.ConCodigo(c.Leccion[s.Paso - 1])}", "leccion");
                PintarBotonesAsis();
                return;
            }
            Burbuja("Ya te expliqué todo lo de esta misión. Si quieres repasar, pulsa [b]Repasar desde el inicio[/b].");
            return;
        }
        if (R("error|falla|fallo|rojo|amarillo|problema"))
        {
            Burbuja(_ultimoError is { } e
                ? $"El último problema fue en la [b]línea {(e.Linea?.ToString() ?? "?")}[/b]. Te lo explico en el recuadro amarillo de la ventana del editor. {(string.IsNullOrEmpty(e.Texto) ? "" : "Tu línea era: " + Bb.Code(e.Texto))}"
                : "No veo ningún error por ahora. ¡Vas bien!", "ojo");
            return;
        }
        if (R("dato|columna|tabla|archivo|csv") && termino == default) { Abrir("datos"); Burbuja("Te abrí la ventana con los datos del caso. Fíjate en los nombres exactos de las columnas."); return; }
        if (R("correo|ticket|mision|que pide|pregunta")) { Burbuja($"La misión es esta: {Bb.Esc(c.Ticket)}"); return; }
        if (termino != default) { Burbuja($"[b]{Bb.Esc(termino.Termino)}:[/b] {Dato.FmtCode(termino.Definicion)}", "leccion"); return; }
        Burbuja("Mmm, no te entendí del todo. Puedes escribirme cosas como [b]¿qué hago ahora?[/b], [b]dame una pista[/b], [b]explícame[/b] o [b]¿qué es un DataFrame?[/b]");
    }

    // ---------- editor de Python ----------

    void CrearEditor()
    {
        var w = NuevaVentana("editor", "mision1.py · Editor de Python", "#06222e", false);
        _titEditor = w.Titulo;
        var v = w.Cuerpo;
        var barra = new HFlowContainer();
        barra.AddThemeConstantOverride("h_separation", 6);
        barra.AddThemeConstantOverride("v_separation", 6);
        _btnEjecutar = Herramienta("▶  Ejecutar", "Ctrl + Enter");
        _btnRevisar = Tema.Primario("✓  Revisar respuesta");
        _btnRevisar.AddThemeFontSizeOverride("font_size", 15);
        _btnDetener = Herramienta("■  Detener", "Detiene el código si tarda demasiado");
        _btnDetener.Visible = false;
        var btnDatos = Herramienta("Ver los datos", "");
        var btnReset = Herramienta("Reiniciar código", "Vuelve al código del inicio de la misión");
        _btnFragmentos = new MenuButton { Text = "Mis fragmentos", TooltipText = "Guarda código para reusarlo en otras misiones (habilidad «Mis fragmentos»)", Visible = false, Flat = false };
        _btnFragmentos.AddThemeFontSizeOverride("font_size", 15);
        _btnFragmentos.AboutToPopup += PintarFragmentos;
        _btnFragmentos.GetPopup().AddThemeFontSizeOverride("font_size", 15);
        _btnFragmentos.GetPopup().IdPressed += UsarFragmento;
        _btnEjecutar.Pressed += () => _ = Ejecutar(false);
        _btnRevisar.Pressed += () => _ = Ejecutar(true);
        _btnDetener.Pressed += () => Juego.I.Python.Cancelar();
        btnDatos.Pressed += () => Abrir("datos");
        btnReset.Pressed += () => { _codigo.Text = C.CodigoInicial; S.Codigo = null; Juego.I.Guardar(); MarcarError(null); Aviso("", ""); };
        _repasoBox = new HBoxContainer();
        _repasoBox.AddChild(Tema.Etiqueta("Repasar", 14, null, Tema.Suave));
        _repaso = new OptionButton();
        _repaso.ItemSelected += i => AbrirCaso(_repaso.GetItemId((int)i));
        _repasoBox.AddChild(_repaso);
        foreach (var b in new Control[] { _btnEjecutar, _btnRevisar, _btnDetener, btnDatos, btnReset, _btnFragmentos, _repasoBox }) barra.AddChild(b);
        v.AddChild(Margen(barra, 8, 6));

        var division = new VSplitContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _codigo = new CodeEdit
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill, GuttersDrawLineNumbers = true, IndentUseSpaces = true, IndentSize = 4,
            IndentAutomatic = true, AutoBraceCompletionEnabled = true, HighlightCurrentLine = true, DrawTabs = false, CaretBlink = true,
            ScrollPastEndOfFile = false, MinimapDraw = false, CustomMinimumSize = new Vector2(0, 220), WrapMode = TextEdit.LineWrappingMode.None,
            SyntaxHighlighter = ResaltadorPython(),
        };
        _codigo.AddThemeFontOverride("font", Tema.Mono);
        _codigo.AddThemeFontSizeOverride("font_size", 16);
        _codigo.AddThemeColorOverride("background_color", Tema.CodigoFondo);
        _codigo.AddThemeColorOverride("font_color", Tema.CodigoTinta);
        _codigo.AddThemeColorOverride("current_line_color", new Color("#0c3141"));
        _codigo.AddThemeColorOverride("line_number_color", new Color("#5f8796"));
        _codigo.AddThemeColorOverride("caret_color", Tema.Acento);
        _codigo.AddThemeColorOverride("selection_color", new Color(Tema.Azul, 0.6f));
        _codigo.AddThemeStyleboxOverride("normal", Tema.Caja(Tema.CodigoFondo, 0, null, 0, 10));
        _codigo.AddThemeStyleboxOverride("focus", Tema.Caja(new Color(0, 0, 0, 0), 0, Tema.Acento, 2, 10));
        _codigo.TextChanged += () => { S.Codigo = _codigo.Text; _guardarEn = 0.8; PintarPasos(); PedirSugerencias(); };
        _codigo.CodeCompletionPrefixes = new Godot.Collections.Array<string> { ".", "'", "\"" };
        _codigo.CodeCompletionRequested += Sugerencias;
        _codigo.CaretChanged += () => _estadoLinea.Text = $"Línea {_codigo.GetCaretLine() + 1}";
        _codigo.GuiInput += e =>
        {
            if (e is InputEventKey { Pressed: true, Keycode: Key.Enter or Key.KpEnter } k && (k.CtrlPressed || k.MetaPressed))
            {
                _codigo.AcceptEvent();
                if (!_btnEjecutar.Disabled) _ = Ejecutar(false);
            }
        };
        division.AddChild(_codigo);

        var consola = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, 150) };
        consola.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Panel, 0, null, 0, 12));
        var cv = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        cv.AddThemeConstantOverride("separation", 10);
        _aviso = new PanelContainer { Visible = false };
        _avisoTxt = Tema.Rico("", 15);
        _aviso.AddChild(_avisoTxt);
        _salidaVacia = Tema.Parrafo("Aquí aparecerá el resultado de tu código. Pulsa Ejecutar para probarlo.", 15, null, Tema.Suave);
        _salida = new VBoxContainer();
        _salida.AddThemeConstantOverride("separation", 10);
        cv.AddChild(_aviso); cv.AddChild(_salidaVacia); cv.AddChild(_salida);
        consola.AddChild(Margen(cv, 12, 10));
        division.AddChild(consola);
        v.AddChild(division);

        var estado = new HBoxContainer();
        estado.AddThemeConstantOverride("separation", 18);
        _estadoLinea = Tema.Etiqueta("Línea 1", 13, null, Tema.Suave);
        _estadoPy = Tema.Etiqueta("Python: preparando…", 13, null, Tema.Suave);
        estado.AddChild(_estadoLinea);
        estado.AddChild(Tema.Etiqueta("Python 3 · pandas", 13, null, Tema.Suave));
        estado.AddChild(_estadoPy);
        v.AddChild(Margen(estado, 10, 4));
    }

    static Button Herramienta(string t, string ayuda)
    {
        var b = new Button { Text = t, TooltipText = ayuda };
        b.AddThemeStyleboxOverride("normal", Tema.Caja(new Color(0, 0, 0, 0), 6, null, 0, 10));
        b.AddThemeStyleboxOverride("hover", Tema.Caja(Tema.Chip, 6, null, 0, 10));
        b.AddThemeFontSizeOverride("font_size", 15);
        return b;
    }

    static CodeHighlighter ResaltadorPython()
    {
        var h = new CodeHighlighter
        {
            NumberColor = Color.FromHtml("#ffb44d"), SymbolColor = Color.FromHtml("#9dbcc7"), FunctionColor = Color.FromHtml("#7fd8ff"),
            MemberVariableColor = Color.FromHtml("#cdeef7"),
        };
        foreach (var k in new[] { "import", "from", "as", "def", "return", "if", "elif", "else", "for", "while", "in", "not", "and", "or", "is", "with", "try", "except", "finally", "lambda", "class", "pass", "break", "continue", "raise", "global", "yield", "del", "assert" })
            h.AddKeywordColor(k, Color.FromHtml("#ff6fa8"));
        foreach (var k in new[] { "True", "False", "None" }) h.AddKeywordColor(k, Color.FromHtml("#ffb44d"));
        foreach (var k in new[] { "print", "len", "round", "int", "float", "str", "sum", "max", "min", "sorted", "range", "list", "dict", "pd", "df", "plt", "np" })
            h.AddMemberKeywordColor(k, Color.FromHtml("#4fd69c"));
        foreach (var k in new[] { "print", "len", "round", "int", "float", "str", "sum", "max", "min", "sorted", "range", "list", "dict", "pd", "df", "plt", "np" })
            h.AddKeywordColor(k, Color.FromHtml("#4fd69c"));
        h.AddColorRegion("#", "", Color.FromHtml("#7f9fab"), true);
        h.AddColorRegion("\"", "\"", Color.FromHtml("#f6d38a"));
        h.AddColorRegion("'", "'", Color.FromHtml("#f6d38a"));
        return h;
    }

    int? _lineaErr;
    void MarcarError(int? linea)
    {
        if (_lineaErr is int a && a - 1 < _codigo.GetLineCount()) _codigo.SetLineBackgroundColor(a - 1, new Color(0, 0, 0, 0));
        _lineaErr = linea;
        if (linea is int n && n - 1 < _codigo.GetLineCount() && n > 0)
        {
            _codigo.SetLineBackgroundColor(n - 1, new Color(Tema.Acento, 0.28f));
            _codigo.SetCaretLine(n - 1);
        }
    }

    void Aviso(string tipo, string bb)
    {
        _aviso.Visible = tipo != "";
        if (tipo == "") return;
        var (fondo, borde) = tipo switch
        {
            "error" => (new Color("#fff4e6"), Color.FromHtml("#ffb44d")),
            "ok" => (new Color("#e7f6ef"), Tema.Ok),
            _ => (Tema.Chip, Tema.Linea),
        };
        _aviso.AddThemeStyleboxOverride("panel", Tema.Caja(fondo, 12, borde, 2, 14));
        _avisoTxt.Text = ConCodigoBonito(bb);
    }

    async Task Ejecutar(bool revisar)
    {
        var c = C;
        var py = Juego.I.Python;
        if (py.Estado == PythonBridge.EstadoPy.NoDisponible)
        {
            Aviso("casi", $"[b]No encontré Python en esta computadora[/b]\n{Bb.Esc(py.Detalle)}");
            Burbuja("Todavía no puedo ejecutar Python aquí. La versión instalable del juego lo traerá incluido. Mientras tanto puedes leer las lecciones y completar tu código.", "ojo");
            return;
        }
        _btnEjecutar.Disabled = _btnRevisar.Disabled = true;
        _btnDetener.Visible = true;
        Aviso("casi", py.Estado is PythonBridge.EstadoPy.Listo ? "Ejecutando…" : "Preparando Python (la primera vez tarda unos segundos)…");
        var r = await py.Ejecutar(_codigo.Text);
        _btnEjecutar.Disabled = _btnRevisar.Disabled = false;
        _btnDetener.Visible = false;
        if (C.Id != c.Id) return;
        switch (r.Estado)
        {
            case ResultadoPython.Fin.SinPython:
                Aviso("casi", $"[b]No encontré Python en esta computadora[/b]\n{Bb.Esc(r.Mensaje)}");
                return;
            case ResultadoPython.Fin.TiempoAgotado:
                Aviso("error", $"[b]Tu código tardó demasiado[/b]\n{Bb.Esc(r.Mensaje)}");
                Burbuja("Detuve tu código porque tardaba demasiado. Suele ser un bucle que nunca termina. ¡Tranquilidad, se arregla!", "ojo");
                return;
            case ResultadoPython.Fin.ErrorInterno:
            case ResultadoPython.Fin.Cancelado:
                Aviso("casi", $"[b]Python se detuvo[/b]\n{Bb.Esc(r.Mensaje)}");
                return;
        }
        PintarSalida(r.Salidas);
        MarcarError(r.Error?.Linea);
        _ultimoError = r.Error;
        if (r.Error is { } err)
        {
            var x = Dato.Traducir(err, c);
            Aviso("error", $"[b]{Bb.Esc(x.Titulo)}[/b]\n{Bb.Esc(x.Texto)}" + (x.TuLinea is null ? "" : $"\n[color=#46636f]Tu línea:[/color] {Bb.Code(x.TuLinea)}") + $"\n[color=#46636f][font_size=13]Mensaje original de Python: {Bb.Esc(x.Original)}[/font_size][/color]");
            Burbuja(Dato.ChatError(err), "ojo");
            return;
        }
        if (!revisar)
        {
            Aviso("casi", "[b]Tu código funcionó[/b]\nMira el resultado abajo. Cuando tengas tus respuestas, pulsa [b]Revisar respuesta[/b].");
            if (!S.Hecho) Burbuja("¡Funcionó! Mira el resultado debajo del editor. Si ya tienes tus respuestas, pulsa [b]Revisar respuesta[/b].", "ok");
            return;
        }
        Revisar(c, r.Vars);
    }

    void Revisar(Caso c, Dictionary<string, JsonElement> vars)
    {
        var res = Puntaje.Revisar(Juego.I.E, c, vars);
        Juego.I.Guardar();
        var lista = string.Join("\n", res.Items.Select(i => "•  " + (i.Ok ? $"{Bb.Code(i.Clave)} está correcta." : i.Mensaje)));
        switch (res.Resultado)
        {
            case ResultadoRevision.Tipo.YaResueltoBien:
                Aviso("ok", "[b]Sigue estando correcto[/b]\nYa habías resuelto este caso. Puedes seguir practicando aquí o pasar al siguiente.");
                return;
            case ResultadoRevision.Tipo.YaResueltoConDiferencias:
                Aviso("casi", $"[b]Ya resolviste este caso antes[/b]\n{string.Join("\n", res.Items.Where(i => !i.Ok).Select(i => "•  " + i.Mensaje))}");
                return;
            case ResultadoRevision.Tipo.Incompleto:
                Aviso("casi", $"[b]{Bb.Esc(res.Titulo)}[/b]\n{lista}\n[color=#46636f]Equivocarse no resta puntos. Si te trabas, pide una pista.[/color]");
                Burbuja("Todavía no es la respuesta, pero vas bien y no pierdes puntos. Revisa lo que te marqué debajo del editor. Si quieres, pulsa [b]Pedir pista[/b].", "ojo");
                return;
        }
        Burbuja("¡Misión cumplida! Excelente trabajo. Cuando quieras, vuelve a la oficina para contarle a Carla.", "ok");
        Aviso("ok", "[b]¡Correcto![/b]\nRespuesta revisada y aprobada por Carla.");
        _exitoMsg.Text = $"Carla: «{c.Felicitacion}»";
        foreach (var n in _exitoFilas.GetChildren()) n.QueueFree();
        foreach (var f in res.Filas) _exitoFilas.AddChild(FilaPuntos(f.Concepto, $"+{f.Puntos}", false));
        _exitoFilas.AddChild(FilaPuntos("Total del caso", $"{res.PuntosCaso} puntos", true));
        _exitoAsc.Visible = res.Ascenso;
        _exitoAsc.Text = res.Ascenso ? $"¡Me ascendieron! Ahora soy {Puntaje.Cargos[res.CargoDespues].Nombre}." : "";
        _exito.Visible = true;
        if (!Juego.I.Graficos.MenosMovimiento) _confeti.Restart();
        Notificar("Carla aprobó tu respuesta", $"Misión {c.Id}: {c.Titulo} · +{res.PuntosCaso} puntos");
        PintarPistas();
        PintarPasos();
        PintarTray();
    }

    static Control FilaPuntos(string a, string b, bool total)
    {
        var h = new HBoxContainer();
        var l = Tema.Parrafo(a, total ? 19 : 16, total ? Tema.Bold : null);
        l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        h.AddChild(l);
        h.AddChild(Tema.Etiqueta(b, total ? 19 : 16, Tema.Bold));
        return h;
    }

    void PintarSalida(List<JsonElement> salidas)
    {
        foreach (var n in _salida.GetChildren()) n.QueueFree();
        _salidaVacia.Visible = salidas.Count == 0;
        foreach (var s in salidas)
        {
            switch (s.GetProperty("tipo").GetString())
            {
                case "texto":
                {
                    var l = new Label { Text = s.GetProperty("texto").GetString(), AutowrapMode = TextServer.AutowrapMode.Arbitrary };
                    l.AddThemeFontOverride("font", Tema.Mono);
                    l.AddThemeFontSizeOverride("font_size", 14);
                    var p = new PanelContainer();
                    p.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Chip, 10, null, 0, 12));
                    p.AddChild(l);
                    _salida.AddChild(p);
                    break;
                }
                case "tabla": _salida.AddChild(Tabla(s)); break;
                case "imagen":
                {
                    var img = new Image();
                    if (img.LoadPngFromBuffer(Convert.FromBase64String(s.GetProperty("png").GetString() ?? "")) != Error.Ok) break;
                    if (img.GetWidth() > 1400) img.Resize(1400, img.GetHeight() * 1400 / img.GetWidth());
                    var tr = new TextureRect { Texture = ImageTexture.CreateFromImage(img), ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional, StretchMode = TextureRect.StretchModeEnum.KeepAspect, CustomMinimumSize = new Vector2(0, Math.Min(420, img.GetHeight())) };
                    _salida.AddChild(tr);
                    break;
                }
            }
        }
    }

    /// <summary>Tabla de pandas: como mucho 50 filas y 30 columnas (lo limita el worker), con nota.</summary>
    static Control Tabla(JsonElement s)
    {
        var v = new VBoxContainer();
        var cols = s.GetProperty("columnas").EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        var indice = s.GetProperty("indice").EnumerateArray().Select(x => x.GetString() ?? "").ToList();
        var filas = s.GetProperty("filas").EnumerateArray().ToList();
        v.AddChild(TablaArbol(cols, indice, filas.Select(f => f.EnumerateArray().Select(Celda).ToList()).ToList(), Math.Min(380, 34 + filas.Count * 26)));
        v.AddChild(Tema.Parrafo(s.GetProperty("nota").GetString() ?? "", 13, null, Tema.Suave));
        return v;
    }

    static string Celda(JsonElement x) => x.ValueKind switch
    {
        JsonValueKind.Null => "vacío",
        JsonValueKind.Number => Puntaje.FormatearNumero(x.GetDouble()),
        JsonValueKind.True => "True",
        JsonValueKind.False => "False",
        _ => x.ToString(),
    };

    static Tree TablaArbol(List<string> cols, List<string> indice, List<List<string>> filas, float alto)
    {
        var t = new Tree { Columns = cols.Count + 1, ColumnTitlesVisible = true, HideRoot = true, CustomMinimumSize = new Vector2(0, alto), SelectMode = Tree.SelectModeEnum.Row, ScrollHorizontalEnabled = true };
        t.SetColumnTitle(0, "");
        t.SetColumnExpand(0, false);
        t.SetColumnCustomMinimumWidth(0, 50);
        for (var i = 0; i < cols.Count; i++)
        {
            t.SetColumnTitle(i + 1, cols[i]);
            t.SetColumnCustomMinimumWidth(i + 1, Math.Max(90, cols[i].Length * 10 + 20));
            t.SetColumnTitleAlignment(i + 1, HorizontalAlignment.Right);
        }
        var raiz = t.CreateItem();
        for (var f = 0; f < filas.Count; f++)
        {
            var it = t.CreateItem(raiz);
            it.SetText(0, f < indice.Count ? indice[f] : f.ToString());
            it.SetCustomColor(0, Tema.Suave);
            for (var k = 0; k < cols.Count && k < filas[f].Count; k++)
            {
                it.SetText(k + 1, filas[f][k]);
                it.SetTextAlignment(k + 1, HorizontalAlignment.Right);
                if (filas[f][k] == "vacío") it.SetCustomColor(k + 1, new Color(Tema.Suave, 0.7f));
            }
        }
        return t;
    }

    // ---------- correo, datos y glosario ----------

    void CrearCorreo()
    {
        var w = NuevaVentana("correo", "Correo · Bandeja de entrada", "#ff2e7e", true);
        w.Visible = false;
        w.Size = new Vector2(640, 520);
        w.Position = new Vector2(260, 40);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        var de = new HBoxContainer();
        de.AddThemeConstantOverride("separation", 10);
        var av = new Label { Text = "C", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(44, 44) };
        av.AddThemeColorOverride("font_color", Colors.White);
        av.AddThemeFontOverride("font", Tema.Bold);
        var avp = new PanelContainer();
        avp.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Acento, 22, null, 0, 0));
        avp.AddChild(av);
        de.AddChild(avp);
        var dv = new VBoxContainer();
        dv.AddChild(Tema.Etiqueta("Carla, jefa de analítica", 16, Tema.SemiBold));
        _tNum = Tema.Etiqueta("", 13, null, Tema.Suave);
        dv.AddChild(_tNum);
        de.AddChild(dv);
        v.AddChild(de);
        _tTitulo = Tema.Parrafo("", 26, Tema.Bold);
        v.AddChild(_tTitulo);
        var etiquetas = new HBoxContainer();
        _tCliente = Etiq(); _tDatos = Etiq();
        etiquetas.AddChild(_tCliente.GetParent<Control>()); etiquetas.AddChild(_tDatos.GetParent<Control>());
        v.AddChild(etiquetas);
        _tTexto = Tema.Rico("", 17);
        v.AddChild(_tTexto);
        _tFuente = Tema.Parrafo("", 13, null, Tema.Suave);
        v.AddChild(_tFuente);
        var adj = new HBoxContainer();
        adj.AddChild(Tema.Etiqueta("Archivo adjunto:", 14, null, Tema.Suave));
        _adjunto = new Button { Flat = true };
        _adjunto.AddThemeColorOverride("font_color", Tema.Azul);
        _adjunto.Pressed += () => Abrir("datos");
        adj.AddChild(_adjunto);
        v.AddChild(adj);
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(Margen(v, 18, 14));
        v.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        w.Cuerpo.AddChild(scroll);
    }

    static Label Etiq()
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Chip, 12, null, 0, 10));
        var l = Tema.Etiqueta("", 13, null, Tema.Suave);
        p.AddChild(l);
        return l;
    }

    void CrearDatos()
    {
        var w = NuevaVentana("datos", "Visor de datos", "#0f7b4f", true);
        w.Visible = false;
        w.Size = new Vector2(780, 520);
        w.Position = new Vector2(330, 80);
        _datosTit = w.Titulo;
        _datosCont = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        w.Cuerpo.AddChild(Margen(_datosCont, 12, 10));
        _datosCont.GetParent<Control>().SizeFlagsVertical = Control.SizeFlags.ExpandFill;
    }

    int _datosCargados = -1;
    void CargarDatos()
    {
        if (_datosCargados == C.Id) return;
        foreach (var n in _datosCont.GetChildren()) n.QueueFree();
        var filas = LeerCsv(Juego.I.Csv[C.Archivo]);
        var cab = filas[0];
        var cuerpo = filas.Skip(1).Take(20).ToList();
        _datosCont.AddChild(Tema.Parrafo($"Primeras {cuerpo.Count} de {filas.Count - 1} filas · {cab.Count} columnas. Fíjate en el nombre exacto de cada columna: lo vas a necesitar en tu código.", 14, null, Tema.Suave));
        var t = TablaArbol(cab, Enumerable.Range(0, cuerpo.Count).Select(i => i.ToString()).ToList(),
            cuerpo.Select(f => cab.Select((_, k) => k < f.Count && f[k] != "" ? f[k] : "vacío").ToList()).ToList(), 400);
        t.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        _datosCont.AddChild(t);
        if (Juego.I.Hab("ojo_datos") > 0)
        {
            _datosCont.AddChild(Tema.Etiqueta("Resumen de columnas · Ojo para los datos", 15, Tema.Bold, Tema.Ok));
            var perfil = PerfilColumnas(filas);
            var tp = TablaArbol(new List<string> { "columna", "tipo", "vacíos", "distintos", "ejemplo" }, perfil.Select((_, i) => (i + 1).ToString()).ToList(), perfil, Math.Min(260, 34 + perfil.Count * 26));
            tp.Name = "PerfilColumnas";
            _datosCont.AddChild(tp);
        }
        _datosCargados = C.Id;
    }

    /// <summary>Habilidad «Ojo para los datos»: tipo, vacíos y valores distintos de cada columna.</summary>
    public static List<List<string>> PerfilColumnas(List<List<string>> filas)
    {
        var cab = filas[0];
        var cuerpo = filas.Skip(1).Where(f => f.Count > 1 || (f.Count == 1 && f[0] != "")).ToList();
        var r = new List<List<string>>();
        for (var k = 0; k < cab.Count; k++)
        {
            var vals = cuerpo.Select(f => k < f.Count ? f[k].Trim() : "").ToList();
            var llenos = vals.Where(x => x != "").ToList();
            var numeros = llenos.Count(x => double.TryParse(x, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _));
            var tipo = llenos.Count == 0 ? "vacía" : numeros == llenos.Count ? "número" : numeros == 0 ? "texto" : $"mezcla ({llenos.Count - numeros} no son número)";
            var vacios = vals.Count - llenos.Count;
            r.Add(new List<string> { cab[k], tipo, vacios == 0 ? "0" : $"{vacios} ⚠", llenos.Distinct().Count().ToString(), llenos.FirstOrDefault() ?? "" });
        }
        return r;
    }

    // ---------- habilidades del editor (autocompletar y fragmentos) ----------

    static readonly string[] FuncionesPandas =
    {
        "read_csv", "head", "tail", "info", "describe", "shape", "columns", "groupby", "sum", "mean", "median", "count", "max", "min",
        "sort_values", "value_counts", "unique", "nunique", "dropna", "fillna", "isna", "astype", "round", "reset_index", "rename",
        "merge", "apply", "loc", "iloc", "idxmax", "idxmin", "drop_duplicates", "to_datetime", "to_numeric", "str", "replace", "query",
    };

    void PedirSugerencias()
    {
        if (!_codigo.CodeCompletionEnabled) return;
        var linea = _codigo.GetLine(_codigo.GetCaretLine());
        var col = _codigo.GetCaretColumn();
        var i = col;
        while (i > 0 && (char.IsLetterOrDigit(linea[i - 1]) || linea[i - 1] == '_')) i--;
        if (col - i >= 2) _codigo.RequestCodeCompletion();
    }

    void Sugerencias()
    {
        var linea = _codigo.GetLine(_codigo.GetCaretLine());
        var i = _codigo.GetCaretColumn();
        while (i > 0 && (char.IsLetterOrDigit(linea[i - 1]) || linea[i - 1] == '_')) i--;
        var antes = i > 0 ? linea[i - 1] : ' ';
        if (antes != '.')
            foreach (var c in ColumnasDelCaso())
                _codigo.AddCodeCompletionOption(CodeEdit.CodeCompletionKind.Member, c, c, new Color("#f6d38a"));
        if (antes is not ('\'' or '"'))
            foreach (var f in FuncionesPandas)
                _codigo.AddCodeCompletionOption(CodeEdit.CodeCompletionKind.Function, f, f, new Color("#7fd8ff"));
        _codigo.UpdateCodeCompletionOptions(false);
    }

    List<string> _columnas = new();
    int _columnasDe = -1;
    List<string> ColumnasDelCaso()
    {
        if (_columnasDe == C.Id) return _columnas;
        var txt = Juego.I.Csv[C.Archivo];
        var fin = txt.IndexOf('\n');
        _columnas = LeerCsv(fin < 0 ? txt : txt[..fin]).FirstOrDefault() ?? new();
        _columnasDe = C.Id;
        return _columnas;
    }

    int MaxFragmentos => (int)Juego.I.ValorHab("fragmentos");

    void PintarFragmentos()
    {
        var m = _btnFragmentos.GetPopup();
        m.Clear();
        var frag = Juego.I.E.Hab.Fragmentos;
        var sel = _codigo.HasSelection();
        m.AddItem(sel ? "Guardar la selección como fragmento" : "Guardar: primero selecciona código", 0);
        m.SetItemDisabled(0, !sel || frag.Count >= MaxFragmentos);
        if (frag.Count >= MaxFragmentos) m.SetItemText(0, $"Ya tienes {frag.Count} de {MaxFragmentos} fragmentos: borra uno para guardar otro");
        if (frag.Count == 0) { m.AddSeparator(); m.AddItem("Todavía no guardaste fragmentos", 1); m.SetItemDisabled(m.ItemCount - 1, true); return; }
        m.AddSeparator("Pegar en el cursor");
        var nombres = frag.Keys.ToList();
        for (var k = 0; k < nombres.Count; k++) m.AddItem(nombres[k], 100 + k);
        m.AddSeparator("Borrar");
        for (var k = 0; k < nombres.Count; k++) m.AddItem("Borrar «" + nombres[k] + "»", 200 + k);
    }

    void UsarFragmento(long id)
    {
        var frag = Juego.I.E.Hab.Fragmentos;
        var nombres = frag.Keys.ToList();
        if (id == 0) { GuardarFragmento(_codigo.GetSelectedText()); return; }
        if (id >= 200 && id - 200 < nombres.Count) { frag.Remove(nombres[(int)id - 200]); Juego.I.Guardar(); return; }
        if (id >= 100 && id - 100 < nombres.Count) { _codigo.InsertTextAtCaret(frag[nombres[(int)id - 100]]); _codigo.GrabFocus(); }
    }

    /// <summary>Guarda un fragmento con el nombre de su primera línea. Devuelve el nombre (null si no se pudo).</summary>
    public string? GuardarFragmento(string codigo)
    {
        var frag = Juego.I.E.Hab.Fragmentos;
        if (codigo.Trim() == "" || frag.Count >= MaxFragmentos) return null;
        var primera = codigo.Split('\n').Select(x => x.Trim()).First(x => x != "");
        var nombre = primera.Length > 40 ? primera[..40] + "…" : primera;
        var baseNombre = nombre;
        for (var k = 2; frag.ContainsKey(nombre); k++) nombre = $"{baseNombre} ({k})";
        frag[nombre] = codigo;
        Juego.I.Guardar();
        Burbuja($"Guardé tu fragmento «{Bb.Esc(nombre)}». Lo tienes en [b]Mis fragmentos[/b] en cualquier misión.", "ok");
        return nombre;
    }

    /// <summary>Lector de CSV con comillas (leerCSV del HTML).</summary>
    public static List<List<string>> LeerCsv(string txt)
    {
        var filas = new List<List<string>>();
        var fila = new List<string>();
        var campo = new System.Text.StringBuilder();
        var comillas = false;
        for (var i = 0; i < txt.Length; i++)
        {
            var ch = txt[i];
            if (comillas)
            {
                if (ch == '"') { if (i + 1 < txt.Length && txt[i + 1] == '"') { campo.Append('"'); i++; } else comillas = false; }
                else campo.Append(ch);
            }
            else if (ch == '"') comillas = true;
            else if (ch == ',') { fila.Add(campo.ToString()); campo.Clear(); }
            else if (ch == '\n') { fila.Add(campo.ToString()); filas.Add(fila); fila = new(); campo.Clear(); }
            else if (ch != '\r') campo.Append(ch);
        }
        if (campo.Length > 0 || fila.Count > 0) { fila.Add(campo.ToString()); filas.Add(fila); }
        return filas;
    }

    /// <summary>Fase 7.2: la app Help Desk (mesa de ayuda).</summary>
    public HelpDesk HD { get; private set; } = null!;

    void CrearHelpDesk()
    {
        var w = NuevaVentana("helpdesk", "Help Desk · Mesa de ayuda de Andes Data", "#c4622d", true);
        w.Visible = false;
        w.Size = new Vector2(1000, 620);
        w.Position = new Vector2(40, 20);
        HD = new HelpDesk();
        w.Cuerpo.AddChild(HD);
    }

    /// <summary>Fase 8: la app Mi carrera (árbol de habilidades).</summary>
    public MiCarrera Carrera { get; private set; } = null!;

    void CrearCarrera()
    {
        var w = NuevaVentana("carrera", "Mi carrera · Habilidades", "#7a5cff", true);
        w.Visible = false;
        w.Size = new Vector2(1120, 640);
        w.Position = new Vector2(20, 10);
        Carrera = new MiCarrera();
        Carrera.Cambio += AplicarHabilidades;
        w.Cuerpo.AddChild(Carrera);
    }

    /// <summary>Vuelve a aplicar en el escritorio lo que cambian las habilidades (editor y visor de datos).</summary>
    public void AplicarHabilidades()
    {
        _btnFragmentos.Visible = Juego.I.Hab("fragmentos") > 0;
        _codigo.CodeCompletionEnabled = Juego.I.Hab("autocompletar") > 0;
        _datosCargados = -1;
        if (_v["datos"].Visible) CargarDatos();
        if (_v["carrera"].Visible) Carrera.Pintar();
    }

    /// <summary>Aviso emergente (abajo a la derecha) desde fuera del escritorio, por ejemplo un ticket nuevo.</summary>
    public void Avisar(string titulo, string texto)
    {
        Notificar(titulo, texto);
        if (_v["helpdesk"].Visible) HD.Pintar();
    }

    void CrearGlosario()
    {
        var w = NuevaVentana("glosario", "Glosario", "#ffb44d", true);
        w.Visible = false;
        w.Size = new Vector2(540, 560);
        w.Position = new Vector2(520, 50);
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (var (t, d) in Dato.Glosario) v.AddChild(Tema.Rico($"[b]{Bb.Esc(t)}[/b]\n{ConCodigoBonito(Dato.FmtCode(d))}\n", 15));
        scroll.AddChild(Margen(v, 16, 10));
        w.Cuerpo.AddChild(scroll);
    }

    // ---------- barra de tareas ----------

    void BarraTareas()
    {
        var barra = new PanelContainer();
        barra.AddThemeStyleboxOverride("panel", Tema.Caja(new Color(Tema.Tinta, 0.92f), 0, null, 0, 8));
        barra.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        barra.OffsetTop = -50;
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 6);
        barra.AddChild(h);
        var inicio = new Button { Text = "  Inicio  ", TooltipText = "Menú de inicio" };
        inicio.AddThemeStyleboxOverride("normal", Tema.Caja(Tema.Acento, 6, null, 0, 10));
        inicio.AddThemeColorOverride("font_color", Colors.White);
        _menuInicio = new PopupMenu();
        _menuInicio.AddThemeFontSizeOverride("font_size", 16);
        foreach (var (i, t) in new[] { (0, "Correo"), (1, "Dato, el asistente"), (2, "Editor de Python"), (3, "Visor de datos"), (4, "Glosario"), (7, "Help Desk · Mesa de ayuda"), (8, "Mi carrera · Habilidades"), (5, "Mi personaje"), (6, "Volver a la oficina") }) _menuInicio.AddItem(t, i);
        _menuInicio.IdPressed += id =>
        {
            switch (id)
            {
                case 0: Abrir("correo"); break; case 1: Abrir("chat"); break; case 2: Abrir("editor"); break;
                case 3: Abrir("datos"); break; case 4: Abrir("glosario"); break; case 7: Abrir("helpdesk"); break; case 8: Abrir("carrera"); break;
                case 5: EmitSignal(SignalName.MiPersonaje); break; case 6: EmitSignal(SignalName.VolverOficina); break;
            }
        };
        inicio.AddChild(_menuInicio);
        inicio.Pressed += () => _menuInicio.Popup(new Rect2I((int)inicio.GlobalPosition.X, (int)inicio.GlobalPosition.Y - 320, 280, 310));
        h.AddChild(inicio);
        foreach (var (k, t) in new[] { ("chat", "Dato"), ("editor", "Editor"), ("correo", "Correo"), ("datos", "Datos"), ("glosario", "Glosario"), ("helpdesk", "Help Desk"), ("carrera", "Mi carrera") })
        {
            var b = new Button { Text = t };
            foreach (var n in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) b.AddThemeColorOverride(n, Colors.White);
            b.AddThemeStyleboxOverride("hover", Tema.Caja(new Color(1, 1, 1, 0.12f), 6, null, 0, 10));
            var clave = k;
            b.Pressed += () =>
            {
                var w = _v[clave];
                if (w.Visible && w.GetIndex() == _area.GetChildCount() - 1) { w.Visible = false; PintarTareas(); }
                else Abrir(clave);
            };
            _tareas[k] = b;
            h.AddChild(b);
        }
        h.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _trayYo = Tema.Etiqueta("", 13, null, Tema.CodigoTinta);
        _trayPy = Tema.Etiqueta("", 13, null, Tema.CodigoTinta);
        _reloj = Tema.Etiqueta("", 14, Tema.SemiBold, Tema.CodigoTinta);
        _trayRed = Tema.Etiqueta("Conectado", 13, null, Tema.CodigoTinta);
        foreach (var l in new[] { _trayRed, _trayYo, _trayPy, _reloj })
        {
            l.AutowrapMode = TextServer.AutowrapMode.Off;
            l.VerticalAlignment = VerticalAlignment.Center;
            h.AddChild(l);
            h.AddChild(new Control { CustomMinimumSize = new Vector2(8, 0) });
        }
        _raiz.AddChild(barra);
        PintarTareas();
    }

    double _tReloj;
    public override void _Process(double delta)
    {
        if (!Visible) return;
        _tReloj -= delta;
        if (_tReloj <= 0)
        {
            _tReloj = 5;
            var t = Time.GetTimeDictFromSystem();
            _reloj.Text = $"{(int)t["hour"]:00}:{(int)t["minute"]:00}";
        }
        if (_guardarEn > 0)
        {
            _guardarEn -= delta;
            if (_guardarEn <= 0) Juego.I.Guardar();
        }
    }

    void PintarTray()
    {
        var e = Juego.I.E;
        _trayYo.Text = $"{Juego.I.Cargo} · {e.Total()} pts";
        // Fase 4: durante la caída de internet la bandeja lo dice (Python funciona igual: es local)
        _trayRed.Text = Game.Incidentes.SinInternet ? "Sin conexión" : "Conectado";
        _trayRed.AddThemeColorOverride("font_color", Game.Incidentes.SinInternet ? Color.FromHtml("#ffb454") : Tema.CodigoTinta);
    }

    void PintarPython()
    {
        var py = Juego.I.Python;
        var (txt, color) = py.Estado switch
        {
            PythonBridge.EstadoPy.Listo => ("● Python listo", "#4fd69c"),
            PythonBridge.EstadoPy.Ejecutando => ("● Ejecutando…", "#ffb44d"),
            PythonBridge.EstadoPy.NoDisponible => ("● Sin Python", "#ff7a9e"),
            _ => ("● Preparando Python…", "#ffb44d"),
        };
        _trayPy.Text = txt;
        _trayPy.AddThemeColorOverride("font_color", Color.FromHtml(color));
        _estadoPy.Text = py.Estado == PythonBridge.EstadoPy.Listo ? py.Versiones : txt.TrimStart('●', ' ');
    }

    // ---------- diálogos: éxito, arranque y avisos ----------

    void Dialogos()
    {
        _exito = new CenterContainer { Visible = false };
        _exito.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var velo = new ColorRect { Color = new Color(Tema.Tinta, 0.55f) };
        velo.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var capa = new Control();
        capa.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        capa.AddChild(velo);
        capa.AddChild(_exito);
        _raiz.AddChild(capa);
        capa.Visible = false;
        _exito.VisibilityChanged += () => capa.Visible = _exito.Visible;
        _exito.Visible = false;
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Panel, 22, null, 0, 30));
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(560, 0) };
        v.AddThemeConstantOverride("separation", 12);
        v.AddChild(Tema.Etiqueta("¡Lo logré!", 38, Tema.Bold));
        _exitoMsg = Tema.Parrafo("", 18);
        v.AddChild(_exitoMsg);
        _exitoFilas = new VBoxContainer();
        v.AddChild(_exitoFilas);
        _exitoAsc = Tema.Parrafo("", 18, Tema.SemiBold, Tema.Ok);
        v.AddChild(_exitoAsc);
        var volver = Tema.Primario("Volver a la oficina");
        volver.CustomMinimumSize = new Vector2(0, 50);
        volver.Pressed += () => { _exito.Visible = false; EmitSignal(SignalName.VolverOficina); };
        v.AddChild(volver);
        p.AddChild(v);
        _exito.AddChild(p);

        _confeti = new CpuParticles2D
        {
            Emitting = false, OneShot = true, Amount = 160, Lifetime = 2.6f, Explosiveness = 0.85f, EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(900, 10), Direction = Vector2.Down, Spread = 25, Gravity = new Vector2(0, 380), InitialVelocityMin = 80, InitialVelocityMax = 260,
            AngularVelocityMin = -300, AngularVelocityMax = 300, ScaleAmountMin = 6, ScaleAmountMax = 11, Position = new Vector2(800, -20),
            ColorRamp = new Gradient { Colors = new[] { Tema.Acento, Tema.Azul, Color.FromHtml("#ffb44d"), Color.FromHtml("#4fd69c") }, Offsets = new[] { 0f, 0.33f, 0.66f, 1f } },
        };
        _raiz.AddChild(_confeti);
        _raiz.Resized += () => _confeti.Position = new Vector2(_raiz.Size.X / 2, -20);

        _arranque = new ColorRect { Color = Tema.Tinta, Visible = false };
        _arranque.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var ac = new CenterContainer();
        ac.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var av = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        av.AddThemeConstantOverride("separation", 12);
        _arrAvatar = new Avatar { CustomMinimumSize = new Vector2(120, 120), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        _arrNombre = Tema.Etiqueta("", 28, Tema.Bold, Tema.CodigoTinta);
        _arrNombre.HorizontalAlignment = HorizontalAlignment.Center;
        var ini = Tema.Etiqueta("Iniciando sesión…", 16, null, new Color(Tema.CodigoTinta, 0.7f));
        ini.HorizontalAlignment = HorizontalAlignment.Center;
        av.AddChild(_arrAvatar); av.AddChild(_arrNombre); av.AddChild(ini);
        ac.AddChild(av);
        _arranque.AddChild(ac);
        _raiz.AddChild(_arranque);

        _toast = new PanelContainer { Visible = false };
        _toast.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Panel, 12, Tema.Linea, 1, 16));
        _toast.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        _toast.OffsetLeft = -380; _toast.OffsetTop = -150; _toast.OffsetRight = -16; _toast.OffsetBottom = -62;
        var tv = new VBoxContainer();
        _toastTit = Tema.Etiqueta("", 16, Tema.SemiBold);
        _toastSub = Tema.Parrafo("", 14, null, Tema.Suave);
        tv.AddChild(_toastTit); tv.AddChild(_toastSub);
        _toast.AddChild(tv);
        _toast.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) { _toast.Visible = false; if (_toastTit.Text.Contains("correo")) Abrir("correo"); else if (_toastTit.Text.Contains("HD-") || _toastTit.Text.Contains("ticket") || _toastTit.Text.Contains("repuesto")) Abrir("helpdesk"); else if (_toastTit.Text.Contains("habilidad")) Abrir("carrera"); } };
        _raiz.AddChild(_toast);
    }

    async void Notificar(string tit, string sub)
    {
        _toastTit.Text = tit;
        _toastSub.Text = sub + "  ·  clic para abrir";
        _toast.Visible = true;
        if (tit.Contains("correo")) _tareas["correo"].Text = "Correo ●";
        await ToSignal(GetTree().CreateTimer(7), SceneTreeTimer.SignalName.Timeout);
        if (IsInstanceValid(_toast)) _toast.Visible = false;
    }

    // ---------- abrir / cerrar ----------

    /// <summary>Se sienta en la computadora: pantalla de inicio de sesión y luego el caso.</summary>
    public async void Mostrar(int casoId)
    {
        Visible = true;
        _exito.Visible = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        AbrirCaso(casoId);
        AplicarHabilidades();
        Acomodar();
        PintarPython();
        PintarTray();
        _ = Juego.I.Python.Iniciar();
        _arrAvatar.Indice = Juego.I.E.Jugador?.Avatar ?? 0;
        _arrNombre.Text = $"Hola, {Juego.I.NombreJugador}";
        _arranque.Visible = true;
        _arranque.Modulate = Colors.White;
        var rapido = Juego.I.Graficos.MenosMovimiento;
        await ToSignal(GetTree().CreateTimer(rapido ? 0.3 : 1.1), SceneTreeTimer.SignalName.Timeout);
        var tw = CreateTween();
        tw.TweenProperty(_arranque, "modulate:a", 0f, rapido ? 0.05 : 0.4);
        await ToSignal(tw, Tween.SignalName.Finished);
        _arranque.Visible = false;
        if (!S.Hecho) Notificar("Nuevo correo de Carla", $"Misión {C.Id}: {C.Titulo}");
    }

    public void Ocultar()
    {
        if (_guardarEn > 0) Juego.I.Guardar();
        _guardarEn = -1;
        Visible = false;
    }

    void AbrirCaso(int id)
    {
        var e = Juego.I.E;
        e.Actual = id;
        Juego.I.Guardar();
        var c = C; var s = S;
        _tNum.Text = $"Para: {Juego.I.NombreJugador}  ·  Misión {c.Id} de {Juego.I.Casos.Count}";
        _tTitulo.Text = c.Titulo;
        _tCliente.Text = "Cliente: " + c.Cliente;
        _tDatos.Text = c.TipoDatos == "real" ? "Datos reales" : "Datos de práctica";
        _tTexto.Text = Bb.Esc(c.Ticket);
        _tFuente.Text = string.IsNullOrEmpty(c.Fuente) ? "" : "Fuente: " + c.Fuente;
        _adjunto.Text = c.Archivo;
        _codigo.Text = s.Codigo ?? c.CodigoInicial;
        _codigo.ClearUndoHistory();
        _guardarEn = -1;
        Aviso("", "");
        foreach (var n in _salida.GetChildren()) n.QueueFree();
        _salidaVacia.Visible = true;
        _titEditor.Text = $"mision{c.Id}.py · Editor de Python";
        _datosTit.Text = $"{c.Archivo} · Visor de datos";
        _datosCargados = -1;
        _confirmarPista = false;
        _ultimoError = null;
        MarcarError(null);
        // repasar casos ya resueltos
        var disponibles = Juego.I.Casos.Where(x => e.Est(x.Id).Hecho || x.Id == e.Actual).ToList();
        _repasoBox.Visible = disponibles.Count >= 2;
        _repaso.Clear();
        foreach (var x in disponibles) _repaso.AddItem($"{x.Id}. {x.Titulo}", x.Id);
        _repaso.Selected = disponibles.FindIndex(x => x.Id == c.Id);
        PintarAsistente();
        if (_v["datos"].Visible) CargarDatos();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Visible) return;
        if (e.IsActionPressed(Entradas.Pausa))
        {
            GetViewport().SetInputAsHandled();
            if (_exito.Visible) { _exito.Visible = false; EmitSignal(SignalName.VolverOficina); }
            else EmitSignal(SignalName.VolverOficina);
        }
    }

    /// <summary>Para pruebas automáticas: escribe código, lo ejecuta y revisa.</summary>
    public async Task<string> ProbarCodigo(string codigo, bool revisar)
    {
        _codigo.Text = codigo;
        await Ejecutar(revisar);
        return _avisoTxt.Text;
    }
}

/// <summary>Una ventana del escritorio: barra de título con minimizar, maximizar y cerrar; se puede arrastrar.</summary>
public partial class Ventana : PanelContainer
{
    public event Action? Cerrar, Minimizar, AlFrente;
    public VBoxContainer Cuerpo { get; } = new() { SizeFlagsVertical = SizeFlags.ExpandFill };
    public Label Titulo { get; }
    public bool Maximizada { get; private set; }
    readonly bool _flotante;
    Rect2 _antes;
    bool _arrastrando;
    Vector2 _agarre;

    public Ventana(string titulo, Color color, bool flotante)
    {
        _flotante = flotante;
        AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Panel, 10, new Color(0, 0, 0, 0.25f), 1, 0));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 0);
        AddChild(v);
        var barra = new PanelContainer { MouseDefaultCursorShape = flotante ? CursorShape.Move : CursorShape.Arrow };
        var sb = Tema.Caja(Tema.Chip, 0, null, 0, 6);
        sb.CornerRadiusTopLeft = sb.CornerRadiusTopRight = 10;
        barra.AddThemeStyleboxOverride("panel", sb);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 8);
        var punto = new ColorRect { Color = color, CustomMinimumSize = new Vector2(14, 14), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        Titulo = Tema.Etiqueta(titulo, 13, Tema.SemiBold);
        Titulo.AutowrapMode = TextServer.AutowrapMode.Off;
        Titulo.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Titulo.ClipText = true;
        h.AddChild(punto); h.AddChild(Titulo);
        foreach (var (t, accion) in new (string, Action)[] { ("—", () => Minimizar?.Invoke()), ("☐", AlternarMax), ("✕", () => Cerrar?.Invoke()) })
        {
            var b = new Button { Text = t, Flat = true, CustomMinimumSize = new Vector2(40, 28), FocusMode = FocusModeEnum.None };
            b.Pressed += accion;
            h.AddChild(b);
        }
        barra.AddChild(h);
        barra.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
            {
                if (mb.DoubleClick) { AlternarMax(); return; }
                _arrastrando = mb.Pressed && _flotante && !Maximizada;
                _agarre = mb.GlobalPosition - GlobalPosition;
                if (mb.Pressed) AlFrente?.Invoke();
            }
            else if (e is InputEventMouseMotion mm && _arrastrando && GetParent() is Control p)
            {
                var pos = mm.GlobalPosition - _agarre - p.GlobalPosition;
                Position = new Vector2(Mathf.Clamp(pos.X, -Size.X + 120, p.Size.X - 120), Mathf.Clamp(pos.Y, 0, p.Size.Y - 40));
            }
        };
        v.AddChild(barra);
        v.AddChild(Cuerpo);
        GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) AlFrente?.Invoke(); };
    }

    void AlternarMax()
    {
        if (GetParent() is not Control p) return;
        if (!Maximizada) { _antes = new Rect2(Position, Size); Position = Vector2.Zero; Size = p.Size; }
        else { Position = _antes.Position; Size = _antes.Size; }
        Maximizada = !Maximizada;
        AlFrente?.Invoke();
    }
}

/// <summary>Dato, el robot asistente (dibujado como en el juego HTML).</summary>
public partial class DatoRobot : Control
{
    public override void _Draw()
    {
        var k = Mathf.Min(Size.X, Size.Y) / 52f;
        Vector2 P(float x, float y) => new Vector2(x, y) * k;
        DrawLine(P(26, 4), P(26, 12), Tema.Tinta, 3 * k);
        DrawCircle(P(26, 5), 4 * k, Tema.Acento);
        DrawStyleBox(Tema.Caja(Tema.Azul, (int)(12 * k), null, 0, 0), new Rect2(P(6, 12), P(40, 34)));
        DrawStyleBox(Tema.Caja(Tema.CodigoTinta, (int)(8 * k), null, 0, 0), new Rect2(P(11, 18), P(30, 20)));
        DrawCircle(P(20, 28), 3.5f * k, Tema.Tinta);
        DrawCircle(P(32, 28), 3.5f * k, Tema.Tinta);
        DrawArc(P(26, 31), 5 * k, 0.4f, Mathf.Pi - 0.4f, 10, Tema.Tinta, 2 * k, true);
    }
}

/// <summary>Fondo del escritorio: degradado de la marca con cerros (como el HTML).</summary>
public partial class FondoEscritorio : Control
{
    public override void _Ready() => Resized += QueueRedraw;

    public override void _Draw()
    {
        var w = Size.X; var h = Size.Y;
        const int pasos = 40;
        for (var i = 0; i < pasos; i++)
        {
            var t = i / (float)pasos;
            DrawRect(new Rect2(0, h * t, w, h / pasos + 1), Color.FromHtml("#06222e").Lerp(Color.FromHtml("#0f4a5e"), Mathf.Min(1, t / 0.6f)));
        }
        var cerro = new List<Vector2> { new(0, h) };
        for (var x = 0f; x <= w; x += 20) cerro.Add(new Vector2(x, h * (0.72f - 0.08f * Mathf.Sin(x / 210f) - 0.04f * Mathf.Sin(x / 77f))));
        cerro.Add(new Vector2(w, h));
        DrawColoredPolygon(cerro.ToArray(), Color.FromHtml("#0c3141"));
        DrawCircle(new Vector2(w * 0.78f, h * 0.28f), 46, new Color(Tema.Acento, 0.85f));
    }
}
