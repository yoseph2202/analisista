using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Analisista.Core.Soporte;

/// <summary>
/// Simula la red de una oficina: equipo del proveedor → router (WAN, LAN, DHCP, DNS) → switch → la PC de quien
/// reportó. Todo es ficticio: los comandos (ping, ipconfig, tracert, nslookup) se calculan a partir del estado,
/// nunca tocan la red real de la computadora del jugador.
/// </summary>
public sealed class SimRed : ISimulador
{
    public string Tipo => "red";
    public static readonly string[] DnsPublicos = { "8.8.8.8", "8.8.4.4", "1.1.1.1", "1.0.0.1" };
    const string IpWan = "181.65.12.40", PuertaIsp = "181.65.12.1";

    public sealed record ConfigIp(string Ip, string Mascara, string Gateway, string Dns, bool Apipa, bool Dhcp);

    public void Preparar(EstadoEquipo e)
    {
        if (e["pc.lease"] == "ok" && e["pc.lease.ip"] == "") e["pc.lease.ip"] = IpDeLease(e);
    }

    static string Subred(EstadoEquipo e) => e["var.subred"] != "" ? e["var.subred"] : string.Join('.', e["router.lan.ip"].Split('.').Take(3));
    static string IpDeLease(EstadoEquipo e) => $"{Subred(e)}.{e.Int("router.dhcp.inicio") + Math.Max(0, e.Int("router.dhcp.ocupadas"))}";

    // ---------- capas ----------

    public static bool RouterVivo(EstadoEquipo e) => e.Es("router.encendido", "si") && e.Es("router.colgado", "no");
    public static bool Enlace(EstadoEquipo e) =>
        e.Es("pc.adaptador", "habilitado") && e.Es("cable.cliente", "conectado") && e.Es("cable.cliente.estado", "ok") && e.Es("switch.encendido", "si") && e.Es("switch.puerto", "activo");
    public static bool WanOk(EstadoEquipo e) => RouterVivo(e) && e.Es("cable.wan", "wan") && e.Es("cable.wan.estado", "ok") && e.Es("modem.enlace", "ok");
    public static int LibresDhcp(EstadoEquipo e) => e.Int("router.dhcp.fin") - e.Int("router.dhcp.inicio") + 1 - e.Int("router.dhcp.ocupadas");
    public static bool DhcpSirve(EstadoEquipo e) => RouterVivo(e) && e.Es("router.dhcp", "si") && LibresDhcp(e) > 0;

    /// <summary>Configuración IP efectiva de la PC, o null si no hay adaptador o no hay enlace.</summary>
    public static ConfigIp? Config(EstadoEquipo e)
    {
        if (!e.Es("pc.adaptador", "habilitado") || !Enlace(e)) return null;
        if (e["pc.modo"] == "estatica")
            return new(Ip.Normal(e["pc.ip"]), Ip.Normal(e["pc.mascara"]), Ip.Normal(e["pc.gateway"]), Ip.Normal(e["pc.dns"]), false, false);
        if (e["pc.lease"] == "ok")
        {
            var ip = e["pc.lease.ip"] != "" ? e["pc.lease.ip"] : IpDeLease(e);
            return new(ip, "255.255.255.0", e["router.lan.ip"], e["router.lan.ip"], false, true);
        }
        var h = e["pc.nombre"].Sum(ch => (int)ch) % 200 + 20;   // estable entre sesiones
        return new($"169.254.{h}.{h % 97 + 3}", "255.255.0.0", "", "", true, true);
    }

    public static bool Conflicto(EstadoEquipo e, ConfigIp c) => !c.Apipa && (c.Ip == Ip.Normal(e["impresora.ip"]) || c.Ip == e["router.lan.ip"]);

