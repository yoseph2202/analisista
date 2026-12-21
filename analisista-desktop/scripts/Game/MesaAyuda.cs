using System;
using System.Collections.Generic;
using System.Linq;
using Analisista.Core;
using Analisista.Core.Soporte;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Fase 7.2/7.5 en el juego: lleva el reloj de la jornada de soporte, genera los tickets con el motor de
/// incidentes, avisa al jugador, pinta el tablero de la oficina y guarda la partida. La lógica está en
/// Core/Soporte (probada sin Godot); aquí solo se conecta con la escena.
/// </summary>
public partial class MesaAyuda : Node
{
    public Main M = null!;

    static Catalogo? _cat;
    static MotorIncidentes? _motor;
    public static Catalogo Cat => _cat ??= Catalogo.Leer(Juego.LeerTexto("res://data/soporte/catalogo.json"));
    public static MotorIncidentes Motor => _motor ??= new MotorIncidentes(Cat) { Mods = () => Habilidades.Mods(Juego.I.E, Juego.I.Arbol) };

    /// <summary>Minutos de jornada por segundo real: una jornada (8:00-18:00) dura unos 50 minutos de juego.</summary>
    public float Escala = 0.2f;
    public event Action<AvisoJornada>? Aviso;
    /// <summary>Algo cambió (tickets, inventario, reloj de minuto en minuto).</summary>
    public event Action? Cambio;

    double _guardar = 20;
    int _ultimoMinuto = -1;

    public static DatosSoporte Datos
    {
        get
        {
            var e = Juego.I.E;
            if (e.Soporte is null)
            {
                var semilla = OS.GetCmdlineUserArgs().Contains("--prueba") ? 20261217 : (int)(Time.GetUnixTimeFromSystem() % 1_000_000_007);
                e.Soporte = DatosSoporte.Nuevo(Cat, semilla);
            }
            return e.Soporte;
        }
    }

    public bool Activa => Juego.I.E.Soporte?.VioIntro == true;

    public override void _Process(double delta)
    {
        if (!Activa || GetTree().Paused) return;
        if (M.Ahora is not (Main.Modo.Oficina or Main.Modo.Computadora or Main.Modo.Taller)) return;
        var s = Datos;
        var avisos = Jornada.Avanzar(s, Motor, delta * Escala);
        foreach (var a in avisos) Avisar(a);
        if (avisos.Count > 0) { Juego.I.Guardar(); _guardar = 20; Cambio?.Invoke(); PintarTablero(); }
        var minuto = (int)s.Minuto;
        if (minuto != _ultimoMinuto) { _ultimoMinuto = minuto; if (minuto % 5 == 0) { Cambio?.Invoke(); PintarTablero(); } }
        _guardar -= delta;
        if (_guardar <= 0) { _guardar = 20; Juego.I.Guardar(); }
    }

    void Avisar(AvisoJornada a)
    {
        Aviso?.Invoke(a);
        if (a.Tipo == "fin_dia" && M.Ahora == Main.Modo.Oficina && !M.Dialogo.Abierto)
        {
            M.Decir(new[] { new Linea("patricia", $"{Juego.I.NombreJugador}, terminó la jornada. {a.Texto}") }, null, null);
            return;
        }
        if (M.Pc.Abierto) M.Pc.Avisar(a.Titulo, a.Texto);
        else if (M.Ahora == Main.Modo.Oficina) M.Hud.Notificar(a.Titulo, a.Texto);
        M.Sonido.Efecto("pitido", a.Tipo is "nuevo" or "reabierto" ? -16 : -22);
    }

    /// <summary>Patricia presenta la mesa de ayuda y llega el primer ticket (fácil).</summary>
    public Ticket? Empezar()
    {
        var s = Datos;
        if (s.VioIntro) return null;
        s.VioIntro = true;
        s.ProximoTicket = s.Minuto + 30;
        var t = Jornada.NuevoTicket(s, Motor, new OpcionesTicket { Fallas = new() { "imp_sin_papel" }, Lugar = "impresora_soporte" });
        Juego.I.Guardar();
        Cambio?.Invoke();
        PintarTablero();
        return t;
    }

    public Ticket? TicketEn(string lugar) => Juego.I.E.Soporte?.AbiertoEn(lugar);

    public void Guardar()
    {
        Juego.I.Guardar();
        Cambio?.Invoke();
        PintarTablero();
    }

    public static string Prioridad(string p) => Cat.Prioridades.GetValueOrDefault(p)?.Nombre ?? p;

