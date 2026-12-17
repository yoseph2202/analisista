using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Analisista.Core;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Fase 4: incidentes reales de una oficina en Lima, portados de oficina3d.js (mismos textos, puntos y orden).
/// Cada uno ocurre una sola vez, al empezar un caso, y nunca resta puntos:
///   caso 2: se cae el internet → reiniciar el router (+15)
///   caso 3: corte de luz al recibir el ticket → luces de emergencia, UPS y grupo electrógeno (+10)
///   caso 4: servidor de archivos caído → reiniciar el servicio en el rack (+15)
///   caso 5: sismo → agacharse en una zona segura (o bajo el escritorio) y evacuar (+25, o +10)
/// Estado en E.Inc (igual que el HTML): 0 = no pasó, 1 = está pasando, 2 = resuelto.
/// </summary>
public partial class Incidentes : Node
{
    public Main M = null!;
    /// <summary>Para pruebas: esperas cortas.</summary>
    public bool Rapido;

    Dictionary<string, int> Inc => Juego.I.E.Inc;
    int Est(string k) => Inc.GetValueOrDefault(k);
    string N => Juego.I.NombreJugador;
    bool _reparando;

    // luz
    float _luz = 1, _luzMeta = 1, _parpadeo;
    float[] _energiaTecho = Array.Empty<float>();
    float _energiaSol, _ambiente, _exposicion, _panel;
    readonly RandomNumberGenerator _rng = new();

    // sismo: 0 nada, 1 temblando, 2 evacuar, 3 en el punto de reunión
    public int FaseSismo { get; private set; }
    double _inicioSismo;
    float _protegido;
    int _cuadrosSismo;
    bool _protegidoFinal;

    public static bool SinInternet { get; private set; }

    public override void _Ready()
    {
        var o = M.Oficina;
        _energiaTecho = o.LucesTecho.Select(l => l.LightEnergy).ToArray();
        _energiaSol = o.Sol.LightEnergy;
        _ambiente = o.Ambiente.Environment.AmbientLightEnergy;
        _exposicion = o.Ambiente.Environment.TonemapExposure;
        _panel = ((StandardMaterial3D)Materiales.Get("panel_luz")).EmissionEnergyMultiplier;
        // si el juego se cerró en medio del corte de luz o del sismo, se repiten desde el principio
        foreach (var k in new[] { "luz", "sismo" }) if (Est(k) == 1) Inc[k] = 0;
    }

    float Espera(float seg) => Rapido ? Mathf.Min(seg, 0.3f) : seg;

    async Task Pausa(float seg) => await ToSignal(GetTree().CreateTimer(Espera(seg)), SceneTreeTimer.SignalName.Timeout);

    /// <summary>Espera a que el jugador esté libre en la oficina (sin diálogo ni computadora).</summary>
    async void CuandoLibre(Action fn, float espera)
    {
        await Pausa(espera);
        while (M.Ahora != Main.Modo.Oficina || M.Dialogo.Abierto || M.Hud.EntrarVisible) await Pausa(1.5f);
        fn();
    }

    void ObjetivoExtra(string? t) { M.ObjetivoExtra = t; M.ActualizarObjetivo(); }

    static void Leds(IEnumerable<MeshInstance3D> leds, Func<int, string> color)
    {
        var i = 0;
        foreach (var l in leds) l.MaterialOverride = Materiales.Get(color(i++));
    }

    // ---------- estados visibles ----------

    void Apagon(bool si)
    {
        _luzMeta = si ? 0 : 1;
        foreach (var s in M.Oficina.LucesEmergencia) s.LightEnergy = si ? 5f : 0;
        Leds(M.Oficina.LedsEmergencia, _ => si ? "led_ambar" : "led_verde");
        if (M.Oficina.LedUps is { } u) u.MaterialOverride = Materiales.Get(si ? "led_ambar" : "led_verde");
        if (si) for (var i = 0; i < 6; i++) M.Sonido.Efecto("pitido", -14, i * 2.2f);
    }