    public static bool LlegaPuerta(EstadoEquipo e, ConfigIp? c) =>
        c is not null && !c.Apipa && Ip.Valida(c.Ip) && Ip.MascaraValida(c.Mascara) && RouterVivo(e) && c.Gateway == e["router.lan.ip"]
        && Ip.MismaRed(c.Ip, c.Mascara, c.Gateway) && Ip.MismaRed(c.Ip, "255.255.255.0", e["router.lan.ip"]) && !Conflicto(e, c);

    /// <summary>¿Hay respuesta de un equipo de la red local (impresora, otra PC)?</summary>
    public static bool LlegaLocal(EstadoEquipo e, ConfigIp? c, string destino) =>
        c is not null && !c.Apipa && Ip.Valida(c.Ip) && Ip.MascaraValida(c.Mascara) && Ip.MismaRed(c.Ip, c.Mascara, destino)
        && Ip.MismaRed(c.Ip, "255.255.255.0", e["router.lan.ip"]) && !Conflicto(e, c);

    public static bool Internet(EstadoEquipo e, ConfigIp? c) => LlegaPuerta(e, c) && WanOk(e);

    public static bool DnsValido(string dns) => DnsPublicos.Contains(Ip.Normal(dns));

    public static bool DnsOk(EstadoEquipo e, ConfigIp? c)
    {
        if (c is null || !Internet(e, c)) return false;
        if (c.Dns == e["router.lan.ip"]) return DnsValido(e["router.dns"]);
        return DnsValido(c.Dns);
    }

    // ---------- ISimulador ----------

    public List<string> Problemas(EstadoEquipo e)
    {
        var r = new List<string>();
        var c = Config(e);
        if (!RouterVivo(e)) r.Add(e.Es("router.encendido", "si") ? "El router no responde (está colgado)." : "El router está apagado.");
        if (!e.Es("switch.encendido", "si")) r.Add("El switch está apagado.");
        if (RouterVivo(e) && !WanOk(e))
            r.Add(e.Es("modem.enlace", "ok") ? "El router no recibe internet por su puerto WAN." : "El proveedor de internet no tiene enlace.");
        if (!e.Es("router.dhcp", "si")) r.Add("El DHCP del router está apagado: los equipos que se reinicien no recibirán IP.");
        else if (LibresDhcp(e) <= 0) r.Add("El rango del DHCP está lleno: los equipos nuevos no recibirán IP.");
        if (!DnsValido(e["router.dns"])) r.Add("El router entrega un DNS que no existe.");
        if (c is null) r.Add($"{e["pc.nombre"]} no tiene conexión de red (sin enlace o adaptador apagado).");
        else if (c.Apipa) r.Add($"{e["pc.nombre"]} no recibió IP del DHCP (tiene {c.Ip}).");
        else if (Conflicto(e, c)) r.Add($"{e["pc.nombre"]} usa una IP que ya tiene otro equipo.");
        else if (!LlegaPuerta(e, c)) r.Add($"{e["pc.nombre"]} no llega a la puerta de enlace.");
        else if (!Internet(e, c)) r.Add($"{e["pc.nombre"]} no sale a internet.");
        else if (!DnsOk(e, c)) r.Add($"{e["pc.nombre"]} no puede resolver nombres (DNS).");
        return r;
    }

    public string? Calcular(string nombre, EstadoEquipo e) => nombre switch
    {
        "pc_sale" => DnsOk(e, Config(e)) ? "si" : "no",
        "wan" => WanOk(e) ? "si" : "no",
        _ => null,
    };

    public bool Regla(string regla, string valor, EstadoEquipo e) => regla switch
    {
        "dns_valido" => DnsValido(valor),
        "ip" => Ip.Valida(valor),
        _ => false,
    };