    /// <summary>Tiempo restante del plazo, en texto ("quedan 42 min", "vencido hace 5 min", "sin plazo").</summary>
    public static string Plazo(Ticket t, DatosSoporte s)
    {
        if (s.Aprendizaje) return "sin plazo (modo aprendizaje)";
        if (!t.Abierto) return t.FueraDePlazo ? "resuelto fuera de plazo" : "resuelto a tiempo";
        var queda = t.ObjetivoMin - t.Transcurrido(s.Dia, s.Minuto);
        return queda >= 0 ? $"quedan {queda:0} min" : $"vencido hace {-queda:0} min";
    }

    public void PintarTablero()
    {
        var o = M.Oficina;
        if (o.TableroTickets is null) return;
        var s = Juego.I.E.Soporte;
        if (s is null || !s.VioIntro) { o.TableroTickets.Text = "Tickets de hoy\n\nHabla con Patricia para empezar\na atender la mesa de ayuda."; return; }
        var sb = new System.Text.StringBuilder($"Tickets · día {s.Dia} · {Jornada.Hora(s.Minuto)}\n\n");
        var abiertos = s.Abiertos.OrderByDescending(t => Orden(t.Prioridad)).ToList();
        if (abiertos.Count == 0) sb.Append("Sin tickets abiertos. ¡Bien!\n");
        foreach (var t in abiertos.Take(5))
            sb.Append($"{t.Id}  {Prioridad(t.Prioridad).ToUpper()}  {Ticket.Nombre(t.Estado)}\n   {t.EquipoNombre}\n");
        var hoy = s.Tickets.Count(t => t.Cerrado && t.Historial.Any(h => h.Dia == s.Dia && h.Texto.Contains("→ Resuelto")));
        sb.Append($"\nResueltos hoy: {hoy}");
        o.TableroTickets.Text = sb.ToString();
    }

    /// <summary>Las luces de los equipos 3D muestran el estado simulado del ticket abierto (si hay uno).</summary>
    public void PintarEquipos()
    {
        var o = M.Oficina;
        static Material Mat(string luz) => Materiales.Get(luz switch
        {
            "verde" or "parpadeo" => "led_verde",
            "ambar" => "led_ambar",
            "rojo" => "led_rojo",
            "azul" => "led_azul",
            _ => "negro",
        });
        foreach (var (lugar, eq) in o.Equipos)
        {
            var t = TicketEn(lugar == "modem_isp" ? "rack_red" : lugar);
            var e = t?.Dispositivo;
            switch (lugar)
            {
                case "impresora_datos" or "impresora_soporte" when eq.Leds.Count >= 3:
                    var (lista, atencion, toner) = e is null ? ("verde", "apagado", "apagado") : SimImpresora.Luces(e);
                    eq.Leds[0].MaterialOverride = Mat(lista);
                    eq.Leds[1].MaterialOverride = Mat(atencion == "parpadeo" ? "ambar" : atencion);
                    eq.Leds[2].MaterialOverride = Mat(toner);
                    break;
                case "rack_red" when eq.Leds.Count >= 12:
                    var lr = e is null ? null : SimRed.LucesRouter(e);
                    var orden = new[] { "power", "internet", "lan1", "lan2" };
                    for (var i = 0; i < 4; i++) eq.Leds[8 + i].MaterialOverride = Mat(lr?[orden[i]] ?? "verde");
                    var sw = e is null || e.Es("switch.encendido", "si");
                    for (var i = 0; i < 8; i++) eq.Leds[i].MaterialOverride = Mat(!sw ? "apagado" : i == 4 && e is not null ? SimRed.LuzPuertoSwitch(e) : "verde");
                    break;
                case "modem_isp" when eq.Leds.Count >= 3:
                    var lm = e is null ? null : SimRed.LucesModem(e);
                    eq.Leds[0].MaterialOverride = Mat("verde");
                    eq.Leds[1].MaterialOverride = Mat(lm?["pon"] ?? "verde");
                    eq.Leds[2].MaterialOverride = Mat(lm?["los"] ?? "apagado");
                    break;
                case "banco_pc":
                    if (eq.Texto is not null) eq.Texto.Text = t is null ? "Sin señal" : $"{t.Dispositivo["pc.nombre"]}\n{t.Id} · en revisión";
                    break;
            }
        }
    }

    public static int Orden(string prioridad) => prioridad switch { "critica" => 4, "alta" => 3, "media" => 2, _ => 1 };
}
