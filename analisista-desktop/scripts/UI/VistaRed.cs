using System.Collections.Generic;
using System.Linq;
using Analisista.Core.Soporte;
using Godot;

namespace Analisista.UI;

/// <summary>
/// Minijuego del router (Fase 7.4): rack con el equipo del proveedor (ONT), el router, el switch y la PC de quien
/// reportó. Los cables se arrastran entre puertos, los botones encienden y reinician, y las luces muestran el
/// estado simulado. Las herramientas: terminal (ipconfig, ping, tracert, nslookup), probador de cables, panel web
/// del router, configuración de red de la PC y llamada al proveedor. Todo es ficticio.
/// </summary>
public partial class VistaRed : VistaEquipo
{
    static readonly string[] PuertosRouter = { "wan", "lan1", "lan2", "lan3", "lan4" };
    readonly List<string> _terminal = new();
    /// <summary>Comandos ya usados (habilidad «Historial de comandos»); se conservan entre tickets.</summary>
    static readonly List<string> Historial = new();
    string? _probador;

    Rect2 Modem => new(40, 80, 230, 130);
    Rect2 Router => new(330, 70, 400, 140);
    Rect2 Switch => new(330, 300, 400, 100);
    Rect2 PuertoRouter(int i) => new(Router.Position.X + 26 + i * 62 + (i > 0 ? 18 : 0), Router.End.Y - 46, 40, 30);
    Rect2 PuertoModem => new(Modem.End.X - 64, Modem.End.Y - 46, 40, 30);
    Rect2 PuertoSwitch(int i) => new(Switch.Position.X + 26 + i * 46, Switch.End.Y - 42, 34, 26);
    Vector2 Abajo(Rect2 r) => new(r.Position.X + r.Size.X / 2, r.End.Y - 4);