    public string Especial(string especial, EstadoEquipo e, IReadOnlyDictionary<string, string> p)
    {
        switch (especial)
        {
            case "renovar_ip":
            {
                if (!e.Es("pc.adaptador", "habilitado")) return "No hay ningún adaptador habilitado para renovar.";
                if (e["pc.modo"] == "estatica") return "El adaptador tiene IP fija: /renew no cambia nada (DHCP no está habilitado).";
                if (!Enlace(e)) { e["pc.lease"] = "apipa"; return "Se produjo un error al renovar la interfaz Ethernet: el medio está desconectado."; }
                if (!DhcpSirve(e))
                {
                    e["pc.lease"] = "apipa";
                    e["pc.lease.ip"] = "";
                    return "Se produjo un error al renovar la interfaz Ethernet: se agotó el tiempo de espera para el servidor DHCP.";
                }
                if (e["pc.lease"] != "ok")
                {
                    e["pc.lease"] = "ok";
                    e["pc.lease.ip"] = IpDeLease(e);
                    e["router.dhcp.ocupadas"] = (e.Int("router.dhcp.ocupadas") + 1).ToString();
                }
                return $"{e["pc.nombre"]} recibió la dirección {e["pc.lease.ip"]} del servidor DHCP ({e["router.lan.ip"]}).";
            }
            case "validar_rango":
            {
                var i = e.Int("router.dhcp.inicio"); var f = e.Int("router.dhcp.fin");
                if (i < 2 || f > 254 || f < i) return "El router rechazó el rango: tiene que estar entre .2 y .254 y el inicio antes que el fin.";
                // las direcciones ya entregadas siguen ocupadas
                return $"Rango DHCP: .{i} a .{f} ({f - i + 1} direcciones, {Math.Max(0, LibresDhcp(e))} libres).";
            }
            case "escalar":
                return "Llamaste al proveedor y abriste un reporte de avería. Te avisarán cuando lo resuelvan.";
        }
        return "";
    }

    // ---------- herramientas de diagnóstico (simuladas) ----------

    /// <summary>Luces del router: power, internet y LAN1..4 ("verde", "ambar", "rojo", "apagado", "parpadeo").</summary>
    public static Dictionary<string, string> LucesRouter(EstadoEquipo e)
    {
        var l = new Dictionary<string, string>();
        if (!e.Es("router.encendido", "si")) { foreach (var k in new[] { "power", "internet", "lan1", "lan2", "lan3", "lan4" }) l[k] = "apagado"; return l; }
        if (e.Es("router.colgado", "si")) { foreach (var k in new[] { "power", "internet", "lan1", "lan2", "lan3", "lan4" }) l[k] = "ambar"; return l; }
        l["power"] = "verde";
        l["internet"] = !e.Es("cable.wan", "wan") || !e.Es("cable.wan.estado", "ok") ? "apagado" : e.Es("modem.enlace", "ok") ? "verde" : "rojo";
        // LAN1 va al switch (LAN2 si el cable del proveedor ocupa LAN1); el puerto con el cable del proveedor se enciende
        var uplink = e["cable.wan"] == "lan1" ? 2 : 1;
        for (var i = 1; i <= 4; i++)
        {
            var k = "lan" + i;
            l[k] = i == uplink && e.Es("switch.encendido", "si") ? "parpadeo" : e["cable.wan"] == k && e.Es("cable.wan.estado", "ok") ? "verde" : "apagado";
        }
        return l;
    }

    public static Dictionary<string, string> LucesModem(EstadoEquipo e) => new()
    {
        ["power"] = "verde",
        ["pon"] = e.Es("modem.enlace", "ok") ? "verde" : "parpadeo",
        ["los"] = e.Es("modem.enlace", "ok") ? "apagado" : "rojo",
        ["lan"] = e.Es("cable.wan.estado", "ok") && e["cable.wan"] != "desconectado" ? "verde" : "apagado",
    };

    /// <summary>Luz del puerto del switch donde llega la PC.</summary>
    public static string LuzPuertoSwitch(EstadoEquipo e) =>
        !e.Es("switch.encendido", "si") || !e.Es("switch.puerto", "activo") ? "apagado" : Enlace(e) ? "parpadeo" : "apagado";

