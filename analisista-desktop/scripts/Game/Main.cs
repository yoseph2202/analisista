using System.Collections.Generic;
using System.Linq;
using Analisista.Core;
using Analisista.UI;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Escena principal: arma la oficina, el jugador, las personas y las pantallas, y coordina el flujo
/// del juego (hablar con Carla → recibir misión → ir a la computadora → resolver → volver a la oficina).
/// </summary>
public partial class Main : Node3D
{
    public Oficina Oficina { get; private set; } = null!;
    public Jugador Yo { get; private set; } = null!;
    public Hud Hud { get; private set; } = null!;
    public DialogoUI Dialogo { get; private set; } = null!;
    public Escritorio Pc { get; private set; } = null!;
    public MenuPausa Pausa { get; private set; } = null!;
    public Bienvenida Bienvenida { get; private set; } = null!;
    public readonly Dictionary<string, Persona> Personas = new();

    public enum Modo { Oficina, Conversando, Sentandose, Computadora, Pausa, Personaje, Taller }
    public Modo Ahora { get; private set; } = Modo.Personaje;
    /// <summary>Objetivo especial de un incidente (Fase 4). Si es null, se usa el del caso.</summary>
    public string? ObjetivoExtra;
    public string? Guia;
    /// <summary>Fase 7: equipo del ticket hacia el que apunta la flecha (si no hay otra guía).</summary>
    public string? GuiaTicket;
    public MesaAyuda Mesa { get; private set; } = null!;

    double _tReloj;