    protected override void Dibujar()
    {
        var e = E;
        // fondo: rack
        Caja(new Rect2(10, 10, 980, 600), new Color("#cfdbe0"));
        Caja(new Rect2(300, 20, 460, 560), new Color("#1d2226"), new Color("#0d1012"), 4);
        for (var y = 40; y < 570; y += 30) { DrawCircle(new Vector2(316, y), 3, new Color("#3a4248")); DrawCircle(new Vector2(744, y), 3, new Color("#3a4248")); }
        Texto(new Vector2(20, 40), "Gabinete del proveedor (ONT)", 15, Tema.Suave);
        Texto(new Vector2(780, 40), "PC de quien reportó", 15, Tema.Suave);

        // ---- ONT del proveedor ----
        Caja(Modem, new Color("#f3f4f2"), new Color("#9aa3a6"));
        Texto(Modem.Position + new Vector2(14, 26), "ONT · Fibra óptica", 15);
        var lm = SimRed.LucesModem(e);
        var nombresM = new[] { ("power", "POWER"), ("pon", "PON"), ("los", "LOS"), ("lan", "LAN") };
        for (var i = 0; i < 4; i++)
        {
            var c = Modem.Position + new Vector2(26 + i * 44, 52);
            Led(c, nombresM[i].Item1 == "los" && lm["los"] == "rojo" ? "rojo" : lm[nombresM[i].Item1], 6);
            Texto(c + new Vector2(-16, 22), nombresM[i].Item2, 11, Tema.Suave);
        }
        Puerto(PuertoModem, e["cable.wan"] != "desconectado");
        Texto(PuertoModem.Position + new Vector2(-34, 20), "LAN", 11, Tema.Suave);
        // fibra que entra
        DrawLine(Modem.Position + new Vector2(20, Modem.Size.Y), new Vector2(60, 600), new Color("#f2c14e"), 4);
        Agregar(Modem, "ONT del proveedor",
            ("Mirar las luces de la ONT", () => Taller.Observar("Luces de la ONT", LucesTexto(lm, ("power", "POWER"), ("pon", "PON"), ("los", "LOS"), ("lan", "LAN")))),
            ("Llamar al proveedor de internet", Llamar));

        // ---- router ----
        Caja(Router, new Color("#2b3136"), new Color("#11161a"), 3);
        Texto(Router.Position + new Vector2(18, 28), "Router · AX-1800", 16, Colors.White);
        var lr = SimRed.LucesRouter(e);
        var nombresR = new[] { ("power", "PWR"), ("internet", "NET"), ("lan1", "1"), ("lan2", "2"), ("lan3", "3"), ("lan4", "4") };
        for (var i = 0; i < nombresR.Length; i++)
        {
            var c = Router.Position + new Vector2(200 + i * 32, 24);
            Led(c, lr[nombresR[i].Item1], 6);
            Texto(c + new Vector2(-10, 22), nombresR[i].Item2, 11, new Color("#9fb2bc"));
        }
        for (var i = 0; i < PuertosRouter.Length; i++)
        {
            var r = PuertoRouter(i);
            if (i == 0) DrawRect(r.Grow(3), new Color("#2f6fd6"));
            Puerto(r, e["cable.wan"] == PuertosRouter[i] || i == Uplink(e));
            Texto(r.Position + new Vector2(2, -6), i == 0 ? "WAN" : "LAN" + i, 11, i == 0 ? new Color("#8fb8ff") : new Color("#9fb2bc"));
            var puerto = PuertosRouter[i];
            Zonas.Add(new Zona { R = r, Nombre = "Puerto " + (i == 0 ? "WAN (internet)" : "LAN" + i), Destino = puerto });
        }
        // botón de encendido
        var bot = new Rect2(Router.End.X - 46, Router.Position.Y + 60, 30, 30);
        DrawCircle(bot.GetCenter(), 15, new Color("#11161a"));
        DrawArc(bot.GetCenter(), 8, -1.1f, 4.2f, 16, e.Es("router.encendido", "si") ? new Color("#7df59a") : new Color("#8b969c"), 2.5f);
        DrawLine(bot.GetCenter() - new Vector2(0, 11), bot.GetCenter() - new Vector2(0, 3), e.Es("router.encendido", "si") ? new Color("#7df59a") : new Color("#8b969c"), 2.5f);
        if (e.Es("router.encendido", "si")) Agregar(bot, "Botón de encendido del router", ("Reiniciar el router (apagar y prender)", () => Taller.Hacer("red_reiniciar_router")));
        else Agregar(bot, "Botón de encendido del router", ("Encender el router", () => Taller.Hacer("red_encender_router")));

        // ---- switch ----
        Caja(Switch, new Color("#e7ebee"), new Color("#9aa3a6"));
        Texto(Switch.Position + new Vector2(16, 24), "Switch de 8 puertos", 14);
        var swOn = e.Es("switch.encendido", "si");
        Led(Switch.Position + new Vector2(370, 18), swOn ? "verde" : "apagado", 5);
        for (var i = 0; i < 8; i++)
        {
            var r = PuertoSwitch(i);
            var ocupado = i == 0 || (i == 4 && e.Es("cable.cliente", "conectado"));
            Puerto(r, ocupado);
            Texto(r.Position + new Vector2(10, -6), (i + 1).ToString(), 11, Tema.Suave);
            var luz = !swOn ? "apagado" : i == 0 ? (SimRed.RouterVivo(e) ? "parpadeo" : "apagado") : i == 4 ? SimRed.LuzPuertoSwitch(e) : i is 1 or 2 or 6 ? "parpadeo" : "apagado";
            Led(r.Position + new Vector2(r.Size.X - 6, -10), luz, 4);
        }
        Agregar(new Rect2(Switch.Position, new Vector2(Switch.Size.X, 34)), "Switch",
            swOn ? ("Mirar las luces del switch", () => Taller.Observar("Luces del switch", $"Puerto 1 (router): {(SimRed.RouterVivo(e) ? "parpadea" : "apagado")} · Puerto 5 ({e["pc.nombre"]}): {Luz(SimRed.LuzPuertoSwitch(e))}"))
                 : ("Encender el switch", () => Taller.Hacer("red_encender_switch")));
        Agregar(PuertoSwitch(4), $"Puerto 5 del switch ({e["pc.nombre"]})",
            ("Activar el puerto en la administración del switch", () => Taller.Hacer("red_puerto_switch", P(("valor", "activo")))),
            ("Apagar el puerto", () => Taller.Hacer("red_puerto_switch", P(("valor", "apagado")))));
        // enlace router LAN1 → switch 1
        Cable(Abajo(PuertoRouter(Uplink(e))), Abajo(PuertoSwitch(0)) - new Vector2(0, 26), new Color("#3d7bd9"), 6, 40);

        // ---- PC del usuario ----
        var mon = new Rect2(790, 250, 190, 130);
        Caja(mon, new Color("#15191c"), new Color("#2d3439"), 4);
        var pantalla = new Rect2(mon.Position + new Vector2(10, 10), mon.Size - new Vector2(20, 20));
        Caja(pantalla, new Color("#24577a"));
        var cfg = SimRed.Config(e);
        var internet = SimRed.Internet(e, cfg) && SimRed.DnsOk(e, cfg);
        Texto(pantalla.Position + new Vector2(8, 22), e["pc.nombre"], 14, Colors.White);
        Texto(pantalla.Position + new Vector2(8, 46), cfg is null ? "Red: cable desconectado" : cfg.Apipa ? "Red: sin internet (169.254…)" : internet ? "Red: con internet" : "Red: sin internet", 12, internet ? new Color("#9ff7b6") : new Color("#ffd27a"));
        Texto(pantalla.Position + new Vector2(8, 66), cfg is null ? "" : $"IP {cfg.Ip}", 12, Colors.White, Tema.Mono);
        DrawRect(new Rect2(mon.Position.X + 80, mon.End.Y, 30, 24), new Color("#2d3439"));
        DrawRect(new Rect2(mon.Position.X + 50, mon.End.Y + 22, 90, 8), new Color("#2d3439"));
        var torre = new Rect2(820, 440, 120, 150);
        Caja(torre, new Color("#2f353a"), new Color("#15191c"), 3);
        Led(torre.Position + new Vector2(20, 20), "azul", 4);
        var nic = new Rect2(torre.Position + new Vector2(40, 110), new Vector2(34, 26));
        Puerto(nic, e.Es("cable.cliente", "conectado"));
        Agregar(mon, $"Pantalla de {e["pc.nombre"]}",
            ("Abrir la terminal (pestaña Herramientas)", () => Taller.Mensaje("La terminal está en la pestaña «Herramientas», a la derecha.", false)),
            ($"Adaptador de red: habilitar", () => Taller.Hacer("red_adaptador", P(("valor", "habilitado")))),
            ("Obtener IP automáticamente (DHCP)", () => Taller.Hacer("red_pc_dhcp")));
        // cable de la PC al switch
        var colCli = e.Es("cable.cliente.estado", "ok") ? new Color("#f2c14e") : new Color("#c9a24a");
        if (e.Es("cable.cliente", "conectado"))
        {
            Cable(Abajo(PuertoSwitch(4)) - new Vector2(0, 22), nic.GetCenter(), colCli, 6, 120);
            if (!e.Es("cable.cliente.estado", "ok")) DrawCircle(new Vector2(690, 520), 6, new Color("#6b5a2c"));   // pliegue aplastado
        }
        else Cable(nic.GetCenter(), new Vector2(760, 590), colCli, 6, 10);
        Agregar(new Rect2(640, 470, 160, 60), $"Cable de red de {e["pc.nombre"]}",
            ("Conectar el cable", () => Taller.Hacer("red_conectar_cliente")),
            ("Probar el cable con el probador", () => Probar("cliente")),
            ("Cambiar por un cable nuevo", () => Taller.Hacer("red_cambiar_cable_cliente")));

        // ---- cable del proveedor (arrastrable) ----
        var colWan = e.Es("cable.wan.estado", "ok") ? new Color("#e0e4e6") : new Color("#bdb6a8");
        var desde = Abajo(PuertoModem);
        var idx = System.Array.IndexOf(PuertosRouter, e["cable.wan"]);
        var hasta = idx >= 0 ? Abajo(PuertoRouter(idx)) : new Vector2(300, 300);
        Cable(desde, hasta, colWan, 6, 90);
        if (!e.Es("cable.wan.estado", "ok")) DrawLine(desde.Lerp(hasta, 0.5f) + new Vector2(-6, 70), desde.Lerp(hasta, 0.5f) + new Vector2(6, 78), new Color("#7a2a1a"), 3);
        var conector = new Rect2(hasta - new Vector2(14, 22), new Vector2(28, 24));
        DrawRect(conector, new Color("#d7dde0"));
        DrawRect(conector, new Color("#6d7a80"), false, 2);
        Zonas.Add(new Zona
        {
            R = conector.Grow(6), Nombre = "Conector del cable del proveedor (arrástralo a un puerto)",
            Opciones = new() { },
            AlSoltar = puerto => Taller.Hacer("red_conectar_wan", P(("puerto", puerto))),
        });
        Agregar(new Rect2(desde.Lerp(hasta, 0.5f) + new Vector2(-50, 50), new Vector2(100, 40)), "Cable del proveedor",
            ("Probar el cable con el probador", () => Probar("wan")),
            ("Cambiar por un cable nuevo", () => Taller.Hacer("red_cambiar_cable_wan")));

        Texto(new Vector2(320, 450), "Arrastra el conector del cable del proveedor al puerto correcto.", 13, new Color("#9fb2bc"));
        Texto(new Vector2(320, 470), "Haz clic en cada equipo o cable para ver qué puedes hacer.", 13, new Color("#9fb2bc"));
    }