    /// <summary>Probador de cables: muestra los 8 hilos de cada extremo.</summary>
    public static string ProbarCable(EstadoEquipo e, string cual)
    {
        var danado = cual == "wan" ? !e.Es("cable.wan.estado", "ok") : !e.Es("cable.cliente.estado", "ok");
        var sb = new StringBuilder(cual == "wan" ? "Cable proveedor → router\n" : $"Cable de {e["pc.nombre"]}\n");
        for (var i = 1; i <= 8; i++)
        {
            var roto = danado && (i == 3 || i == 6);
            sb.Append($"  hilo {i}: {(roto ? "✗ abierto" : $"✓ {i}–{i}")}\n");
        }
        sb.Append(danado ? "Resultado: FALLA (par 3-6 abierto). El cable no sirve." : "Resultado: OK. Los 8 hilos tienen continuidad.");
        return sb.ToString();
    }

    public static string Ipconfig(EstadoEquipo e, bool todo)
    {
        var sb = new StringBuilder("Configuración IP de Windows\n\n");
        if (!e.Es("pc.adaptador", "habilitado")) return sb.Append("(No hay adaptadores de red habilitados.)").ToString();
        sb.Append("Adaptador de Ethernet Ethernet:\n\n");
        if (todo) sb.Append("   Descripción . . . . . . . . . . . . . . : Controladora Ethernet Gigabit\n   Dirección física. . . . . . . . . . . . : 3C-52-82-1A-7F-0D\n");
        var c = Config(e);
        if (c is null) return sb.Append("   Estado de los medios. . . . . . . . . . . : medios desconectados\n").ToString();
        if (todo) sb.Append($"   DHCP habilitado . . . . . . . . . . . . . : {(c.Dhcp ? "sí" : "no")}\n");
        if (c.Apipa)
            sb.Append($"   Dirección IPv4 de configuración automática: {c.Ip}(Preferido)\n   Máscara de subred . . . . . . . . . . . . : {c.Mascara}\n   Puerta de enlace predeterminada . . . . . :\n");
        else
        {
            var dup = Conflicto(e, c) ? "(Duplicado)" : todo ? "(Preferido)" : "";
            sb.Append($"   Dirección IPv4. . . . . . . . . . . . . . : {c.Ip}{dup}\n   Máscara de subred . . . . . . . . . . . . : {c.Mascara}\n   Puerta de enlace predeterminada . . . . . : {c.Gateway}\n");
        }
        if (todo)
        {
            if (c.Dhcp && !c.Apipa) sb.Append($"   Servidor DHCP . . . . . . . . . . . . . . : {e["router.lan.ip"]}\n");
            sb.Append($"   Servidores DNS. . . . . . . . . . . . . . : {(c.Dns == "" ? "(ninguno)" : c.Dns)}\n");
        }
        if (!c.Apipa && Conflicto(e, c)) sb.Append("\nAdvertencia: otro equipo de la red usa la misma dirección IP.\n");
        return sb.ToString();
    }

    static string Resolver(string destino, out bool esNombre)
    {
        esNombre = !Ip.Valida(destino);
        if (!esNombre) return Ip.Normal(destino);
        return destino.ToLowerInvariant() switch
        {
            "google.com" or "www.google.com" => "142.250.78.14",
            "andesdata.pe" or "www.andesdata.pe" => "190.12.88.21",
            "dns.google" => "8.8.8.8",
            _ => "104.18.32.7",
        };
    }

    enum Llega { Si, Intermitente, NoEnlace, Inaccesible, Tiempo, SinDns }