    void ServidorCaido(bool si) => Leds(M.Oficina.LedsRack, i => si && i % 3 == 0 ? "led_rojo" : "led_verde");

    void InternetCaido(bool si)
    {
        Leds(M.Oficina.LedsRouter, i => si && i > 0 ? (i == 3 ? "led_rojo" : "led_ambar") : "led_verde");
        SinInternet = si;
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        _luz += (_luzMeta - _luz) * Mathf.Min(1, dt * (_luzMeta > 0 ? 2.5f : 12f));
        var v = _luz;
        if (_parpadeo > 0) { _parpadeo -= dt; v *= _rng.Randf() > 0.35f ? 1 : 0.15f; }
        var o = M.Oficina;
        for (var i = 0; i < o.LucesTecho.Count; i++) o.LucesTecho[i].LightEnergy = _energiaTecho[i] * v;
        ((StandardMaterial3D)Materiales.Get("panel_luz")).EmissionEnergyMultiplier = _panel * v;
        o.Sol.LightEnergy = _energiaSol * (0.58f + 0.42f * v);   // la luz del día sigue entrando por la ventana
        o.Ambiente.Environment.AmbientLightEnergy = _ambiente * (0.35f + 0.65f * v);
        o.Ambiente.Environment.TonemapExposure = _exposicion * (0.85f + 0.15f * v);
        TickSismo();
    }

    // ---------- cuándo empiezan ----------

    /// <summary>Se llama cada vez que el jugador vuelve a la oficina (después de la narración del caso).</summary>
    public void AlEntrar()
    {
        var c = Juego.I.Pendiente;
        if (c is null) return;
        if (Est("internet") == 1) InternetCaido(true);
        if (Est("servidor") == 1) ServidorCaido(true);
        if (c.Id == 2 && Est("internet") == 0) CuandoLibre(EmpezarInternet, 2.5f);
        if (c.Id == 3 && Est("luz") == 0 && Juego.I.E.Est(c.Id).Ticket) CuandoLibre(EmpezarApagon, 3.5f);
        if (c.Id == 4 && Est("servidor") == 0) CuandoLibre(EmpezarServidor, 2.5f);
        if (c.Id == 5 && Est("sismo") == 0 && !Juego.I.E.Est(c.Id).Ticket)
            CuandoLibre(EmpezarSismo, Juego.I.Graficos.MenosMovimiento ? 2f : 7f);
        Retomar();
    }

    /// <summary>Carla entregó un ticket.</summary>
    public void AlRecibirTicket(int id)
    {
        if (id == 3 && Est("luz") == 0) CuandoLibre(EmpezarApagon, Juego.I.Graficos.MenosMovimiento ? 0.8f : 3.5f);
    }

    void Retomar()
    {
        if (Est("internet") == 1)
        {
            ObjetivoExtra("Reiniciar el router de internet en el cuarto de servidores");
            M.Hud.Aviso("Sin internet en la oficina", "El router se colgó. Ve al cuarto de servidores (esquina del fondo, con vidrio) y reinícialo.");
            M.Guia = "router";
        }
        else if (Est("servidor") == 1)
        {
            ObjetivoExtra("Revisar el servidor de archivos en el cuarto de servidores");
            M.Hud.Aviso("Servidor de archivos caído", "Nadie puede abrir los datos. Ve al cuarto de servidores y revisa el rack.");
            M.Guia = "servidor";
        }
        else if (FaseSismo == 0) { ObjetivoExtra(null); M.Guia = null; M.Hud.QuitarAviso(); }
    }

    public void EmpezarInternet()
    {
        if (Est("internet") != 0 || M.Ahora != Main.Modo.Oficina) return;
        Inc["internet"] = 1; Juego.I.Guardar(); InternetCaido(true); M.Sonido.Efecto("pitido", -16);
        M.Decir(new[]
        {
            new Linea("diego", $"¡{N}! ¿A ti también se te cayó el internet? Toda la oficina está sin conexión."),
            new Linea("diego", "Ya llamé al proveedor y dicen que su red está bien. Seguro es nuestro router, que se cuelga cuando hace calor en el cuarto."),
            new Linea("diego", "¿Me ayudas? Ve al cuarto de servidores, en la esquina del fondo a la derecha, y reinicia el router. Está en la repisa, tiene luces naranjas."),
        }, "diego", Retomar);
    }