    public override void _Ready()
    {
        Oficina = new Oficina();
        AddChild(Oficina);
        Oficina.Construir();

        Yo = GD.Load<PackedScene>("res://scenes/Player.tscn").Instantiate<Jugador>();
        AddChild(Yo);
        Yo.Teletransportar(Oficina.Inicio, new Vector2(-1, 0), 0);

        // Las personas miran hacia -Z local; rot = PI las hace mirar hacia +Z (como en el HTML)
        foreach (var (clave, pos, rot, sentado) in new[]
                 {
                     ("carla", new Vector3(-5.5f, 0, -4.55f), Mathf.Pi, false),
                     ("diego", new Vector3(5.2f, 0, -3.95f), Mathf.Pi, false),
                     ("rosa", new Vector3(-1.45f, 0, Oficina.Fila2Z - 0.7f), Mathf.Pi, true),
                     ("luis", new Vector3(1.45f, 0, Oficina.Fila2Z - 0.7f), Mathf.Pi, true),
                     ("ana", new Vector3(-3.05f, 0, 2.5f), 0f, true),
                     // Fase 7: soporte técnico y redes
                     ("patricia", new Vector3(-3.0f, 0, 13.9f), 0f, true),
                     ("marco", new Vector3(-7.45f, 0, 13.2f), Mathf.Pi / 2, false),
                     ("julio", new Vector3(4.05f, 0, 15.4f), Mathf.Pi, false),
                     ("milagros", new Vector3(-Oficina.AN - 3.3f, 0, 10.4f), -Mathf.Pi / 2, true),
                 })
        {
            var p = Persona.Crear(clave, pos, rot, sentado);
            p.Objetivo = Yo.Camara;
            Oficina.AddChild(p);
            Personas[clave] = p;
        }

        // piso 4: las personas van dentro del nodo del piso (se ocultan con él)
        foreach (var (clave, pos, rot) in new[]
                 {
                     ("valeria", new Vector3(-4.0f, 0, 1.6f + 0.6f), 0f),
                     ("andres", new Vector3(3.0f, 0, -2.3f + 0.6f), 0f),
                     ("elena", new Vector3(-4.5f, 0, 15.0f), 0f),
                 })
        {
            var p = Persona.Crear(clave, pos, rot, true);
            p.Objetivo = Yo.Camara;
            Oficina.Piso4.AddChild(p);
            Personas[clave] = p;
        }

        Sonido = new Sonidos { Name = "Sonidos" };
        AddChild(Sonido);
        Sonido.Armar(Oficina, Personas, Yo);

        Hud = new Hud();
        AddChild(Hud);
        Dialogo = new DialogoUI { BuscarPersona = k => Personas.GetValueOrDefault(k) };
        AddChild(Dialogo);
        Pc = new Escritorio();
        AddChild(Pc);
        Pausa = new MenuPausa();
        AddChild(Pausa);
        Inc = new Incidentes { M = this, Name = "Incidentes" };
        AddChild(Inc);
        Rutina = new Rutinas { M = this, Quien = Personas["diego"], Name = "Rutinas" };
        AddChild(Rutina);
        ArmarVidas();
        Yo.AddToGroup("caminantes");
        Mesa = new MesaAyuda { M = this, Name = "MesaAyuda" };
        AddChild(Mesa);
        Pc.HD.IrAlEquipo += lugar => { GuiaTicket = lugar; VolverDeLaComputadora(); };
        Pc.HD.Cambio += Mesa.PintarTablero;
        Taller = new UI.Taller { Name = "Taller" };
        AddChild(Taller);
        Taller.Salir += () => { CambiarModo(Modo.Oficina); ActualizarObjetivo(); };
        Taller.Cambio += () => { Mesa.PintarTablero(); Mesa.PintarEquipos(); ActualizarObjetivo(); RevisarDepartamentos(); };
        Mesa.Cambio += () => { Mesa.PintarEquipos(); if (Pc.Abierto) Pc.HD.Pintar(); if (Taller.Abierto) Taller.Pintar(); ActualizarObjetivo(); RevisarDepartamentos(); };
        Bienvenida = new Bienvenida();
        AddChild(Bienvenida);

        Yo.Usar += Usar;
        Yo.ApuntaCambio += k => Hud.Apuntando(k);
        Hud.Entrar += () => CambiarModo(Modo.Oficina);
        Hud.IrDirecto += IrDirecto;
        Pausa.Continuar += () => CambiarModo(Modo.Oficina);
        Pausa.IrDirecto += k => { CambiarModo(Modo.Oficina); IrDirecto(k); };
        Pausa.MiPersonaje += () => { Pausa.Cerrar(); AbrirPersonaje(); };
        Pausa.AjustesCambiaron += AplicarAjustes;
        Pc.VolverOficina += VolverDeLaComputadora;
        Pc.MiPersonaje += AbrirPersonaje;
        Bienvenida.Listo += () => { Hud.PintarMarcador(); if (Pc.Abierto) { Ahora = Modo.Computadora; return; } IrAOficina(); };

        AplicarAjustes();
        Oficina.PintarPizarra(Juego.I.Casos, Juego.I.E);
        Oficina.ActualizarReloj();
        Mesa.PintarTablero(); PintarIndicadores(); PintarReunion();
        Juego.I.MarcadorCambio += RevisarHabilidades;
        Mesa.PintarEquipos();
        _ = Juego.I.Python.Iniciar();   // Python se prepara en segundo plano mientras caminas

        if (Juego.I.E.Jugador is null) AbrirPersonaje();
        else IrAOficina(primeraVez: true);

        if (OS.GetCmdlineUserArgs().Contains("--prueba")) AddChild(new PruebaHumo());
        if (OS.GetCmdlineUserArgs().Contains("--prueba-ui")) AddChild(new PruebaUi { M = this });
    }

    /// <summary>Fase 7.1: Marco (soporte) y Julio (redes) se mueven entre oficinas con navegación.</summary>
    public readonly Dictionary<string, VidaOficina> Vidas = new();