    static Llega Alcance(EstadoEquipo e, string destinoIp, bool porNombre)
    {
        var c = Config(e);
        if (c is null) return Llega.NoEnlace;
        if (destinoIp == "127.0.0.1" || destinoIp == c.Ip) return Llega.Si;
        if (c.Apipa) return Llega.Inaccesible;
        if (porNombre && !DnsOk(e, c)) return Llega.SinDns;
        var conflicto = Conflicto(e, c);
        var local = Ip.MismaRed(destinoIp, "255.255.255.0", e["router.lan.ip"]);
        if (local)
        {
            if (destinoIp == e["router.lan.ip"]) return LlegaPuerta(e, c) ? Llega.Si : conflicto ? Llega.Intermitente : !Ip.MismaRed(c.Ip, c.Mascara, destinoIp) ? Llega.Inaccesible : Llega.Tiempo;
            if (destinoIp == Ip.Normal(e["impresora.ip"])) return LlegaLocal(e, c, destinoIp) ? Llega.Si : conflicto ? Llega.Intermitente : !Ip.MismaRed(c.Ip, c.Mascara, destinoIp) ? Llega.Inaccesible : Llega.Tiempo;
            return Llega.Tiempo;   // nadie tiene esa IP
        }
        if (!LlegaPuerta(e, c)) return conflicto ? Llega.Intermitente : Ip.MismaRed(c.Ip, c.Mascara, c.Gateway) || c.Gateway == "" ? Llega.Tiempo : Llega.Inaccesible;
        return WanOk(e) ? Llega.Si : Llega.Tiempo;
    }

    public static string Ping(EstadoEquipo e, string destino)
    {
        destino = destino.Trim();
        if (destino == "") return "Uso: ping <destino>   (por ejemplo: ping 8.8.8.8  o  ping google.com)";
        var ip = Resolver(destino, out var nombre);
        var r = Alcance(e, ip, nombre);
        if (r == Llega.SinDns || (nombre && r == Llega.NoEnlace))
            return $"La solicitud de ping no pudo encontrar el host {destino}. Compruebe el nombre y vuelva a intentarlo.";
        var c = Config(e);
        var sb = new StringBuilder(nombre ? $"Haciendo ping a {destino} [{ip}] con 32 bytes de datos:\n" : $"Haciendo ping a {ip} con 32 bytes de datos:\n");
        var recibidos = 0;
        var rnd = new Random(destino.Length * 31 + ip.Length);
        for (var i = 0; i < 4; i++)
        {
            switch (r)
            {
                case Llega.Si:
                case Llega.Intermitente when i % 2 == 0:
                    var ms = ip == "127.0.0.1" || ip == c?.Ip ? "<1" : Ip.MismaRed(ip, "255.255.255.0", e["router.lan.ip"]) ? $"={rnd.Next(1, 3)}" : $"={rnd.Next(11, 19)}";
                    sb.Append($"Respuesta desde {ip}: bytes=32 tiempo{ms}ms TTL={(Ip.MismaRed(ip, "255.255.255.0", e["router.lan.ip"]) ? 64 : 117)}\n");
                    recibidos++;
                    break;
                case Llega.NoEnlace: sb.Append("Error general.\n"); break;
                case Llega.Inaccesible: sb.Append($"Respuesta desde {c?.Ip}: Host de destino inaccesible.\n"); break;
                default: sb.Append("Tiempo de espera agotado para esta solicitud.\n"); break;
            }
        }
        var perdidos = r == Llega.Inaccesible ? 0 : 4 - recibidos;   // Windows cuenta "inaccesible" como recibido
        sb.Append($"\nEstadísticas de ping para {ip}:\n    Paquetes: enviados = 4, recibidos = {4 - perdidos}, perdidos = {perdidos}\n    ({perdidos * 25}% perdidos),");
        return sb.ToString();
    }