    public void EmpezarServidor()
    {
        if (Est("servidor") != 0 || M.Ahora != Main.Modo.Oficina) return;
        Inc["servidor"] = 1; Juego.I.Guardar(); ServidorCaido(true);
        M.Decir(new[]
        {
            new Linea("diego", $"{N}, tenemos un problema: el servidor de archivos no responde y ahí están los datos de todos los casos."),
            new Linea("diego", "Anoche hubo una variación de voltaje y el servicio de archivos no volvió a arrancar. Pasa seguido después de un corte."),
            new Linea("diego", "Ve al cuarto de servidores y revisa el rack: las luces rojas te dicen dónde está la falla. Luego me cuentas."),
        }, "diego", Retomar);
    }

    public async void EmpezarApagon()
    {
        if (Est("luz") != 0 || M.Ahora != Main.Modo.Oficina) return;
        Inc["luz"] = 1; Juego.I.Guardar(); _parpadeo = 0.6f;
        await Pausa(0.6f);
        Apagon(true);
        M.Hud.Aviso("Se fue la luz", "Las luces de emergencia se encendieron. Las computadoras siguen prendidas gracias al UPS (la batería de respaldo).");
        await Pausa(1.5f);
        M.Decir(new[]
        {
            new Linea("carla", "¡Uy, se fue la luz! Tranquilos, nadie se mueva bruscamente."),
            new Linea("carla", "Las computadoras están conectadas al UPS, así que no se apagan. Guarden su trabajo por si acaso."),
            new Linea("carla", "El edificio tiene grupo electrógeno; en unos segundos debería encenderse solo."),
        }, "carla", async () =>
        {
            await Pausa(Juego.I.Graficos.MenosMovimiento ? 0.3f : 2.5f);
            M.Sonido.Efecto("generador", -8);
            _parpadeo = 1.2f;
            await Pausa(1.2f);
            Apagon(false);
            Inc["luz"] = 2; Juego.I.DarBono("luz", 10); M.Hud.PintarMarcador();
            M.Hud.Aviso("Volvió la luz", "Arrancó el grupo electrógeno. Mantuviste la calma: +10 puntos.", "ok");
            M.Sonido.Efecto("exito", -10);
            QuitarAvisoLuego(5);
        });
    }

    async void QuitarAvisoLuego(float seg)
    {
        var titulo = M.Hud.AvisoTitulo;
        await ToSignal(GetTree().CreateTimer(Espera(seg)), SceneTreeTimer.SignalName.Timeout);
        if (M.Hud.AvisoTitulo == titulo) M.Hud.QuitarAviso();
    }

    // ---------- usar objetos durante un incidente ----------

    /// <summary>Devuelve true si el incidente se encargó de esta acción.</summary>
    public bool Usar(string k)
    {
        if (FaseSismo == 1 && k != "zona")
        {
            M.Decir(new[] { new Linea("yo", "¡Primero mi seguridad! Me agacho, me cubro y me sujeto.") }, null, null);
            return true;
        }
        if (k == "router" && Est("internet") == 1 && !_reparando) { ReiniciarRouter(); return true; }
        if (k == "servidor" && Est("servidor") == 1 && !_reparando) { ReiniciarServidor(); return true; }
        if (k == "pc" && Est("servidor") == 1)
        {
            M.Decir(new[] { new Linea("yo", "Sin el servidor de archivos no tengo los datos del caso. Primero lo reviso en el cuarto de servidores.") }, null, null);
            return true;
        }
        return false;
    }