    /// <summary>Puerto del router que va al switch (LAN1, o LAN2 si alguien puso el cable del proveedor en LAN1).</summary>
    static int Uplink(EstadoEquipo e) => e["cable.wan"] == "lan1" ? 2 : 1;

    protected override void DibujarArrastre(Vector2 p)
    {
        Cable(Abajo(PuertoModem), p, new Color("#e0e4e6"), 6, 60);
        DrawRect(new Rect2(p - new Vector2(14, 12), new Vector2(28, 24)), new Color("#d7dde0"));
    }

    static string Luz(string l) => l switch { "verde" => "verde fija", "parpadeo" => "verde parpadeando", "ambar" => "ámbar", "rojo" => "roja", _ => "apagada" };

    static string LucesTexto(Dictionary<string, string> l, params (string k, string n)[] orden) =>
        string.Join(" · ", orden.Select(x => $"{x.n}: {Luz(l[x.k])}"));

    void Probar(string cual)
    {
        _probador = SimRed.ProbarCable(E, cual);
        Taller.Observar(cual == "wan" ? "Probador en el cable del proveedor" : "Probador en el cable de la PC", _probador, _probador.Contains("FALLA"));
    }

    void Llamar()
    {
        if (E.Es("modem.enlace", "ok"))
        {
            Taller.Observar("Llamada al proveedor", "El proveedor revisa: «Su línea de fibra está bien, la ONT tiene señal. El problema debe estar dentro de su red».");
            return;
        }
        Taller.Hacer("red_escalar_proveedor");
    }