    void ArmarVidas()
    {
        VidaOficina Vida(string quien, ulong semilla)
        {
            var v = new VidaOficina { M = this, Quien = Personas[quien], Name = "Vida_" + quien, Semilla = semilla, Activa = !OS.GetCmdlineUserArgs().Contains("--prueba") };
            Vidas[quien] = v;
            return v;
        }
        var marco = Vida("marco", 31);
        marco.Agenda.Add(new("trabajar en el banco de pruebas", new(-7.45f, 0, 13.2f), Mathf.Pi / 2, 40, 80));
        marco.Agenda.Add(new("revisar la impresora de soporte", new(-1.0f, 0, 15.6f), Mathf.Pi, 10, 18));
        marco.Agenda.Add(new("consultar a Julio", new(4.05f, 0, 14.25f), Mathf.Pi, 12, 20, "julio"));
        marco.Agenda.Add(new("tomar un café", new(-7.15f, 0, 4.0f), Mathf.Pi / 2, 8, 14));
        marco.Agenda.Add(new("revisar la impresora de datos", new(4.6f, 0, 1.0f), 0, 8, 12));
        var julio = Vida("julio", 47);
        julio.Agenda.Add(new("monitorear la red", new(1.6f, 0, 13.55f), 0, 30, 60));
        julio.Agenda.Add(new("revisar el rack", new(4.05f, 0, 15.4f), Mathf.Pi, 40, 70));
        julio.Agenda.Add(new("coordinar con Patricia", new(-4.0f, 0, 13.9f), -Mathf.Pi / 2, 12, 20, "patricia"));
        AddChild(marco);
        AddChild(julio);
    }

    public void AplicarAjustes()
    {
        Juego.I.Graficos.Aplicar(GetViewport(), Oficina.Ambiente.Environment, Oficina.Sol);
        // sombras de las luces del techo: solo en Alta y Ultra (son 15 luces)
        var conSombras = Juego.I.Graficos.Nivel >= Graficos.Calidad.Alto;
        foreach (var l in Oficina.LucesTecho) l.ShadowEnabled = conSombras;
    }

    void AbrirPersonaje()
    {
        Ahora = Modo.Personaje;
        Yo.Activo = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Bienvenida.Abrir();
    }

    // ---------- modos y ratón ----------

    public Sonidos Sonido { get; private set; } = null!;
    public Incidentes Inc { get; private set; } = null!;
    public Rutinas Rutina { get; private set; } = null!;