    async void ReiniciarRouter()
    {
        _reparando = true;
        M.Hud.Aviso("Reiniciando el router…", "Lo apago, cuento hasta 10 y lo vuelvo a prender. Las luces van a parpadear.", "trabajo");
        var fin = Time.GetTicksMsec() + (ulong)(Espera(Juego.I.Graficos.MenosMovimiento ? 0.8f : 4.2f) * 1000);
        var i = 0;
        while (Time.GetTicksMsec() < fin)
        {
            var paso = i++;
            Leds(M.Oficina.LedsRouter, j => (paso + j) % 2 == 1 ? "led_ambar" : "negro");
            await Pausa(0.3f);
        }
        InternetCaido(false);
        Inc["internet"] = 2; _reparando = false; Juego.I.DarBono("internet", 15); M.Hud.PintarMarcador();
        M.Sonido.Efecto("exito", -10);
        M.Hud.Aviso("¡Volvió el internet!", "Reiniciaste el router. +15 puntos por ayudar al equipo.", "ok");
        QuitarAvisoLuego(5);
        ObjetivoExtra(null); M.Guia = null;
        M.Decir(new[]
        {
            new Linea("diego", "¡Volvió! Gracias. Eso es parte del trabajo real: a veces el problema no son los datos sino la infraestructura."),
            new Linea("diego", "Ahora sí, habla con Carla, que tiene tu siguiente caso."),
        }, null, null);
    }

    async void ReiniciarServidor()
    {
        _reparando = true;
        M.Hud.Aviso("Reiniciando el servicio de archivos…", "La pantallita del rack dice \"SRV-DATOS: servicio detenido\". Lo vuelvo a iniciar.", "trabajo");
        await Pausa(Juego.I.Graficos.MenosMovimiento ? 0.8f : 5f);
        ServidorCaido(false);
        Inc["servidor"] = 2; _reparando = false; Juego.I.DarBono("servidor", 15); M.Hud.PintarMarcador();
        M.Sonido.Efecto("exito", -10);
        M.Hud.Aviso("Servidor en línea", "Las luces están en verde y los datos ya se pueden abrir. +15 puntos.", "ok");
        QuitarAvisoLuego(5);
        ObjetivoExtra(null); M.Guia = null;
        M.Decir(new[]
        {
            new Linea("yo", "Listo: luces verdes. El servidor de archivos está funcionando otra vez."),
            new Linea("yo", "Ahora sí puedo hablar con Carla y trabajar con los datos."),
        }, null, null);
    }

    // ---------- sismo ----------

    double Ahora => Time.GetTicksMsec() / 1000.0;
    float DuracionSismo => Rapido ? 4f : 16f;

    public async void EmpezarSismo()
    {
        if (Est("sismo") != 0) return;
        Inc["sismo"] = 1; Juego.I.Guardar();
        FaseSismo = 1; _protegido = 0; _cuadrosSismo = 0; _inicioSismo = Ahora;
        M.Sonido.Sirena(true);
        M.Sonido.Efecto("retumbe", -4);
        _parpadeo = 2;
        ObjetivoExtra("¡Sismo! Agáchate (tecla C) junto a una columna con letrero \"Zona segura\" o bajo tu escritorio");
        M.Hud.Aviso("¡SISMO!", "Agáchate, cúbrete y sujétate. Aléjate de las ventanas. Ve a la columna con letrero verde \"Zona segura\" (la flecha te guía) o agáchate con la tecla C.", "sismo");
        M.Guia = "zona";
        await Pausa(4f);
        M.Sonido.Sirena(false);
        if (FaseSismo == 1) Apagon(true);
    }

