using System.Collections.Generic;
using System.Linq;

namespace Analisista.Core.Soporte;

/// <summary>
/// Simula la consola del SOC (centro de operaciones de seguridad) para un caso: el correo de una persona,
/// su cuenta (bloqueo, contraseña, verificación en dos pasos, sesiones abiertas), el firewall de la empresa
/// (reglas y IP bloqueadas), el filtro de correo (dominios bloqueados) y el antivirus de su PC (firmas,
/// aislamiento de la red y escaneo). Todo ficticio: dominios y direcciones IP reservados para documentación.
/// </summary>
public sealed class SimSeguridad : ISimulador
{
    public string Tipo => "seguridad";
    public const string DominioEmpresa = "andesdata.pe";

    public void Preparar(EstadoEquipo e) { }

    static List<string> Lista(EstadoEquipo e, string k) => e[k].Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries).ToList();
    public static List<string> Bloqueadas(EstadoEquipo e) => Lista(e, "fw.bloqueadas");
    public static List<string> Dominios(EstadoEquipo e) => Lista(e, "filtro.bloqueados");
    public static bool IpBloqueada(EstadoEquipo e) => e["ataque.ip"] != "" && Bloqueadas(e).Contains(e["ataque.ip"]);
    public static bool DominioBloqueado(EstadoEquipo e) => e["correo.dominio"] != "" && Dominios(e).Contains(e["correo.dominio"].ToLowerInvariant());
    public static bool AtaqueEnCurso(EstadoEquipo e) => e.Es("ataque.activo", "si") && !IpBloqueada(e);
    static bool Interna(string ip) => ip.StartsWith("10.") || ip.StartsWith("192.168.") || ip.StartsWith("172.16.");
    public static string Usuario(EstadoEquipo e) => e["usr.nombre"];

    /// <summary>Nombre de usuario de la empresa: inicial del nombre + apellido, sin tildes (Rosa Quispe → rquispe).</summary>
    public static string UsuarioDe(string nombreCompleto)
    {
        var partes = nombreCompleto.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        var u = (partes.Length > 1 ? partes[0][..1] + partes[1] : partes[0]).ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        return new string(u.Where(c => c is >= 'a' and <= 'z').ToArray());
    }

    /// <summary>Correo sospechoso tal como lo ve la persona (asunto, remitente que aparenta, texto).</summary>
    public static (string remitente, string asunto, string cuerpo) Correo(EstadoEquipo e) => (
        "Soporte Andes Data <soporte@" + e["correo.dominio"] + ">",
        e["correo.asunto"],
        "Estimado colaborador: detectamos un acceso inusual en su cuenta. Para evitar el bloqueo, confirme su contraseña en las próximas 2 horas desde el siguiente enlace: «Verificar mi cuenta».");

    /// <summary>Cabeceras técnicas del correo: de dónde viene de verdad.</summary>
    public static string Cabeceras(EstadoEquipo e) =>
        $"From: soporte@{e["correo.dominio"]}\nReturn-Path: <bounce@{e["correo.dominio"]}>\nReceived: from mail.{e["correo.dominio"]} ({e["correo.ip"]})\nSPF: FALLÓ ({e["correo.dominio"]} no es un dominio de la empresa)\nDominio real de la empresa: {DominioEmpresa}";

    public static string Enlace(EstadoEquipo e) => $"https://login.{e["correo.dominio"]}/verificar?u={Usuario(e)}";

    /// <summary>Registro de inicios de sesión de la cuenta (lo más reciente arriba).</summary>
    public static List<string> RegistroLogin(EstadoEquipo e)
    {
        var l = new List<string>();
        var u = Usuario(e);
        if (AtaqueEnCurso(e) || e.Es("ataque.activo", "si"))
        {
            var n = AtaqueEnCurso(e) ? "en curso" : "detenido por el firewall";
            for (var i = 0; i < 4; i++) l.Add($"10:{42 - i:00}  {u}  FALLÓ  contraseña incorrecta  desde {e["ataque.ip"]} (extranjero)");
            l.Add($"…  237 intentos fallidos desde {e["ataque.ip"]} en 20 minutos ({n})");
        }
        if (e.Es("usr.clave", "olvidada"))
        {
            l.Add($"09:12  {u}  FALLÓ  contraseña incorrecta  desde {e["pc.ip"]} (su PC, piso 3)");
            l.Add($"09:11  {u}  FALLÓ  contraseña incorrecta  desde {e["pc.ip"]} (su PC, piso 3)");
            l.Add($"09:10  {u}  FALLÓ  contraseña incorrecta  desde {e["pc.ip"]} (su PC, piso 3)");
        }
        if (e.Es("usr.sesiones", "intrusa")) l.Add($"08:57  {u}  ÉXITO  desde {e["intruso.ip"]} (otro país) · navegador desconocido");
        l.Add($"08:05  {u}  ÉXITO  desde {e["pc.ip"]} (su PC, piso 3)");
        return l;
    }

    /// <summary>Alertas abiertas del muro del SOC.</summary>
    public static List<(string nivel, string texto)> Alertas(EstadoEquipo e)
    {
        var a = new List<(string, string)>();
        if (e.Es("correo.estado", "bandeja")) a.Add(("media", $"Correo con enlace sospechoso recibido por {Usuario(e)} y otras 14 personas"));
        if (e.Es("usr.sesiones", "intrusa")) a.Add(("alta", $"Inicio de sesión de {Usuario(e)} desde otro país (viaje imposible)"));
        if (AtaqueEnCurso(e)) a.Add(("alta", $"Fuerza bruta: cientos de contraseñas probadas desde {e["ataque.ip"]}"));
        if (e.Es("usr.cuenta", "bloqueada")) a.Add(("baja", $"Cuenta {Usuario(e)} bloqueada por demasiados intentos fallidos"));
        if (e.Es("fw.rdp", "abierto")) a.Add(("alta", "Escritorio remoto (puerto 3389) abierto a todo internet en el firewall"));
        if (e.Es("fw.portal", "bloquear")) a.Add(("media", "Portal de clientes: el tráfico HTTPS (443) entrante se está bloqueando"));
        if (e.Es("pc.malware", "si")) a.Add(("alta", $"{e["pc.nombre"]}: conexiones raras hacia internet después de conectar una memoria USB"));
        if (e.Es("av.firmas", "vieja")) a.Add(("baja", $"{e["pc.nombre"]}: antivirus sin actualizar hace 94 días"));
        return a;
    }

    public List<string> Problemas(EstadoEquipo e)
    {
        var r = new List<string>();
        var u = Usuario(e);
        if (e.Es("correo.estado", "bandeja")) r.Add("El correo falso sigue en las bandejas: alguien más puede caer.");
        if (e["correo.dominio"] != "" && !DominioBloqueado(e)) r.Add($"El dominio falso {e["correo.dominio"]} todavía puede mandar correos a la empresa.");
        if (Dominios(e).Contains(DominioEmpresa)) r.Add($"Bloqueaste {DominioEmpresa}, el dominio de la propia empresa: no llegan los correos internos.");
        if (e.Es("usr.clave", "comprometida")) r.Add($"La contraseña de {u} la conoce un atacante.");
        if (e.Es("usr.clave", "olvidada")) r.Add($"{u} no recuerda su contraseña y no puede entrar.");
        if (e.Es("usr.sesiones", "intrusa")) r.Add($"Sigue abierta una sesión de {u} desde otro país.");
        if (AtaqueEnCurso(e)) r.Add($"Siguen los intentos de contraseña desde {e["ataque.ip"]}.");
        if (e.Es("usr.cuenta", "bloqueada")) r.Add($"La cuenta de {u} está bloqueada: no puede trabajar.");
        if (e.Es("usr.mfa", "no")) r.Add($"La cuenta de {u} no tiene verificación en dos pasos (MFA).");
        if (e.Es("fw.portal", "bloquear")) r.Add("Los clientes no pueden entrar al portal: el firewall bloquea el puerto 443.");
        if (e.Es("fw.rdp", "abierto")) r.Add("El escritorio remoto (3389) está abierto a todo internet.");
        if (Bloqueadas(e).Any(Interna)) r.Add("Bloqueaste una IP de la propia oficina en el firewall.");
        if (e.Es("pc.malware", "si")) r.Add($"{e["pc.nombre"]} tiene un programa malicioso.");
        if (e.Es("pc.aislada", "si")) r.Add($"{e["pc.nombre"]} sigue aislada de la red: la persona no puede trabajar.");
        if (e.Es("av.firmas", "vieja")) r.Add("El antivirus tiene firmas de hace meses: no reconoce amenazas nuevas.");
        return r;
    }

    public string? Calcular(string nombre, EstadoEquipo e) => nombre switch
    {
        "seg_ip_bloqueada" => IpBloqueada(e) ? "si" : "no",
        "seg_dominio_bloqueado" => DominioBloqueado(e) ? "si" : "no",
        _ => null,
    };

    public bool Regla(string regla, string valor, EstadoEquipo e) => false;

    public string Especial(string especial, EstadoEquipo e, IReadOnlyDictionary<string, string> p)
    {
        switch (especial)
        {
            case "bloquear_ip":
            {
                var ip = p.GetValueOrDefault("ip", "");
                var l = Bloqueadas(e);
                if (l.Contains(ip)) return $"{ip} ya estaba bloqueada.";
                l.Add(ip);
                e["fw.bloqueadas"] = string.Join(",", l);
                if (Interna(ip)) return $"Bloqueaste {ip}. Ojo: es una dirección de la red interna de la oficina.";
                return ip == e["ataque.ip"] ? $"Regla nueva en el firewall: se descarta todo lo que viene de {ip}. Los intentos se detuvieron." : $"Bloqueaste {ip} en el firewall. No se ve tráfico desde esa dirección.";
            }
            case "desbloquear_ip":
            {
                var ip = p.GetValueOrDefault("ip", "");
                var l = Bloqueadas(e);
                if (!l.Remove(ip)) return $"{ip} no estaba bloqueada.";
                e["fw.bloqueadas"] = string.Join(",", l);
                return $"Quitaste el bloqueo de {ip}.";
            }
            case "bloquear_dominio":
            {
                var d = p.GetValueOrDefault("dominio", "").Trim().ToLowerInvariant().TrimStart('@');
                if (d.Contains('@')) d = d[(d.IndexOf('@') + 1)..];
                if (d == "" || !d.Contains('.')) return "Escribe un dominio, por ejemplo: dominio-falso.com";
                var l = Dominios(e);
                if (l.Contains(d)) return $"{d} ya estaba bloqueado.";
                l.Add(d);
                e["filtro.bloqueados"] = string.Join(",", l);
                return d == DominioEmpresa ? $"Bloqueaste {d}… ¡es el dominio de la empresa! Los correos internos dejarán de llegar."
                    : $"El filtro de correo rechazará todo lo que venga de {d}.";
            }
            case "desbloquear_dominio":
            {
                var d = p.GetValueOrDefault("dominio", "").Trim().ToLowerInvariant();
                var l = Dominios(e);
                if (!l.Remove(d)) return $"{d} no estaba bloqueado.";
                e["filtro.bloqueados"] = string.Join(",", l);
                return $"Quitaste el bloqueo de {d}.";
            }
            case "desbloquear_cuenta":
                e["usr.cuenta"] = "activa";
                if (AtaqueEnCurso(e))
                {
                    e["usr.cuenta"] = "bloqueada";
                    return "La desbloqueaste… y a los pocos segundos se volvió a bloquear: siguen probando contraseñas desde afuera.";
                }
                return $"Cuenta de {Usuario(e)} desbloqueada.";
            case "restablecer_clave":
                var antes = e["usr.clave"];
                e["usr.clave"] = "ok";
                return antes == "olvidada"
                    ? $"Le diste a {Usuario(e)} una contraseña temporal por teléfono. Al entrar, el sistema le pide crear una nueva."
                    : $"Contraseña de {Usuario(e)} cambiada. La anterior ya no sirve para nada.";
            case "cerrar_sesiones":
                if (!e.Es("usr.sesiones", "intrusa")) return $"Cerraste las sesiones de {Usuario(e)}. Solo tenía abierta la de su PC; vuelve a entrar sin problema.";
                if (e.Es("usr.clave", "comprometida") && e.Es("usr.mfa", "no"))
                    return "Cerraste todas las sesiones… y a los dos minutos el intruso volvió a entrar: todavía tiene la contraseña robada.";
                e["usr.sesiones"] = "normal";
                return $"Cerraste todas las sesiones de {Usuario(e)}. La sesión del otro país se cortó y no puede volver.";
            case "escanear":
                if (e.Es("av.firmas", "vieja"))
                    return "Escaneo terminado: «No se encontraron amenazas». (Las firmas son de hace 94 días: un programa nuevo no lo reconoce.)";
                if (e.Es("pc.malware", "si"))
                {
                    e["pc.malware"] = "no";
                    return e.Es("pc.aislada", "si")
                        ? "Escaneo terminado: encontró «Troyano.Agente.USB» en la carpeta Descargas y en la memoria USB. Lo puso en cuarentena."
                        : "Encontró «Troyano.Agente.USB» y lo eliminó. Ojo: mientras escaneabas, la PC seguía conectada a la red y pudo intentar contagiar a otras.";
                }
                return "Escaneo terminado: no se encontraron amenazas.";
        }
        return "";
    }
}