    void CambiarModo(Modo m)
    {
        if ((m == Modo.Computadora) != (Ahora == Modo.Computadora)) Sonido.EnComputadora(m == Modo.Computadora);
        Ahora = m;
        Hud.MostrarEntrar(false);
        Pausa.Cerrar();
        var enOficina = m == Modo.Oficina;
        Yo.Activo = enOficina;
        Hud.MostrarMira(enOficina);
        Input.MouseMode = enOficina ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        if (m == Modo.Pausa) Pausa.Abrir();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed(Entradas.Pausa) && !e.IsEcho())
        {
            if (Ahora == Modo.Oficina) { GetViewport().SetInputAsHandled(); CambiarModo(Modo.Pausa); }
            else if (Ahora == Modo.Pausa) { GetViewport().SetInputAsHandled(); CambiarModo(Modo.Oficina); }
        }
        // clic en la oficina con el ratón suelto: volver a tomar el control
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && Ahora == Modo.Oficina && Input.MouseMode != Input.MouseModeEnum.Captured)
            Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public override void _Notification(int what)
    {
        // si la ventana pierde el foco mientras caminas, se pausa (no te mueves solo)
        if (what == NotificationApplicationFocusOut && Ahora == Modo.Oficina && !OS.GetCmdlineUserArgs().Contains("--prueba"))
            CambiarModo(Modo.Pausa);
        if (what == NotificationWMCloseRequest) Juego.I.Guardar();
    }

    // ---------- flujo del juego ----------

    public void IrAOficina(bool primeraVez = false)
    {
        Pc.Ocultar();
        Yo.SoltarCamara();
        Oficina.PintarPizarra(Juego.I.Casos, Juego.I.E);
        Hud.PintarMarcador();
        ActualizarObjetivo();
        var c = Juego.I.Pendiente;
        if (c is not null && !Juego.I.E.Est(c.Id).Narr)
        {
            Juego.I.E.Est(c.Id).Narr = true;
            Juego.I.Guardar();
            Decir(new[] { new Linea("yo", c.Narracion) }, null, () => Entrar(primeraVez));
            return;
        }
        Entrar(primeraVez);
    }

    void Entrar(bool primeraVez)
    {
        if (primeraVez) { CambiarModo(Modo.Oficina); Hud.MostrarEntrar(true); Input.MouseMode = Input.MouseModeEnum.Visible; Yo.Activo = false; Inc.AlEntrar(); return; }
        CambiarModo(Modo.Oficina);
        Inc.AlEntrar();
    }

    public void ActualizarObjetivo()
    {
        var t = Conversaciones.Objetivo(Juego.I.E, Juego.I.Casos, ObjetivoExtra);
        var s = Juego.I.E.Soporte;
        if (ObjetivoExtra is null && s is { VioIntro: true } && s.Abiertos.Any())
            t = Juego.I.Pendiente is null || !Juego.I.E.Est(Juego.I.Pendiente.Id).Ticket
                ? $"Atender la mesa de ayuda: {s.Abiertos.Count()} ticket(s) abierto(s)"
                : t + $"  ·  Help Desk: {s.Abiertos.Count()} abierto(s)";
        if (ObjetivoExtra is null && s is { VioIntro: true } && ReunionPendiente(s))
            t = "Ir a la reunión diaria (sala de reuniones, piso 4)  ·  " + t;
        else if (ObjetivoExtra is null && s is { VioIntro: true } && AscensoPendiente(s))
            t = "Elena, la gerente, quiere verte (piso 4)  ·  " + t;
        else if (ObjetivoExtra is null && s is not { VioIntro: true } && Juego.I.E.Est(1).Hecho)
            t += "  ·  Patricia, de Soporte técnico, te busca";
        Hud.Objetivo(t);
    }

    public void Decir(IEnumerable<Linea> lineas, string? conQuien, System.Action? fin)
    {
        CambiarModo(Modo.Conversando);
        if (conQuien is not null && Personas.TryGetValue(conQuien, out var p)) p.EnConversacion = true;
        Dialogo.Decir(lineas, () =>
        {
            foreach (var x in Personas.Values) x.EnConversacion = false;
            CambiarModo(Modo.Oficina);
            ActualizarObjetivo();
            fin?.Invoke();
        });
    }

    void Usar(string clave)
    {
        if (Ahora != Modo.Oficina) return;
        if (Inc.Usar(clave)) return;
        if (UsarSoporte(clave)) return;
        if (clave is "ascensor" or "ascensor4") { UsarAscensor(clave == "ascensor"); return; }
        var conv = Conversaciones.Interactuar(clave, Juego.I.E, Juego.I.Casos);
        if (conv is null) return;
        if (conv.AlTerminar == Conversacion.Accion.AbrirComputadora && conv.Lineas.Count == 0) { SentarseEnPc(conv.CasoId); return; }
        Decir(conv.Lineas, Personas.ContainsKey(clave) ? clave : null, () =>
        {
            if (conv.AlTerminar == Conversacion.Accion.EntregarTicket)
            {
                var e = Juego.I.E;
                e.Est(conv.CasoId).Ticket = true;
                e.Actual = conv.CasoId;
                Juego.I.Guardar();
                ActualizarObjetivo();
                Hud.Notificar("Carla te asignó un caso", $"Misión {conv.CasoId}: {Juego.I.Casos.First(x => x.Id == conv.CasoId).Titulo}");
                Inc.AlRecibirTicket(conv.CasoId);
            }
            if (clave == "pizarra") Oficina.PintarPizarra(Juego.I.Casos, Juego.I.E);
        });
    }

    /// <summary>Fase 7: Patricia, los equipos con ticket y la computadora para el Help Desk.</summary>
    bool UsarSoporte(string clave)
    {
        var n = Juego.I.NombreJugador;
        if (UsarDepartamentos(clave)) return true;
        if (clave == "patricia" && !Mesa.Activa)
        {
            Decir(new[]
            {
                new Linea("patricia", $"¡Hola, {n}! Soy Patricia, jefa de soporte técnico. Desde hoy también nos vas a ayudar en la mesa de ayuda."),
                new Linea("patricia", "Los tickets llegan a la app Help Desk de tu computadora y a este tablero. Cada uno dice quién lo pide, qué equipo falla y dónde está."),
                new Linea("patricia", "Ve al equipo, revisa con calma y repara. Un ticket se cierra solo si el equipo de verdad funciona."),
                new Linea("patricia", "Empiezas en modo aprendizaje: sin plazos, y si al cerrar algo todavía falla, te explico qué. Lo puedes cambiar en el Help Desk."),
                new Linea("patricia", "Y ya llegó el primero: la impresora de aquí, al fondo, no imprime. ¡Anda a verla!"),
            }, "patricia", () =>
            {
                var t = Mesa.Empezar();
                if (t is not null) { GuiaTicket = t.Lugar; Hud.Notificar($"Nuevo ticket {t.Id}", $"{t.Solicitante}: {t.Sintomas}"); }
                ActualizarObjetivo();
            });
            return true;
        }
        if (clave == "patricia")
        {
            var s = MesaAyuda.Datos;
            var abiertos = s.Abiertos.Count();
            Decir(new[] { new Linea("patricia", abiertos == 0 ? $"Todo tranquilo por ahora, {n}. Cuando llegue un ticket te aviso." : $"Tienes {abiertos} ticket(s) abierto(s). Empieza por el de mayor prioridad y, antes de cerrar, comprueba que funcione.") }, "patricia", null);
            return true;
        }
        if (Mesa.Activa && Talleres.Contains(clave))
        {
            var lugar = clave == "modem_isp" ? "rack_red" : clave;
            var t = Mesa.TicketEn(lugar);
            if (t is not null) { AbrirTaller(t); return true; }
        }
        if (clave == "pc" && Mesa.Activa && MesaAyuda.Datos.Abiertos.Any())
        {
            var c = Juego.I.Pendiente;
            if (c is not null && !Juego.I.E.Est(c.Id).Ticket) { SentarseEnPc(Juego.I.E.Actual, helpDesk: true); return true; }
        }
        return false;
    }

    /// <summary>El ascensor del pasillo: lleva del piso 3 al 4 y vuelve (fundido, puertas y sonido).</summary>
    async void UsarAscensor(bool subir)
    {
        var l = Oficina.Lugares[subir ? "ascensor4" : "ascensor"];
        Sonido.Efecto("pitido", -20);
        await Hud.FundidoConTexto(subir ? "Piso 4" : "Piso 3", subir ? "Desarrollo · Ciberseguridad · Gerencia · Sala de reuniones" : "Análisis de datos · Soporte técnico · Servidores y redes", 1.2f,
            () => { Yo.Teletransportar(l.Pos, new Vector2(l.Pos.X, l.Pos.Z + 2), 0); AjustarPisos(); });
    }

    /// <summary>Solo se dibuja el piso 4 si el jugador está en él.</summary>
    void AjustarPisos()
    {
        var en4 = Oficina.EnPiso4(Yo.GlobalPosition);
        if (Oficina.Piso4.Visible != en4) Oficina.Piso4.Visible = en4;
    }

    static readonly HashSet<string> Talleres = new() { "rack_red", "modem_isp", "impresora_datos", "impresora_soporte", "banco_pc", "dev_puesto", "soc_consola", "servidor_linux", "puesto_remoto" };

    /// <summary>Abre el minijuego del equipo del ticket (router, impresora o computadora).</summary>
    public void AbrirTaller(Core.Soporte.Ticket t)
    {
        if (GuiaTicket == t.Lugar) GuiaTicket = null;
        Taller.Abrir(t);
        CambiarModo(Modo.Taller);
    }

    public UI.Taller Taller { get; private set; } = null!;


    /// <summary>Me siento: la cámara va hasta el monitor y aparece el escritorio nativo.</summary>
    public void SentarseEnPc(int casoId, bool helpDesk = false)
    {
        CambiarModo(Modo.Sentandose);
        Hud.MostrarMira(false);
        Hud.Flecha(false);
        Yo.IrConCamara(Oficina.CamaraPc, Oficina.MiraPc, 0.9f, async () =>
        {
            await Hud.Fundido(() => { Ahora = Modo.Computadora; Pc.Mostrar(casoId); if (helpDesk || (MesaAyuda.Datos.Abiertos.Any() && Mesa.Activa)) Pc.AbrirApp("helpdesk"); }, 0.25f);
        });
    }

    async void VolverDeLaComputadora()
    {
        if (Ahora != Modo.Computadora) return;
        Ahora = Modo.Sentandose;
        await Hud.Fundido(() =>
        {
            Pc.Ocultar();
            Yo.SoltarCamara();
            var l = Oficina.Lugares["pc"];
            Yo.Teletransportar(l.Pos, l.Mira, -0.2f);
        }, 0.25f);
        IrAOficina();
    }

    async void IrDirecto(string k)
    {
        if (k == "servidor" && Guia == "router") k = "router";
        if (!Oficina.Lugares.TryGetValue(k, out var l)) return;
        CambiarModo(Modo.Oficina);
        await Hud.Fundido(() => Yo.Teletransportar(l.Pos, l.Mira, k == "pc" ? -0.35f : -0.05f));
    }

    // ---------- cada cuadro ----------

    public override void _Process(double delta)
    {
        _tReloj -= delta;
        if (_tReloj <= 0) { _tReloj = 1; Oficina.ActualizarReloj(); }
        Hud.Fps(Juego.I.Graficos.MostrarFps);
        AjustarPisos();
        PintarFlecha();
    }

    void PintarFlecha()
    {
        if (Ahora != Modo.Oficina || Hud.EntrarVisible) { Hud.Flecha(false); return; }
        var c = Juego.I.Pendiente;
        var k = Guia ?? GuiaTicket ?? GuiaDepto ?? (c is null ? null : Juego.I.E.Est(c.Id).Ticket ? "pc" : "carla");
        if (k is null || !Oficina.Lugares.TryGetValue(k, out var l)) { Hud.Flecha(false); return; }
        var p = Yo.GlobalPosition;
        // si el destino está en el otro piso, la flecha lleva al ascensor
        if (Oficina.EnPiso4(l.Pos) != Oficina.EnPiso4(p)) { k = Oficina.EnPiso4(p) ? "ascensor4" : "ascensor"; l = Oficina.Lugares[k]; }
        float dx = l.Mira.X - p.X, dz = l.Mira.Y - p.Z, d = Mathf.Sqrt(dx * dx + dz * dz);
        if (k != "zona" && d < 1.8f) { Hud.Flecha(false); return; }
        var ang = Mathf.Atan2(-dx, -dz) - Yo.Giro;
        var nombres = new Dictionary<string, string> { ["carla"] = "Carla", ["diego"] = "Diego", ["pc"] = "Mi computadora", ["servidor"] = "Servidor", ["router"] = "Router", ["zona"] = "Zona segura", ["salida"] = "Salida",
            ["soporte"] = "Soporte técnico", ["redes"] = "Servidores y redes", ["banco_pc"] = "Banco de pruebas", ["rack_red"] = "Rack de red", ["impresora_soporte"] = "Impresora de soporte", ["impresora_datos"] = "Impresora de datos", ["patricia"] = "Patricia", ["julio"] = "Julio",
            ["ascensor"] = "Ascensor", ["ascensor4"] = "Ascensor", ["desarrollo"] = "Desarrollo", ["ciberseguridad"] = "Ciberseguridad", ["gerencia"] = "Gerencia", ["reuniones"] = "Sala de reuniones",
            ["reunion"] = "Reunión diaria", ["elena"] = "Elena (gerencia)", ["valeria"] = "Valeria", ["andres"] = "Andrés", ["dev_puesto"] = "Puesto de desarrollo", ["recepcion"] = "Recepción", ["milagros"] = "Milagros", ["almacen_equipos"] = "Almacén de equipos", ["inventario"] = "Pedidos e inventario", ["soc_consola"] = "Consola del SOC", ["servidor_linux"] = "Servidor Linux (rack A4)", ["puesto_remoto"] = "Puesto de asistencia remota" };
        Hud.Flecha(true, -ang, $"{nombres.GetValueOrDefault(k, k)} · {d:0} m");
    }
}
