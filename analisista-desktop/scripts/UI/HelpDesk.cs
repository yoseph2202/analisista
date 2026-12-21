using System;
using System.Collections.Generic;
using System.Linq;
using Analisista.Core.Soporte;
using Analisista.Game;
using Godot;

namespace Analisista.UI;

/// <summary>
/// Fase 7.2: aplicación Help Desk de la computadora del jugador. Lista los tickets (abiertos o todos), muestra
/// cada uno completo (identificador, solicitante, departamento, ubicación, equipo, síntomas, prioridad, plazo,
/// estado, historial, recompensa y resultado del diagnóstico), y permite tomarlo, ir al equipo, pedir
/// repuestos y cerrarlo. También el inventario del almacén, la experiencia por especialidad y la reputación.
/// </summary>
public partial class HelpDesk : HBoxContainer
{
    /// <summary>El jugador quiere ir al equipo del ticket (lugar de la oficina).</summary>
    public event Action<string>? IrAlEquipo;
    public event Action? Cambio;

    ItemList _lista = null!;
    VBoxContainer _detalle = null!;
    Label _resumen = null!, _reloj = null!;
    CheckButton _todos = null!, _aprendizaje = null!;
    string? _sel;
    bool _verInventario;

    static DatosSoporte S => MesaAyuda.Datos;
    static MotorIncidentes Motor => MesaAyuda.Motor;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;
        // columna izquierda: lista
        var izq = new PanelContainer { CustomMinimumSize = new Vector2(310, 0) };
        izq.AddThemeStyleboxOverride("panel", Tema.Caja(Tema.Chip, 0, null, 0, 12));
        var iv = new VBoxContainer();
        iv.AddThemeConstantOverride("separation", 8);
        izq.AddChild(iv);
        iv.AddChild(Tema.Etiqueta("Mesa de ayuda", 20, Tema.Bold));
        _reloj = Tema.Etiqueta("", 13, Tema.SemiBold, Tema.Azul);
        iv.AddChild(_reloj);
        _resumen = Tema.Parrafo("", 13, null, Tema.Suave);
        iv.AddChild(_resumen);
        _todos = new CheckButton { Text = "Ver también resueltos" };
        _todos.AddThemeFontSizeOverride("font_size", 13);
        _todos.Toggled += _ => Pintar();
        iv.AddChild(_todos);
        _lista = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 160), AllowReselect = true, SameColumnWidth = true };
        _lista.AddThemeFontSizeOverride("font_size", 14);
        _lista.ItemSelected += i => { _verInventario = false; _sel = _lista.GetItemMetadata((int)i).AsString(); PintarDetalle(); };
        iv.AddChild(_lista);
        var inv = new Button { Text = "Almacén, experiencia y reputación" };
        inv.AddThemeFontSizeOverride("font_size", 14);
        inv.Pressed += () => { _verInventario = true; _lista.DeselectAll(); PintarDetalle(); };
        iv.AddChild(inv);
        _aprendizaje = new CheckButton { Text = "Modo aprendizaje (sin plazos)", ButtonPressed = true, TooltipText = "Sin plazos ni presión: al cerrar, te explica qué falta." };
        _aprendizaje.AddThemeFontSizeOverride("font_size", 13);
        _aprendizaje.Toggled += on => { S.Aprendizaje = on; Juego.I.Guardar(); Pintar(); Cambio?.Invoke(); };
        iv.AddChild(_aprendizaje);
        AddChild(izq);
        // derecha: detalle
        var scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var m = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var (k, v) in new[] { ("margin_left", 20), ("margin_right", 20), ("margin_top", 16), ("margin_bottom", 16) }) m.AddThemeConstantOverride(k, v);
        _detalle = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _detalle.AddThemeConstantOverride("separation", 10);
        m.AddChild(_detalle);
        scroll.AddChild(m);
        AddChild(scroll);
        Pintar();
    }

    public void Seleccionar(string? id) { _sel = id; _verInventario = false; Pintar(); }

    public void Pintar()
    {
        if (!IsInsideTree()) return;
        var s = S;
        _aprendizaje.SetPressedNoSignal(s.Aprendizaje);
        _reloj.Text = $"Día {s.Dia} · {Jornada.Hora(s.Minuto)} · {s.Cargo}";
        _resumen.Text = $"{s.Abiertos.Count()} abiertos · {s.Tickets.Count(t => t.Cerrado)} resueltos · {s.Puntos} puntos de soporte";
        _lista.Clear();
        var tickets = s.Tickets.Where(t => _todos.ButtonPressed || t.Abierto)
            .OrderByDescending(t => t.Abierto).ThenByDescending(t => MesaAyuda.Orden(t.Prioridad)).ThenByDescending(t => t.Id).ToList();
        // habilidad «Priorizar»: primero lo más urgente (prioridad y tiempo que queda) y una ★ en el que conviene atender
        var urgente = Juego.I.Hab("priorizar") > 0 ? Analisista.Core.Habilidades.MasUrgente(s) : null;
        if (Juego.I.Hab("priorizar") > 0)
        {
            var orden = Analisista.Core.Habilidades.Urgencia(s).ToList();
            tickets = orden.Concat(tickets.Where(t => !orden.Contains(t))).Where(t => _todos.ButtonPressed || t.Abierto).ToList();
        }
        foreach (var t in tickets)
        {
            var i = _lista.AddItem($"{(t == urgente ? "★ " : "")}{t.Id} · {MesaAyuda.Prioridad(t.Prioridad)} · {Ticket.Nombre(t.Estado)}\n{t.EquipoNombre}");
            _lista.SetItemMetadata(i, t.Id);
            _lista.SetItemCustomFgColor(i, !t.Abierto ? Tema.Suave : t.Prioridad switch { "critica" => Color.FromHtml("#b3261e"), "alta" => Tema.Aviso, _ => Tema.Tinta });
            if (t.Id == _sel && !_verInventario) _lista.Select(i);
        }
        if (_sel is null && !_verInventario && tickets.Count > 0) { _sel = tickets[0].Id; _lista.Select(0); }
        PintarDetalle();
    }

    void Limpiar() { foreach (var n in _detalle.GetChildren()) { _detalle.RemoveChild(n); n.QueueFree(); } }

    static Control Chip(string texto, Color fondo, Color tinta)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Tema.Caja(fondo, 12, null, 0, 10));
        p.AddChild(Tema.Etiqueta(texto, 13, Tema.SemiBold, tinta));
        return p;
    }

    void Campo(GridContainer g, string nombre, string valor)
    {
        g.AddChild(Tema.Etiqueta(nombre, 13, Tema.SemiBold, Tema.Suave));
        g.AddChild(Tema.Parrafo(valor, 14));
    }

    void PintarDetalle()
    {
        Limpiar();
        if (_verInventario) { PintarAlmacen(); return; }
        var s = S;
        var t = _sel is null ? null : s.Buscar(_sel);
        if (t is null)
        {
            _detalle.AddChild(Tema.Etiqueta("No hay tickets", 22, Tema.Bold));
            _detalle.AddChild(Tema.Parrafo(s.VioIntro ? "Cuando alguien reporte un problema, aparecerá aquí." : "Habla con Patricia, en Soporte técnico (al fondo del pasillo), para empezar.", 15, null, Tema.Suave));
            return;
        }
        _detalle.AddChild(Tema.Parrafo($"{t.Id} · {t.EquipoNombre}", 22, Tema.Bold));
        var chips = new HFlowContainer();
        chips.AddThemeConstantOverride("h_separation", 6);
        chips.AddThemeConstantOverride("v_separation", 6);
        var colPri = t.Prioridad switch { "critica" => Color.FromHtml("#fde2e0"), "alta" => Color.FromHtml("#fff0d6"), _ => Tema.Chip };
        chips.AddChild(Chip("Prioridad " + MesaAyuda.Prioridad(t.Prioridad).ToLower(), colPri, Tema.Tinta));
        chips.AddChild(Chip(Ticket.Nombre(t.Estado), t.Abierto ? Color.FromHtml("#e2eefc") : Color.FromHtml("#dff3e8"), Tema.Tinta));
        chips.AddChild(Chip($"Objetivo: {t.ObjetivoMin} min · {MesaAyuda.Plazo(t, s)}", Tema.Chip, t.FueraDePlazo ? Tema.Aviso : Tema.Suave));
        chips.AddChild(Chip($"Recompensa: {t.Recompensa.Xp} XP · {t.Recompensa.Puntos} pts", Tema.Chip, Tema.Ok));
        if (Juego.I.Hab("priorizar") > 0 && Analisista.Core.Habilidades.MasUrgente(s) == t) chips.AddChild(Chip("★ Atiende este primero", Color.FromHtml("#efe9ff"), Color.FromHtml("#5a3fd1")));
        _detalle.AddChild(chips);

        var g = new GridContainer { Columns = 2 };
        g.AddThemeConstantOverride("h_separation", 14);
        g.AddThemeConstantOverride("v_separation", 6);
        Campo(g, "Solicitante", t.Solicitante);
        Campo(g, "Departamento", t.Departamento);
        Campo(g, "Puesto", t.Puesto);
        Campo(g, "Ubicación del equipo", t.Ubicacion);
        Campo(g, "Equipo afectado", t.EquipoNombre);
        Campo(g, "Especialidad", MesaAyuda.Cat.Especialidades.GetValueOrDefault(t.Especialidad, t.Especialidad));
        _detalle.AddChild(g);

        var sint = new PanelContainer();
        sint.AddThemeStyleboxOverride("panel", Tema.Caja(Color.FromHtml("#fff8e6"), 10, Color.FromHtml("#f0d9a8"), 1, 14));
        var sv = new VBoxContainer();
        sv.AddChild(Tema.Etiqueta("Lo que reporta", 13, Tema.SemiBold, Tema.Aviso));
        sv.AddChild(Tema.Parrafo($"«{t.Sintomas}»", 16));
        sint.AddChild(sv);
        _detalle.AddChild(sint);

        var botones = new HFlowContainer();
        botones.AddThemeConstantOverride("h_separation", 8);
        botones.AddThemeConstantOverride("v_separation", 8);
        if (t.Estado == EstadoTicket.Nuevo)
        {
            var tomar = Tema.Primario("Tomar el ticket");
            tomar.Pressed += () => { t.Cambiar(EstadoTicket.Asignado, s.Dia, s.Minuto, "lo tomaste tú"); Guardar(); };
            botones.AddChild(tomar);
        }
        if (t.Abierto)
        {
            var ir = t.Estado == EstadoTicket.Nuevo ? new Button { Text = "Ir al equipo" } : Tema.Primario("Ir al equipo");
            ir.Pressed += () =>
            {
                if (t.Estado is EstadoTicket.Nuevo) t.Cambiar(EstadoTicket.Asignado, s.Dia, s.Minuto, "lo tomaste tú");
                if (t.Estado is EstadoTicket.Reabierto) t.Cambiar(EstadoTicket.Asignado, s.Dia, s.Minuto, "lo retomaste");
                Guardar();
                IrAlEquipo?.Invoke(t.Lugar);
            };
            botones.AddChild(ir);
            var cerrar = new Button { Text = "Cerrar ticket" };
            cerrar.Pressed += () =>
            {
                var r = Motor.Cerrar(t, s, s.Dia, s.Minuto);
                _mensaje = r.Mensaje + (r.Xp > 0 ? $"  +{r.Xp} XP, +{r.Puntos} puntos." : "");
                if (r.Funciona && r.Cerrado) Juego.I.Guardar();
                Guardar();
            };
            botones.AddChild(cerrar);
        }
        _detalle.AddChild(botones);
        if (_mensaje is not null)
        {
            var aviso = new PanelContainer();
            aviso.AddThemeStyleboxOverride("panel", Tema.Caja(_mensaje.StartsWith("¡") || _mensaje.StartsWith("Resuelto") ? Color.FromHtml("#dff3e8") : Color.FromHtml("#fff0d6"), 10, null, 0, 12));
            aviso.AddChild(Tema.Parrafo(_mensaje, 15));
            _detalle.AddChild(aviso);
            _mensaje = null;
        }
        if (t.Abierto)
        {
            var rep = new HBoxContainer();
            rep.AddThemeConstantOverride("separation", 8);
            rep.AddChild(Tema.Etiqueta("Pedir repuesto:", 14, null, Tema.Suave));
            var op = new OptionButton();
            op.AddThemeFontSizeOverride("font_size", 14);
            foreach (var (k, r) in MesaAyuda.Cat.Repuestos) { op.AddItem($"{r.Nombre} (hay {s.Stock(k)})"); op.SetItemMetadata(op.ItemCount - 1, k); }
            rep.AddChild(op);
            var pedir = new Button { Text = "Pedir" };
            pedir.Pressed += () =>
            {
                var item = op.GetItemMetadata(op.Selected).AsString();
                var p = Motor.Pedir(s, item, s.Dia, s.Minuto, t);
                _mensaje = $"Pedido hecho. Llega a las {Jornada.Hora(p.LlegaMin)}" + (p.LlegaDia != s.Dia ? " del día siguiente." : ".");
                Guardar();
            };
            rep.AddChild(pedir);
            _detalle.AddChild(rep);
        }
        if (t.Diagnostico != "")
        {
            _detalle.AddChild(Tema.Etiqueta("Resultado del diagnóstico", 16, Tema.Bold));
            _detalle.AddChild(Tema.Parrafo(t.Diagnostico, 14));
        }
        _detalle.AddChild(Tema.Etiqueta("Historial", 16, Tema.Bold));
        foreach (var h in Enumerable.Reverse(t.Historial))
        {
            var fila = new HBoxContainer();
            fila.AddThemeConstantOverride("separation", 10);
            fila.AddChild(Tema.Etiqueta($"Día {h.Dia} · {Jornada.Hora(h.Minuto)}", 12, Tema.SemiBold, Tema.Suave));
            fila.AddChild(Tema.Parrafo(h.Texto, 13, null, h.Tipo == "advertencia" ? Tema.Aviso : h.Tipo == "estado" ? Tema.Azul : Tema.Tinta));
            _detalle.AddChild(fila);
        }
    }

    string? _mensaje;

    void PintarAlmacen()
    {
        var s = S;
        _detalle.AddChild(Tema.Etiqueta("Almacén de repuestos", 22, Tema.Bold));
        var g = new GridContainer { Columns = 3 };
        g.AddThemeConstantOverride("h_separation", 16);
        g.AddThemeConstantOverride("v_separation", 6);
        foreach (var (k, r) in MesaAyuda.Cat.Repuestos)
        {
            g.AddChild(Tema.Etiqueta(r.Nombre, 14));
            g.AddChild(Tema.Etiqueta(s.Stock(k).ToString(), 14, Tema.SemiBold, s.Stock(k) == 0 ? Tema.Aviso : Tema.Tinta));
            var b = new Button { Text = "Pedir 1" };
            b.AddThemeFontSizeOverride("font_size", 13);
            var item = k;
            b.Pressed += () => { Motor.Pedir(s, item, s.Dia, s.Minuto); Guardar(); _verInventario = true; PintarDetalle(); };
            g.AddChild(b);
        }
        _detalle.AddChild(g);
        if (s.Pedidos.Count > 0)
        {
            _detalle.AddChild(Tema.Etiqueta("Pedidos en camino", 16, Tema.Bold));
            foreach (var p in s.Pedidos)
                _detalle.AddChild(Tema.Etiqueta($"{MesaAyuda.Cat.Repuestos.GetValueOrDefault(p.Item)?.Nombre ?? p.Item} · llega a las {Jornada.Hora(p.LlegaMin)}" + (p.LlegaDia != s.Dia ? " (mañana)" : ""), 14));
        }
        _detalle.AddChild(Tema.Etiqueta("Experiencia por especialidad", 16, Tema.Bold));
        foreach (var (k, nombre) in MesaAyuda.Cat.Especialidades)
        {
            var xp = s.Xp.GetValueOrDefault(k);
            var n = s.Nivel(k);
            var sig = n + 1 < DatosSoporte.Niveles.Length ? DatosSoporte.Niveles[n + 1].xp : xp;
            var fila = new HBoxContainer();
            fila.AddThemeConstantOverride("separation", 10);
            fila.AddChild(Tema.Etiqueta($"{nombre}: {DatosSoporte.Niveles[n].nombre}", 14, Tema.SemiBold));
            var barra = new ProgressBar { MinValue = 0, MaxValue = Math.Max(1, sig), Value = xp, ShowPercentage = false, CustomMinimumSize = new Vector2(160, 14), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            fila.AddChild(barra);
            fila.AddChild(Tema.Etiqueta($"{xp} XP", 13, null, Tema.Suave));
            _detalle.AddChild(fila);
        }
        _detalle.AddChild(Tema.Etiqueta("Reputación por departamento", 16, Tema.Bold));
        foreach (var d in MesaAyuda.Cat.Empleados.Select(x => x.Departamento).Distinct())
            _detalle.AddChild(Tema.Etiqueta($"{d}: {s.Rep(d)} / 100", 14));
        if (s.Evaluaciones.Count > 0)
        {
            var ev = s.Evaluaciones[^1];
            _detalle.AddChild(Tema.Etiqueta($"Evaluación del día {ev.Dia}", 16, Tema.Bold));
            _detalle.AddChild(Tema.Parrafo($"Resueltos: {ev.Resueltos} ({ev.ATiempo} a tiempo) · Reabiertos: {ev.Reabiertos} · Pendientes: {ev.Pendientes}. {ev.Nota}", 14));
        }
    }

    void Guardar()
    {
        Juego.I.Guardar();
        Pintar();
        Cambio?.Invoke();
    }
}
