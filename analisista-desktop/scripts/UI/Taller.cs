using System;
using System.Collections.Generic;
using System.Linq;
using Analisista.Core;
using Analisista.Core.Soporte;
using Analisista.Game;
using Godot;

namespace Analisista.UI;

/// <summary>
/// Fase 7.4: el taller donde se atiende un ticket frente al equipo. Arriba, el ticket; a la izquierda, el equipo
/// dibujado e interactivo (router, impresora o computadora, ver Vista*.cs); a la derecha, las herramientas de
/// diagnóstico, la lista completa de acciones, la bitácora y las pistas. Todo cambia el estado simulado del
/// ticket (Core/Soporte): nada toca la configuración real de la computadora del jugador.
/// </summary>
public partial class Taller : CanvasLayer
{
    public event Action? Salir;
    /// <summary>Se hizo algo (para guardar y repintar el tablero).</summary>
    public event Action? Cambio;

    public Ticket? T { get; private set; }
    public EstadoEquipo E => T!.Dispositivo;
    static DatosSoporte S => MesaAyuda.Datos;
    static MotorIncidentes Motor => MesaAyuda.Motor;

    Control _raiz = null!;
    Label _titulo = null!, _sub = null!, _estado = null!;
    Label _sintomas = null!;
    PanelContainer _msgCaja = null!;
    Label _msg = null!;
    Control _vistaHueco = null!;
    VistaEquipo? _vista;
    public VistaEquipo? Vista => _vista;
    TabContainer _tabs = null!;
    VBoxContainer _herr = null!, _acciones = null!, _bitacora = null!, _pistas = null!;
    LineEdit _diag = null!;
    Button _cerrar = null!;
    PanelContainer _guia = null!;
    VBoxContainer _guiaPasos = null!;
    readonly Dictionary<string, int> _pistasVistas = new();

    public bool Abierto => _raiz.Visible;

    public override void _Ready()
    {
        Layer = 30;
        _raiz = new PanelContainer { Visible = false, Theme = Tema.Base() };
        _raiz.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        ((PanelContainer)_raiz).AddThemeStyleboxOverride("panel", Tema.Caja(Color.FromHtml("#e9f1f4"), 0, null, 0, 0));
        AddChild(_raiz);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 0);
        _raiz.AddChild(col);