    void Comando(string linea)
    {
        var salida = SimRed.Terminal(E, linea);
        _terminal.Add("C:\\> " + linea);
        _terminal.AddRange(salida.Split('\n'));
        while (_terminal.Count > 60) _terminal.RemoveAt(0);
        if (linea.Trim().StartsWith("ipconfig /renew", System.StringComparison.OrdinalIgnoreCase))
        {
            Taller.Hacer("red_renovar");
            return;
        }
        Taller.Observar(linea, salida.Split('\n').FirstOrDefault(x => x.Trim() != "") ?? "");
    }

    public override void Herramientas(VBoxContainer v)
    {
        var e = E;
        // terminal
        v.AddChild(Taller.Titulo($"Terminal de {e["pc.nombre"]}"));
        var texto = new Label { Text = _terminal.Count == 0 ? "Escribe un comando: ipconfig, ipconfig /all, ipconfig /renew, ping, tracert, nslookup" : string.Join("\n", _terminal.TakeLast(24)), AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        texto.AddThemeFontOverride("font", Tema.Mono);
        texto.AddThemeFontSizeOverride("font_size", 13);
        texto.AddThemeColorOverride("font_color", Tema.CodigoTinta);
        v.AddChild(Taller.CajaConsola(texto));
        var entrada = Taller.EntradaTerminal("ping 8.8.8.8", Historial, new[] { "ipconfig", "ipconfig /all", "ipconfig /renew", "ipconfig /release", "ping ", "tracert ", "nslookup " }, Comando);
        v.AddChild(entrada);
        var gw = e["router.lan.ip"];
        v.AddChild(Taller.Fila(
            Taller.Boton("ipconfig /all", () => Comando("ipconfig /all")),
            Taller.Boton($"ping {gw}", () => Comando("ping " + gw), "Probar si llega al router (puerta de enlace)"),
            Taller.Boton("ping 8.8.8.8", () => Comando("ping 8.8.8.8"), "Probar si sale a internet"),
            Taller.Boton("nslookup google.com", () => Comando("nslookup google.com"), "Probar si resuelve nombres (DNS)"),
            Taller.Boton("tracert 8.8.8.8", () => Comando("tracert 8.8.8.8")),
            Taller.Boton("ipconfig /renew", () => Comando("ipconfig /renew"))));

        // configuración de red de la PC
        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo($"Configuración de red de {e["pc.nombre"]}"));
        v.AddChild(Tema.Parrafo($"Adaptador: {e["pc.adaptador"]} · Modo: {(e.Es("pc.modo", "dhcp") ? "automático (DHCP)" : "IP fija")}", 14));
        var ip = new LineEdit { Text = e.Es("pc.modo", "estatica") ? e["pc.ip"] : "", PlaceholderText = "IP", CustomMinimumSize = new Vector2(130, 0) };
        var masc = new LineEdit { Text = e.Es("pc.modo", "estatica") ? e["pc.mascara"] : "255.255.255.0", PlaceholderText = "Máscara", CustomMinimumSize = new Vector2(130, 0) };
        var gwe = new LineEdit { Text = e.Es("pc.modo", "estatica") ? e["pc.gateway"] : "", PlaceholderText = "Puerta de enlace", CustomMinimumSize = new Vector2(130, 0) };
        var dns = new LineEdit { Text = e.Es("pc.modo", "estatica") ? e["pc.dns"] : "", PlaceholderText = "DNS", CustomMinimumSize = new Vector2(110, 0) };
        v.AddChild(Taller.Fila(ip, masc, gwe, dns));
        v.AddChild(Taller.Fila(
            Taller.Boton("Guardar IP fija", () => Taller.Hacer("red_pc_estatica", P(("ip", ip.Text), ("mascara", masc.Text), ("gateway", gwe.Text), ("dns", dns.Text)))),
            Taller.Boton("Obtener IP automáticamente", () => Taller.Hacer("red_pc_dhcp")),
            Taller.Boton(e.Es("pc.adaptador", "habilitado") ? "Deshabilitar adaptador" : "Habilitar adaptador",
                () => Taller.Hacer("red_adaptador", P(("valor", e.Es("pc.adaptador", "habilitado") ? "deshabilitado" : "habilitado"))))));

        // panel web del router
        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo($"Panel web del router (http://{gw}, desde la laptop de soporte)"));
        if (!SimRed.RouterVivo(e))
            v.AddChild(Tema.Parrafo("La página no carga: el router no responde.", 14, null, Tema.Aviso));
        else
        {
            var libres = SimRed.LibresDhcp(e);
            v.AddChild(Taller.CajaConsola(Taller.Consola(
                $"Estado WAN: {(SimRed.WanOk(e) ? "Conectado · IP pública 181.65.12.40" : !e.Es("cable.wan", "wan") ? "Desconectado (no hay cable en el puerto WAN)" : !e.Es("modem.enlace", "ok") ? "Sin respuesta del proveedor" : "Sin enlace")}\n" +
                $"LAN: {gw} / 255.255.255.0\n" +
                $"DHCP: {(e.Es("router.dhcp", "si") ? "activado" : "DESACTIVADO")} · rango .{e["router.dhcp.inicio"]} a .{e["router.dhcp.fin"]} · ocupadas {e["router.dhcp.ocupadas"]} · libres {System.Math.Max(0, libres)}\n" +
                $"DNS entregado: {e["router.dns"]}")));
            var ini = new SpinBox { MinValue = 2, MaxValue = 253, Value = e.Int("router.dhcp.inicio") };
            var fin = new SpinBox { MinValue = 2, MaxValue = 253, Value = e.Int("router.dhcp.fin") };
            v.AddChild(Taller.Fila(
                Taller.Boton(e.Es("router.dhcp", "si") ? "Desactivar DHCP" : "Activar DHCP", () => Taller.Hacer("red_dhcp", P(("valor", e.Es("router.dhcp", "si") ? "no" : "si")))),
                Tema.Etiqueta("Rango: desde .", 14), ini, Tema.Etiqueta("hasta .", 14), fin,
                Taller.Boton("Guardar rango", () => Taller.Hacer("red_rango_dhcp", P(("inicio", ((int)ini.Value).ToString()), ("fin", ((int)fin.Value).ToString()))))));
            var dnsR = new LineEdit { Text = e["router.dns"], CustomMinimumSize = new Vector2(140, 0) };
            v.AddChild(Taller.Fila(Tema.Etiqueta("DNS:", 14), dnsR, Taller.Boton("Guardar DNS", () => Taller.Hacer("red_dns_router", P(("dns", dnsR.Text))))));
        }

        // probador y proveedor
        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo("Probador de cables y proveedor"));
        v.AddChild(Taller.Fila(
            Taller.Boton("Probar cable del proveedor", () => Probar("wan")),
            Taller.Boton($"Probar cable de {e["pc.nombre"]}", () => Probar("cliente")),
            Taller.Boton("Llamar al proveedor", Llamar)));
        if (_probador is not null) v.AddChild(Taller.CajaConsola(Taller.Consola(_probador)));
    }
}