    public static string Tracert(EstadoEquipo e, string destino)
    {
        destino = destino.Trim();
        if (destino == "") return "Uso: tracert <destino>";
        var ip = Resolver(destino, out var nombre);
        var c = Config(e);
        if (nombre && !DnsOk(e, c)) return $"No se puede resolver el nombre de destino {destino}.";
        var sb = new StringBuilder($"Traza a la dirección {destino}{(nombre ? $" [{ip}]" : "")}\nsobre un máximo de 30 saltos:\n\n");
        if (c is null) return sb.Append("Error general de transmisión: no hay enlace de red.").ToString();
        if (c.Apipa || !LlegaPuerta(e, c))
        {
            for (var i = 1; i <= 4; i++) sb.Append($"  {i}     *        *        *     Tiempo de espera agotado para esta solicitud.\n");
            return sb.Append("  ...\nTraza incompleta: no responde ni el primer salto (la puerta de enlace).").ToString();
        }
        sb.Append($"  1    <1 ms    <1 ms    <1 ms  {e["router.lan.ip"]}\n");
        if (Ip.MismaRed(ip, "255.255.255.0", e["router.lan.ip"])) return sb.Append("\nTraza completa.").ToString();
        if (!WanOk(e))
        {
            for (var i = 2; i <= 4; i++) sb.Append($"  {i}     *        *        *     Tiempo de espera agotado para esta solicitud.\n");
            return sb.Append("  ...\nTraza incompleta: después del router no responde nadie (problema con el enlace a internet).").ToString();
        }
        sb.Append($"  2     3 ms     2 ms     3 ms  {PuertaIsp}\n  3     6 ms     5 ms     6 ms  10.240.0.9\n  4    12 ms    11 ms    12 ms  72.14.215.66\n");
        sb.Append($"  5    14 ms    13 ms    14 ms  {(nombre ? destino : ip)} [{ip}]\n\nTraza completa.");
        return sb.ToString();
    }

    public static string Nslookup(EstadoEquipo e, string nombre)
    {
        var c = Config(e);
        var servidor = c is null || c.Dns == "" ? "" : c.Dns;
        if (servidor == "") return "*** No se puede encontrar ningún servidor DNS configurado.";
        var etiqueta = servidor == e["router.lan.ip"] ? "router.local" : DnsValido(servidor) ? "dns.google" : "Desconocido";
        var sb = new StringBuilder($"Servidor:  {etiqueta}\nAddress:  {servidor}\n\n");
        nombre = nombre.Trim();
        if (nombre == "") return sb.Append("(Escribe un nombre: nslookup google.com)").ToString();
        if (!Internet(e, c) && !(servidor == e["router.lan.ip"] && LlegaPuerta(e, c)))
            return sb.Append("DNS request timed out.\n    timeout was 2 seconds.\n*** Se agotó el tiempo de espera de la solicitud").ToString();
        if (!DnsOk(e, c))
            return sb.Append(servidor == e["router.lan.ip"]
                ? $"*** {etiqueta} no encuentra {nombre}: Server failed\n(el router reenvía las consultas a {e["router.dns"]})"
                : "DNS request timed out.\n    timeout was 2 seconds.\n*** Se agotó el tiempo de espera de la solicitud").ToString();
        return sb.Append($"Respuesta no autoritativa:\nNombre:  {nombre}\nAddress:  {Resolver(nombre, out _)}").ToString();
    }

    /// <summary>Terminal simulada: interpreta una línea de comando. Nunca ejecuta nada en la computadora real.</summary>
    public static string Terminal(EstadoEquipo e, string linea)
    {
        var partes = linea.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length == 0) return "";
        var cmd = partes[0].ToLowerInvariant();
        var arg = partes.Length > 1 ? string.Join(' ', partes.Skip(1)) : "";
        return cmd switch
        {
            "ping" => Ping(e, arg.Replace("-t", "").Trim()),
            "ipconfig" when arg.ToLowerInvariant() == "/all" => Ipconfig(e, true),
            "ipconfig" when arg.ToLowerInvariant() is "/renew" or "/release" => "(Usa el botón «ipconfig /renew» del panel: queda anotado en el ticket.)",
            "ipconfig" => Ipconfig(e, false),
            "tracert" => Tracert(e, arg),
            "nslookup" => Nslookup(e, arg),
            "cls" or "clear" => "\f",
            "help" or "ayuda" or "?" => "Comandos disponibles (simulados): ping, ipconfig, ipconfig /all, tracert, nslookup, cls",
            _ => $"\"{partes[0]}\" no se reconoce como un comando interno o externo.\nEscribe «ayuda» para ver los comandos de esta terminal simulada.",
        };
    }
}