        // cabecera: el ticket
        var cab = new PanelContainer();
        cab.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Tinta, 0, null, 0, 14));
        var cv = new HBoxContainer();
        cv.AddThemeConstantOverride("separation", 16);
        cab.AddChild(cv);
        var tx = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        tx.AddThemeConstantOverride("separation", 2);
        _titulo = Tema.Etiqueta("", 20, Tema.Bold, Colors.White);
        _sub = Tema.Parrafo("", 14, null, Color.FromHtml("#b9dbe6"));
        _sintomas = Tema.Parrafo("", 15, Tema.SemiBold, Color.FromHtml("#ffe7a8"));
        tx.AddChild(_titulo);
        tx.AddChild(_sub);
        tx.AddChild(_sintomas);
        cv.AddChild(tx);
        var botones = new VBoxContainer();
        botones.AddThemeConstantOverride("separation", 6);
        _estado = Tema.Etiqueta("", 14, Tema.SemiBold, Colors.White);
        _estado.HorizontalAlignment = HorizontalAlignment.Right;
        botones.AddChild(_estado);
        var fila = new HBoxContainer();
        fila.AddThemeConstantOverride("separation", 8);
        var probar = new Button { Text = "Probar si funciona", TooltipText = "Prueba lo que reportó el usuario, como lo haría él." };
        probar.Pressed += Probar;
        fila.AddChild(probar);
        _cerrar = Tema.Primario("Cerrar ticket");
        _cerrar.Pressed += CerrarTicket;
        fila.AddChild(_cerrar);
        var ayuda = new Button { Text = "¿Cómo se usa?" };
        ayuda.Pressed += () => MostrarGuia(true);
        fila.AddChild(ayuda);
        var volver = new Button { Text = "Volver a la oficina (Esc)" };
        volver.Pressed += () => Cerrar();
        fila.AddChild(volver);
        botones.AddChild(fila);
        cv.AddChild(botones);
        col.AddChild(cab);

        // mensaje del último resultado
        _msgCaja = new PanelContainer { Visible = false };
        _msgCaja.AddThemeStyleboxOverride("panel", Tema.Caja(Color.FromHtml("#fff8e6"), 0, null, 0, 10));
        _msg = Tema.Parrafo("", 15);
        _msgCaja.AddChild(_msg);
        col.AddChild(_msgCaja);

        // cuerpo
        var cuerpo = new HSplitContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        col.AddChild(cuerpo);
        _vistaHueco = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.5f, CustomMinimumSize = new Vector2(480, 300) };
        cuerpo.AddChild(_vistaHueco);
        _tabs = new TabContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(400, 0) };
        _tabs.AddThemeFontSizeOverride("font_size", 14);
        _tabs.AddThemeStyleboxOverride("panel", Tema.Caja(Colors.White, 0, Tema.Linea, 1, 0));
        cuerpo.AddChild(_tabs);
        // guía de primera vez (encima del equipo)
        var centro = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _guia = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(460, 0) };
        _guia.AddThemeStyleboxOverride("panel", Tema.Caja(Colors.White, 14, Tema.Acento, 3, 22));
        _guiaPasos = new VBoxContainer();
        _guiaPasos.AddThemeConstantOverride("separation", 10);
        _guia.AddChild(_guiaPasos);
        centro.AddChild(_guia);
        _vistaHueco.AddChild(centro);
        _herr = Pestana("Herramientas");
        _acciones = Pestana("Todas las acciones");
        _bitacora = Pestana("Diagnóstico y bitácora");
        _pistas = Pestana("Pistas");
    }

    VBoxContainer Pestana(string nombre)
    {
        var sc = new ScrollContainer { Name = nombre, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var m = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (var (k, v) in new[] { ("margin_left", 14), ("margin_right", 14), ("margin_top", 12), ("margin_bottom", 12) }) m.AddThemeConstantOverride(k, v);
        var v2 = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        v2.AddThemeConstantOverride("separation", 8);
        m.AddChild(v2);
        sc.AddChild(m);
        _tabs.AddChild(sc);
        return v2;
    }

    public void Abrir(Ticket t)
    {
        T = t;
        _msgCaja.Visible = false;
        if (_vista is not null) { _vistaHueco.RemoveChild(_vista); _vista.QueueFree(); }
        _vista = t.Equipo switch
        {
            "red" => new VistaRed(),
            "impresora" => new VistaImpresora(),
            "seguridad" => new VistaSeguridad(),
            "codigo" => new VistaCodigo(),
            "servidor" => new VistaServidor(),
            "so" => new VistaSO(),
            _ => new VistaPc(),
        };
        _vista.Taller = this;
        _vistaHueco.AddChild(_vista);
        _vistaHueco.MoveChild(_vista, 0);
        _raiz.Visible = true;
        _tabs.CurrentTab = 0;
        if (t.Estado is EstadoTicket.Nuevo or EstadoTicket.Reabierto) { t.Cambiar(EstadoTicket.Asignado, S.Dia, S.Minuto, t.Estado == EstadoTicket.Nuevo ? "lo tomaste tú" : "lo retomaste"); Guardar(); }
        if (t.Estado == EstadoTicket.Asignado) { t.Cambiar(EstadoTicket.EnDiagnostico, S.Dia, S.Minuto, "llegaste al equipo"); Guardar(); }
        var vistazo = Juego.I.Hab("primer_vistazo") > 0 ? Habilidades.PrimerVistazo(Juego.I.Arbol, MesaAyuda.Cat, t) : null;
        Mensaje(Bienvenida(t) + (vistazo is null ? "" : $"\n🔎 Primer vistazo: empieza revisando {vistazo}."), false);
        Pintar();
        MostrarGuia(!S.GuiasVistas.Contains(t.Equipo));
    }

    static string Bienvenida(Ticket t) => t.Equipo switch
    {
        "red" => "Estás frente al rack de comunicaciones. Mira las luces, prueba desde la PC con la terminal y revisa cada tramo: proveedor → router → switch → PC.",
        "impresora" => "Estás frente a la impresora. Mira la pantallita y las luces, abre puertas y bandejas, y prueba imprimir desde la PC de quien reportó.",
        "seguridad" => "Estás en la consola de turno del SOC. Investiga primero (correo, cabeceras, registro de inicios de sesión, alertas) y después actúa sobre la cuenta, el firewall o el antivirus.",
        "servidor" => "Estás conectado por SSH al servidor Linux del rack A4. Mira qué servicio falla, lee su log y recién entonces corrige.",
        "so" => "Estás conectado por asistencia remota a la PC de quien reportó: ves su escritorio y el panel del sistema. Lee el visor de eventos (en «Herramientas») antes de cambiar nada.",
        "codigo" => "Estás en el puesto de Desarrollo con reporte_metas.py abierto. Ejecútalo, lee el error y corrige la línea; luego corre las pruebas.",
        _ => "La computadora está en el banco de pruebas. Desenchúfala antes de abrir la tapa, enciéndela para ver qué pasa y usa las herramientas del banco.",
    };

    public bool GuiaVisible => _guia.Visible;
    /// <summary>Para pruebas: el mensaje que se ve arriba del taller.</summary>
    public string MensajeActual => _msgCaja.Visible ? _msg.Text : "";

    /// <summary>Guía paso a paso del taller: sale sola la primera vez y luego con «¿Cómo se usa?».</summary>
    public void MostrarGuia(bool ver)
    {
        _guia.Visible = ver && T is not null;
        if (!_guia.Visible)
        {
            if (T is not null && !S.GuiasVistas.Contains(T.Equipo)) { S.GuiasVistas.Add(T.Equipo); Guardar(); }
            return;
        }
        foreach (var n in _guiaPasos.GetChildren()) { _guiaPasos.RemoveChild(n); n.QueueFree(); }
        var (titulo, pasos) = T!.Equipo switch
        {
            "red" => ("Cómo revisar una red", new[]
            {
                "Mira las luces: ONT del proveedor (LOS rojo = falla de la fibra), router (NET apagado = sin internet) y el puerto del switch de la PC.",
                "En «Herramientas», usa la terminal de la PC: ipconfig /all, luego ping al router, ping 8.8.8.8 y nslookup google.com. Donde se corta, ahí está el problema.",
                "Revisa cada tramo: cable del proveedor (arrástralo al puerto correcto), router, switch, cable de la PC y su configuración de IP.",
                "Si la avería es del proveedor, llámalo: el ticket queda «Escalado» hasta que lo resuelvan.",
            }),
            "impresora" => ("Cómo revisar una impresora", new[]
            {
                "Lee la pantallita y las luces: casi siempre dicen qué pasa (papel, tóner, atasco, puerta abierta).",
                "Haz clic en las piezas para abrir la puerta, sacar la bandeja, el tóner o ver la parte de atrás.",
                "Imprime la página de configuración desde el panel: si sale bien, la impresora está sana y el problema está en la PC o en la red.",
                "Luego imprime desde la PC de quien reportó y revisa la cola, el servicio, el controlador y el puerto.",
            }),
            "seguridad" => ("Cómo atender un caso de seguridad", new[]
            {
                "Investiga antes de actuar: lee el correo sospechoso y sus cabeceras, el registro de inicios de sesión y las alertas.",
                "Pregúntate qué pasó: ¿alguien entregó su contraseña? ¿Atacan desde una IP de afuera? ¿Hay un programa malicioso? ¿Una regla del firewall está mal?",
                "Actúa con clic en cada panel: cuenta (desbloquear, contraseña, sesiones, doble verificación), firewall, antivirus. Las IP y dominios se bloquean en «Herramientas».",
                "Cuidado: bloquear lo que no es (una IP de la oficina, el dominio de la empresa) también rompe cosas.",
            }),
            "servidor" => ("Cómo revisar un servidor Linux", new[]
            {
                "Empieza por lo general: systemctl --failed (qué servicio no corre), df -h (disco) y top (CPU).",
                "Cuando encuentres el servicio caído, lee su log: systemctl status y journalctl -u dicen el motivo exacto.",
                "Corrige la causa (disco, configuración, permisos, hora...) antes de reiniciar. Si reinicias sin corregir, vuelve a fallar.",
                "Haz clic en un servicio para iniciarlo o reiniciarlo, o escribe el comando en «Herramientas». Escribe «ayuda» para ver todos.",
            }),
            "so" => ("Cómo dar asistencia remota", new[]
            {
                "Mira el escritorio de la persona: avisos, programas que no responden, el idioma del teclado y cómo se ve la pantalla.",
                "En «Herramientas», lee el visor de eventos: dice qué pasó, cuándo y a veces hasta el porqué.",
                "Arregla desde el panel del sistema (a la derecha) con clic: almacenamiento, programas de inicio, actualizaciones, cuenta y pantalla.",
                "Ojo con los atajos peligrosos: no quites el antivirus del inicio ni hagas administradora a la persona. Avísale antes de reiniciar su PC.",
            }),
            "codigo" => ("Cómo arreglar un programa", new[]
            {
                "Pulsa «Ejecutar». Si se cae, la última línea del error dice QUÉ pasó y «line N» dice DÓNDE (la línea queda en rojo).",
                "Si no se cae pero el resultado no cuadra, pulsa «Correr pruebas»: cada prueba que falla explica qué número salió mal.",
                "Mira los datos: a la izquierda están los CSV y las tablas de la base. Compara nombres, separadores y formatos.",
                "Haz clic en una línea para reescribirla y vuelve a ejecutar. Repite hasta que pasen las cinco pruebas.",
            }),
            _ => ("Cómo revisar una computadora", new[]
            {
                "Primero enciéndela y observa: luces, ventiladores, pitidos y lo que dice el monitor.",
                "Antes de tocar piezas, desenchúfala (cable de corriente, atrás). Luego quita la tapa lateral.",
                "Gira la torre con el botón derecho y haz clic en cada pieza: memorias, disipador, disco, pila, fuente.",
                "Usa las herramientas del banco (fuente, memoria, S.M.A.R.T., temperatura) y entra a la BIOS si da imagen.",
            }),
        };
        _guiaPasos.AddChild(Tema.Etiqueta(titulo, 20, Tema.Bold));
        for (var i = 0; i < pasos.Length; i++) _guiaPasos.AddChild(Tema.Parrafo($"{i + 1}. {pasos[i]}", 15, null, null, 420));
        _guiaPasos.AddChild(Tema.Parrafo("Cuando creas que está arreglado, usa «Probar si funciona» y después «Cerrar ticket».", 14, null, Tema.Suave, 420));
        var ok = Tema.Primario("Entendido");
        var equipo = T.Equipo;
        ok.Pressed += () =>
        {
            _guia.Visible = false;
            if (!S.GuiasVistas.Contains(equipo)) { S.GuiasVistas.Add(equipo); Guardar(); }
        };
        _guiaPasos.AddChild(ok);
    }

    public void Cerrar()
    {
        if (!Abierto) return;
        _raiz.Visible = false;
        Guardar();
        Salir?.Invoke();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Abierto && e.IsActionPressed(Entradas.Pausa) && !e.IsEcho())
        {
            GetViewport().SetInputAsHandled();
            Cerrar();
        }
    }

    // ---------- acciones ----------

    /// <summary>Hace una acción del catálogo sobre el equipo y muestra el resultado.</summary>
    public ResultadoAccion Hacer(string accion, Dictionary<string, string>? p = null)
    {
        if (T is null) return new(false, "");
        var r = Motor.Ejecutar(T, accion, p, S, S.Dia, S.Minuto);
        var texto = r.Mensaje;
        if (r.Advertencia is not null) texto += "\n⚠ " + r.Advertencia;
        if (r.FaltaRepuesto) texto += " (También puedes pedirlo aquí abajo, en «Herramientas».)";
        Mensaje(texto, !r.Ok || r.Advertencia is not null);
        Sonar(r.Ok ? "clic" : "error");
        Guardar();
        Pintar();
        return r;
    }

    /// <summary>Usar una herramienta que solo observa (ping, página de prueba...): queda en la bitácora.</summary>
    public void Observar(string que, string resultado, bool aviso = false)
    {
        if (T is null) return;
        Motor.AnotarDiagnostico(T, que + (resultado.Length < 140 && !resultado.Contains('\n') ? " → " + resultado : ""), S.Dia, S.Minuto);
        Mensaje(resultado, aviso);
        Guardar();
        Pintar();
    }

    public void Mensaje(string texto, bool aviso)
    {
        _msg.Text = texto;
        _msgCaja.AddThemeStyleboxOverride("panel", Tema.Caja(aviso ? Color.FromHtml("#fff0d6") : Color.FromHtml("#e2f3ea"), 0, null, 0, 10));
        _msgCaja.Visible = texto != "";
    }

    public void Sonar(string que)
    {
        var m = GetParent() as Main;
        m?.Sonido.Efecto(que switch { "error" => "pitido", "ok" => "exito", _ => "teclado" }, que switch { "error" => -24, "ok" => -14, _ => -22 });
    }

    public void Probar()
    {
        if (T is null) return;
        var v = Motor.Verificar(T);
        var texto = v.Funciona
            ? "Probaste lo que reportó el usuario y ahora funciona. Ya puedes cerrar el ticket."
            : "Todavía no funciona: " + v.Problemas[0];
        Motor.AnotarDiagnostico(T, "Prueba del técnico: " + (v.Funciona ? "funciona" : v.Problemas[0]), S.Dia, S.Minuto);
        Mensaje(texto, !v.Funciona);
        Sonar(v.Funciona ? "ok" : "error");
        Guardar();
        Pintar();
    }

    public void CerrarTicket()
    {
        if (T is null) return;
        var r = Motor.Cerrar(T, S, S.Dia, S.Minuto);
        var texto = r.Mensaje + (r.Xp > 0 ? $"  +{r.Xp} XP y +{r.Puntos} puntos de soporte." : "");
        if (r.Cerrado && r.Funciona)
        {
            Sonar("ok");
            texto += $"\nCausa: {string.Join(" ", T.Fallas.Select(f => MesaAyuda.Cat.Falla(f).Causa))}";
        }
        else Sonar("error");
        Mensaje(texto, !r.Funciona);
        Guardar();
        Pintar();
    }

    void Guardar()
    {
        Juego.I.Guardar();
        Cambio?.Invoke();
    }

    // ---------- pintar ----------

    public void Pintar()
    {
        if (T is null) return;
        var t = T;
        _titulo.Text = $"{t.Id} · {t.EquipoNombre}";
        _sub.Text = $"{t.Solicitante} ({t.Puesto}, {t.Departamento}) · {t.Ubicacion} · Prioridad {MesaAyuda.Prioridad(t.Prioridad).ToLower()} · {MesaAyuda.Plazo(t, S)}";
        _sintomas.Text = $"«{t.Sintomas}»";
        _estado.Text = $"{Ticket.Nombre(t.Estado)} · {Jornada.Hora(S.Minuto)}";
        _cerrar.Disabled = !t.Abierto;
        _vista?.QueueRedraw();
        _vista?.Refrescar();
        PintarHerramientas();
        PintarAcciones();
        PintarBitacora();
        PintarPistas();
    }

    static void Vaciar(Container c) { foreach (var n in c.GetChildren()) { c.RemoveChild(n); n.QueueFree(); } }

    public static Label Titulo(string t) => Tema.Etiqueta(t, 16, Tema.Bold);

    void PintarHerramientas()
    {
        Vaciar(_herr);
        _vista?.Herramientas(_herr);
        // repuestos (siempre a mano)
        _herr.AddChild(new HSeparator());
        _herr.AddChild(Titulo("Almacén"));
        var flujo = new HFlowContainer();
        flujo.AddThemeConstantOverride("h_separation", 10);
        foreach (var (k, r) in MesaAyuda.Cat.Repuestos)
            flujo.AddChild(Tema.Etiqueta($"{r.Nombre}: {S.Stock(k)}", 13, null, S.Stock(k) == 0 ? Tema.Aviso : Tema.Suave));
        _herr.AddChild(flujo);
        var fila = new HBoxContainer();
        fila.AddThemeConstantOverride("separation", 8);
        var op = new OptionButton();
        foreach (var (k, r) in MesaAyuda.Cat.Repuestos) { op.AddItem(r.Nombre); op.SetItemMetadata(op.ItemCount - 1, k); }
        fila.AddChild(op);
        var pedir = new Button { Text = "Pedir repuesto" };
        pedir.Pressed += () =>
        {
            var item = op.GetItemMetadata(op.Selected).AsString();
            var p = Motor.Pedir(S, item, S.Dia, S.Minuto, T);
            Mensaje($"Pedido hecho. Llega a las {Jornada.Hora(p.LlegaMin)}" + (p.LlegaDia != S.Dia ? " del día siguiente." : "."), false);
            Guardar();
            Pintar();
        };
        fila.AddChild(pedir);
        _herr.AddChild(fila);
    }

    void PintarAcciones()
    {
        Vaciar(_acciones);
        if (T is null) return;
        _acciones.AddChild(Tema.Parrafo("Todo lo que se puede hacer con este equipo. En el dibujo de la izquierda puedes hacer lo mismo directamente sobre cada pieza.", 13, null, Tema.Suave));
        foreach (var a in Motor.Acciones(T.Equipo))
        {
            if (a.Diagnostico) continue;
            var caja = new PanelContainer();
            caja.AddThemeStyleboxOverride("panel", Tema.Caja(Colors.White, 8, Tema.Linea, 1, 8));
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 4);
            caja.AddChild(v);
            var plantilla = E.Sustituir(a.Nombre, a.Parametros.Keys.ToDictionary(k => k, _ => "…"));
            v.AddChild(Tema.Parrafo(plantilla, 14));
            var fila = new HFlowContainer();
            fila.AddThemeConstantOverride("h_separation", 6);
            var lectores = new Dictionary<string, Func<string>>();
            foreach (var p in a.Parametros.Keys)
            {
                var ops = a.Opciones(p);
                if (ops is not null)
                {
                    var o = new OptionButton { TooltipText = p };
                    foreach (var x in ops) o.AddItem(x);
                    fila.AddChild(o);
                    lectores[p] = () => o.GetItemText(o.Selected);
                }
                else
                {
                    var le = new LineEdit { PlaceholderText = p + (a.TipoLibre(p) == "ip" ? " (ej. 192.168.1.20)" : ""), CustomMinimumSize = new Vector2(a.TipoLibre(p) == "numero" ? 70 : 150, 0) };
                    fila.AddChild(le);
                    lectores[p] = () => le.Text;
                }
            }
            var hacer = new Button { Text = "Hacer" };
            var id = a.Id;
            hacer.Pressed += () => Hacer(id, lectores.ToDictionary(x => x.Key, x => x.Value()));
            fila.AddChild(hacer);
            v.AddChild(fila);
            _acciones.AddChild(caja);
        }
    }

    void PintarBitacora()
    {
        Vaciar(_bitacora);
        if (T is null) return;
        _bitacora.AddChild(Titulo("Tu diagnóstico"));
        _bitacora.AddChild(Tema.Parrafo("Anota con tus palabras cuál crees que es la causa. Queda en el ticket.", 13, null, Tema.Suave));
        var fila = new HBoxContainer();
        _diag ??= new LineEdit();
        if (_diag.GetParent() is Node viejo) viejo.RemoveChild(_diag);
        _diag.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _diag.PlaceholderText = "Ej.: el cable del proveedor estaba en un puerto LAN";
        fila.AddChild(_diag);
        var anotar = new Button { Text = "Anotar" };
        anotar.Pressed += () =>
        {
            if (_diag.Text.Trim() == "" || T is null) return;
            T.Anotar(S.Dia, S.Minuto, "nota", "Diagnóstico del técnico: " + _diag.Text.Trim());
            _diag.Text = "";
            Guardar();
            Pintar();
        };
        fila.AddChild(anotar);
        _bitacora.AddChild(fila);
        if (T.Diagnostico != "")
        {
            _bitacora.AddChild(Titulo("Resultado del diagnóstico"));
            _bitacora.AddChild(Tema.Parrafo(T.Diagnostico, 14));
        }
        _bitacora.AddChild(Titulo("Bitácora del ticket"));
        foreach (var h in Enumerable.Reverse(T.Historial).Take(40))
        {
            var f = new HBoxContainer();
            f.AddThemeConstantOverride("separation", 8);
            f.AddChild(Tema.Etiqueta(Jornada.Hora(h.Minuto), 12, Tema.SemiBold, Tema.Suave));
            f.AddChild(Tema.Parrafo(h.Texto, 13, null, h.Tipo == "advertencia" ? Tema.Aviso : h.Tipo == "estado" ? Tema.Azul : Tema.Tinta));
            _bitacora.AddChild(f);
        }
    }

    void PintarPistas()
    {
        Vaciar(_pistas);
        if (T is null) return;
        var pistas = T.Fallas.SelectMany(f => MesaAyuda.Cat.Falla(f).Pistas).ToList();
        var vistas = _pistasVistas.GetValueOrDefault(T.Id);
        if (!S.Aprendizaje)
        {
            _pistas.AddChild(Tema.Parrafo("Las pistas están disponibles en el modo aprendizaje (se activa en el Help Desk).", 14, null, Tema.Suave));
            return;
        }
        _pistas.AddChild(Tema.Parrafo("Pide pistas solo si te trabas: primero mira, prueba y piensa qué tramo falla.", 13, null, Tema.Suave));
        for (var i = 0; i < Math.Min(vistas, pistas.Count); i++)
            _pistas.AddChild(Tema.Parrafo($"{i + 1}. {E.Sustituir(pistas[i])}", 15));
        if (vistas < pistas.Count)
        {
            var b = new Button { Text = vistas == 0 ? "Dame una pista" : "Otra pista" };
            b.Pressed += () => { _pistasVistas[T.Id] = vistas + 1; PintarPistas(); };
            _pistas.AddChild(b);
        }
        else _pistas.AddChild(Tema.Parrafo("No hay más pistas. Revisa la bitácora: lo que ya probaste también te dice mucho.", 13, null, Tema.Suave));
    }

    // ---------- utilidades para las vistas ----------

    public static Button Boton(string texto, Action a, string? tip = null)
    {
        var b = new Button { Text = texto, TooltipText = tip ?? "" };
        b.AddThemeFontSizeOverride("font_size", 14);
        b.Pressed += a;
        return b;
    }

    public static HFlowContainer Fila(params Control[] hijos)
    {
        var f = new HFlowContainer();
        f.AddThemeConstantOverride("h_separation", 6);
        f.AddThemeConstantOverride("v_separation", 6);
        foreach (var h in hijos) f.AddChild(h);
        return f;
    }

    public static Label Consola(string texto)
    {
        var l = Tema.Parrafo(texto, 13, Tema.Mono, Tema.CodigoTinta);
        return l;
    }

    /// <summary>Consola de registros: con «Lectura de registros», los errores en rojo y las advertencias en ámbar.</summary>
    public static Control ConsolaLog(string texto)
    {
        if (Juego.I.Hab("lectura_logs") <= 0) return Consola(texto);
        var r = Tema.Rico(string.Join("\n", texto.Split('\n').Select(ColorLog)), 13);
        r.AddThemeFontOverride("normal_font", Tema.Mono);
        r.AddThemeColorOverride("default_color", Tema.CodigoTinta);
        r.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        r.Name = "ConsolaLog";
        return r;
    }

    public static string ColorLog(string linea) => Habilidades.Gravedad(linea) switch
    {
        2 => $"[color=#ff8a80]{Bb.Esc(linea)}[/color]",
        1 => $"[color=#ffd180]{Bb.Esc(linea)}[/color]",
        _ => Bb.Esc(linea),
    };

    /// <summary>
    /// Entrada de una terminal. Con «Historial de comandos», flecha arriba/abajo recorre los comandos ya usados
    /// y Tab completa con los comandos conocidos o el historial.
    /// </summary>
    public static LineEdit EntradaTerminal(string ejemplo, List<string> historial, IEnumerable<string> conocidos, Action<string> enviar)
    {
        var entrada = new LineEdit { PlaceholderText = ejemplo, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        entrada.AddThemeFontOverride("font", Tema.Mono);
        var pos = historial.Count;
        entrada.TextSubmitted += t =>
        {
            t = t.Trim();
            if (t == "") return;
            if (historial.Count == 0 || historial[^1] != t) historial.Add(t);
            while (historial.Count > 50) historial.RemoveAt(0);
            pos = historial.Count;
            enviar(t);
        };
        entrada.GuiInput += ev =>
        {
            if (ev is not InputEventKey { Pressed: true } k || Juego.I.Hab("historial") <= 0) return;
            if (k.Keycode == Key.Up && historial.Count > 0) { pos = Math.Max(0, pos - 1); Poner(entrada, historial[pos]); entrada.AcceptEvent(); }
            else if (k.Keycode == Key.Down && historial.Count > 0) { pos = Math.Min(historial.Count, pos + 1); Poner(entrada, pos == historial.Count ? "" : historial[pos]); entrada.AcceptEvent(); }
            else if (k.Keycode == Key.Tab && entrada.Text.Trim() != "")
            {
                var t = entrada.Text;
                var op = historial.AsEnumerable().Reverse().Concat(conocidos).FirstOrDefault(c => c.StartsWith(t, StringComparison.OrdinalIgnoreCase) && c.Length > t.Length);
                if (op is not null) Poner(entrada, op);
                entrada.AcceptEvent();
            }
        };
        return entrada;
    }

    static void Poner(LineEdit e, string t) { e.Text = t; e.CaretColumn = t.Length; }

    public static PanelContainer CajaConsola(Control dentro)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.CodigoFondo, 8, null, 0, 10));
        p.AddChild(dentro);
        return p;
    }
}