    void TickSismo()
    {
        if (FaseSismo == 0) { M.Yo.Temblor = 0; return; }
        if (FaseSismo == 2)
        {
            var salida = Oficina.Lugares["salida"].Mira;
            var p = M.Yo.GlobalPosition;
            if (new Vector2(p.X - salida.X, p.Z - salida.Y).Length() < 1.4f) Evacuar();
            return;
        }
        if (FaseSismo != 1) return;
        var t = (float)(Ahora - _inicioSismo);        // reloj real: dura lo mismo aunque la PC vaya lenta
        var dur = DuracionSismo;
        var k = dur / 16f;
        var tt = Rapido && _cuadrosSismo < 90 ? Mathf.Min(t, dur * 0.5f) : t;   // prueba en equipos lentos
        M.Yo.Temblor = tt < 2 * k ? tt / (2 * k) * 0.7f : tt < 12 * k ? 0.7f + Mathf.Sin(tt * 1.7f) * 0.25f : Mathf.Max(0, 0.7f * (dur - tt) / (4 * k));
        var yo = M.Yo.GlobalPosition;
        var cercaZona = Oficina.Columnas.Any(c => new Vector2(c.X - yo.X, c.Y - yo.Z).Length() < 1.4f);
        var f1 = Oficina.Fila1Z;
        var cercaMesa = new Vector2(yo.X, yo.Z - f1).Length() < 1.6f || new Vector2(yo.X + 1.45f, yo.Z - f1).Length() < 1.2f || new Vector2(yo.X - 1.45f, yo.Z - f1).Length() < 1.2f;
        if ((cercaZona || cercaMesa) && M.Yo.Agachado) _protegido += (float)GetProcessDeltaTime();
        _cuadrosSismo++;
        // en modo prueba también exige unos cuadros, por si el equipo dibuja a 1 cuadro por segundo
        if (t > dur && (!Rapido || _cuadrosSismo >= 90))
        {
            FaseSismo = 2; M.Yo.Temblor = 0; M.Sonido.Sirena(true);
            _protegidoFinal = _protegido > (Rapido ? 0.5f : 2f);
            ObjetivoExtra("Evacuar con calma por la puerta de SALIDA (sigue los letreros verdes)");
            M.Hud.Aviso("Terminó el movimiento",
                (_protegidoFinal ? "¡Bien hecho, te protegiste!" : "Ya pasó. La próxima vez, agáchate en una zona segura apenas empiece.") + " Ahora evacúa caminando, sin correr, hacia la puerta de SALIDA.");
            M.Guia = "salida";
            M.Yo.Agachado = false;
            M.Decir(new[]
            {
                new Linea("carla", "¡Todos a evacuar! Sin correr, sin empujar y sin usar el ascensor. Vamos por la escalera al punto de reunión."),
                new Linea("carla", $"{N}, sígueme. La salida está al fondo, donde está el letrero verde."),
            }, null, null);
        }
    }

    async void Evacuar()
    {
        FaseSismo = 3;
        M.Sonido.Sirena(false);
        M.Hud.QuitarAviso();
        await M.Hud.FundidoConTexto("Punto de reunión",
            "Afuera, en la explanada. Carla pasa lista: todos están bien.\nLa brigada revisa el edificio antes de volver a entrar.\n\nDato real: el Perú está en el Cinturón de Fuego del Pacífico. Por eso se hacen simulacros nacionales cada año.",
            Espera(Juego.I.Graficos.MenosMovimiento ? 1.5f : 6.5f), () =>
            {
                Apagon(false);
                M.Yo.Teletransportar(Oficina.Inicio, new Vector2(-1, 0), 0);
            });
        Inc["sismo"] = 2; FaseSismo = 0;
        var pts = _protegidoFinal ? 25 : 10;
        Juego.I.DarBono("sismo", pts); M.Hud.PintarMarcador();
        M.Sonido.Efecto("exito", -10);
        M.Hud.Aviso("Sismo superado", $"La brigada dio el visto bueno para volver. +{pts} puntos por actuar con seguridad.", "ok");
        QuitarAvisoLuego(6);
        ObjetivoExtra(null); M.Guia = null;
        M.Decir(new[]
        {
            new Linea("carla", "Ya revisaron el edificio y podemos volver. " + (_protegidoFinal ? $"{N}, te vi agachado en la zona segura: así se hace." : "Recuerden: al primer movimiento, agacharse, cubrirse y sujetarse.")),
            new Linea("carla", "Bueno, de vuelta al trabajo. Ven, que tengo tu último caso del bloque."),
        }, "carla", null);
    }
}
