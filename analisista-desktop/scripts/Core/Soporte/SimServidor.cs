using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Analisista.Core.Soporte;

/// <summary>
/// Simula un servidor Linux de la oficina (srv-archivos01): servicios con systemd (nginx para la intranet,
/// smbd para las carpetas compartidas, postgresql y la API de reportes), disco y logs, respaldo al NAS,
/// certificado HTTPS, procesos, permisos de la carpeta compartida y la hora (NTP). La terminal interpreta
/// comandos de Linux reales, pero nunca ejecuta nada en la computadora del jugador.
/// </summary>
public sealed class SimServidor : ISimulador
{
    public string Tipo => "servidor";
    public const string Host = "srv-archivos01";

    public static readonly (string clave, string unidad, string nombre, string para)[] Servicios =
    {
        ("nginx", "nginx.service", "nginx", "la intranet (https://intranet.andesdata.pe)"),
        ("smbd", "smbd.service", "Samba", "las carpetas compartidas"),
        ("postgresql", "postgresql.service", "PostgreSQL", "la base de datos"),
        ("reportes", "reportes-api.service", "API de reportes", "los reportes de la intranet"),
    };

    public void Preparar(EstadoEquipo e) { }

    public static string Svc(EstadoEquipo e, string clave) => e["svc." + clave];
    public static int Disco(EstadoEquipo e) => Math.Min(100, 35 + (int)Math.Round(e.Int("disco.logs") * 1.7));
    static string Nombre(string x) => Servicios.FirstOrDefault(s => s.clave == x || s.unidad == x || s.unidad == x + ".service" || (x == "reportes-api" && s.clave == "reportes")).clave ?? "";

    /// <summary>¿Puede arrancar el servicio ahora? Si no, el motivo (lo que diría el journal).</summary>
    static string? NoArranca(EstadoEquipo e, string svc) => svc switch
    {
        "nginx" when e.Es("nginx.conf", "error") => "nginx: [emerg] unexpected \"}\" in /etc/nginx/sites-enabled/intranet:42",
        "postgresql" when Disco(e) >= 100 => "FATAL: could not write lock file \"postmaster.pid\": No space left on device",
        "reportes" when !e.Es("svc.postgresql", "activo") => "reportes-api: psycopg2.OperationalError: connection to server on socket failed: Connection refused",
        _ => null,
    };

    public List<string> Problemas(EstadoEquipo e)
    {
        var r = new List<string>();
        foreach (var s in Servicios)
            if (!e.Es("svc." + s.clave, "activo")) r.Add($"{s.nombre} ({s.unidad}) no está funcionando: sin {s.para}.");
        var d = Disco(e);
        if (d >= 90) r.Add($"El disco del servidor está al {d} %.");
        if (e.Es("logrotate", "apagado")) r.Add("Los logs no se rotan: el disco se volverá a llenar.");
        if (e.Es("nginx.conf", "error")) r.Add("La configuración de nginx tiene un error de sintaxis.");
        if (e.Int("cert.dias") < 0) r.Add("El certificado HTTPS de la intranet está vencido.");
        else if (e.Es("cert.cargado", "viejo")) r.Add("nginx sigue usando el certificado viejo: falta recargarlo.");
        if (e.Es("backup.destino", "desmontado")) r.Add("El NAS de respaldos no está montado en /mnt/nas.");
        if (e.Es("backup.ultimo", "fallido")) r.Add("El respaldo de anoche falló: hoy no hay copia de seguridad.");
        if (e.Es("proc.fuga", "si")) r.Add("Un proceso consume el 100 % de la CPU y todo va lento.");
        if (e.Es("perm.compartida", "mal")) r.Add("Los empleados reciben «permiso denegado» en la carpeta compartida.");
        if (e.Es("ntp", "desfasado")) r.Add("La hora del servidor está adelantada: fallan los inicios de sesión.");
        if (e.Es("pg.conexiones", "llenas")) r.Add("La base de datos rechaza conexiones nuevas (too many clients).");
        return r;
    }

    public string? Calcular(string nombre, EstadoEquipo e) => nombre switch
    {
        "srv_disco" => Disco(e).ToString(CultureInfo.InvariantCulture),
        _ => null,
    };

    public bool Regla(string regla, string valor, EstadoEquipo e) => false;

    public string Especial(string especial, EstadoEquipo e, IReadOnlyDictionary<string, string> p)
    {
        switch (especial)
        {
            case "systemctl":
            {
                var op = p.GetValueOrDefault("op", "");
                var svc = p.GetValueOrDefault("svc", "");
                var unidad = Servicios.First(s => s.clave == svc).unidad;
                if (op == "stop") { e["svc." + svc] = "detenido"; return $"Se detuvo {unidad}."; }
                if (op == "reload")
                {
                    if (!e.Es("svc." + svc, "activo")) return $"Job for {unidad} failed: el servicio no está corriendo (usa start o restart).";
                    if (svc == "nginx" && e.Es("nginx.conf", "error")) return "nginx: [emerg] unexpected \"}\" in /etc/nginx/sites-enabled/intranet:42 — la configuración nueva no se cargó.";
                    if (svc == "nginx" && e.Es("cert.cargado", "viejo")) { e["cert.cargado"] = "nuevo"; return "nginx recargó su configuración y ahora usa el certificado renovado (sin cortar las conexiones)."; }
                    return $"{unidad} recargó su configuración.";
                }
                // start / restart
                var motivo = NoArranca(e, svc);
                if (motivo is not null)
                {
                    e["svc." + svc] = "fallido";
                    return $"Job for {unidad} failed because the control process exited with error code.\n{motivo}";
                }
                e["svc." + svc] = "activo";
                if (svc == "nginx" && e.Es("cert.cargado", "viejo")) e["cert.cargado"] = "nuevo";
                if (svc == "reportes" && e.Es("pg.conexiones", "llenas")) { e["pg.conexiones"] = "ok"; return "Se reinició reportes-api: soltó las 100 conexiones que tenía tomadas y abrió solo las que necesita."; }
                if (svc == "postgresql" && e.Es("pg.conexiones", "llenas")) { e["pg.conexiones"] = "ok"; e["svc.reportes"] = "fallido"; return "PostgreSQL se reinició y cortó todas las conexiones… incluida la de la API de reportes, que se cayó. (Lo fino era reiniciar solo la API que las acaparaba.)"; }
                return op == "restart" ? $"Se reinició {unidad}: active (running)." : $"Se inició {unidad}: active (running).";
            }
            case "vaciar_logs":
            {
                var antes = Disco(e);
                e["disco.logs"] = "1";
                return $"Se borraron los logs de la aplicación de más de 7 días. El disco pasó del {antes} % al {Disco(e)} %.";
            }
            case "renovar_cert":
                if (e.Int("cert.dias") > 30) return "certbot: el certificado todavía no está por vencer; no hacía falta renovarlo.";
                e["cert.dias"] = "89";
                e["cert.cargado"] = e.Es("svc.nginx", "activo") ? "viejo" : "nuevo";
                return "certbot: Congratulations! Your certificate has been renewed (válido por 89 días)." + (e.Es("cert.cargado", "viejo") ? " nginx lo usará cuando lo recargues." : "");
            case "respaldo":
                if (!e.Es("backup.destino", "montado")) return "rsync: mkdir \"/mnt/nas/respaldos\" failed: No such file or directory — el NAS no está montado.";
                e["backup.ultimo"] = "ok";
                return "Respaldo manual terminado: 18 432 archivos copiados a /mnt/nas/respaldos (12,4 GB).";
            case "kill":
            {
                var pid = p.GetValueOrDefault("pid", "");
                if (pid == e["proc.pid"] && e.Es("proc.fuga", "si")) { e["proc.fuga"] = "no"; return $"Se terminó el proceso {pid} (reporte_nocturno.py). La CPU bajó al 6 %."; }
                if (pid == "1123") { e["svc.postgresql"] = "fallido"; if (e.Es("svc.reportes", "activo")) e["svc.reportes"] = "fallido"; return "Mataste el proceso principal de PostgreSQL (1123). La base de datos se cayó y, con ella, la API de reportes."; }
                if (pid == "987") { e["svc.nginx"] = "fallido"; return "Mataste el proceso principal de nginx (987): la intranet dejó de responder."; }
                if (pid == "1") return "No se puede terminar el proceso 1 (systemd): es el que arranca todo el sistema.";
                return $"kill: ({pid}) - No existe ese proceso.";
            }
        }
        return "";
    }

    // ---------- lo que se ve en la terminal ----------

    static string Hora(EstadoEquipo e) => e.Es("ntp", "desfasado") ? "11:14" : "09:14";

    public static string Status(EstadoEquipo e, string arg)
    {
        var svc = Nombre(arg);
        if (svc == "") return $"Unit {arg}.service could not be found.";
        var s = Servicios.First(x => x.clave == svc);
        var estado = Svc(e, svc);
        var sb = new StringBuilder($"● {s.unidad} - {s.nombre}\n     Loaded: loaded (/lib/systemd/system/{s.unidad}; enabled)\n");
        sb.Append(estado switch
        {
            "activo" => "     Active: active (running) since lun 2026-12-14 07:02:11; 3 days ago\n",
            "detenido" => "     Active: inactive (dead) since jue 2026-12-17 06:40:02\n",
            _ => "     Active: failed (Result: exit-code) since jue 2026-12-17 07:58:40\n",
        });
        if (estado != "activo") sb.Append(NoArranca(e, svc) is { } m ? $"\n{Hora(e)} {Host} {svc}[2210]: {m}" : $"\n06:40 {Host} systemd[1]: Stopped {s.nombre}.");
        return sb.ToString().TrimEnd();
    }

    public static string Df(EstadoEquipo e)
    {
        var d = Disco(e);
        var usado = Math.Round(50 * d / 100.0);
        return $"Filesystem      Size  Used Avail Use% Mounted on\n/dev/sda2        50G   {usado,2}G   {50 - usado,2}G  {d,3}% /\n/dev/sda1       511M  6.1M  505M   2% /boot/efi"
               + (e.Es("backup.destino", "montado") ? "\n//nas01/respaldos  2.0T  1.1T  0.9T  55% /mnt/nas" : "");
    }

    public static string Du(EstadoEquipo e) =>
        $"{e.Int("disco.logs")}G   /var/log/reportes-api\n420M   /var/log/journal\n38M   /var/log/nginx\n6.0M   /var/log/samba"
        + (e.Es("logrotate", "apagado") ? "\n\n(ls /var/log/reportes-api: debug-2026-09-01.log … debug-2026-12-17.log — 108 archivos, ninguno comprimido)" : "");

    public static string Top(EstadoEquipo e)
    {
        var cpu = e.Es("proc.fuga", "si") ? "99.7" : "6.2";
        var sb = new StringBuilder($"top - {Hora(e)}:02 up 3 days,  load average: {(e.Es("proc.fuga", "si") ? "4.12, 3.98, 3.55" : "0.21, 0.18, 0.15")}\n%Cpu(s): {cpu} us\n\n    PID USER      %CPU %MEM COMMAND\n");
        if (e.Es("proc.fuga", "si")) sb.Append($"  {e["proc.pid"],5} reportes  99.1  4.8 python3 reporte_nocturno.py\n");
        if (e.Es("svc.postgresql", "activo")) sb.Append("   1123 postgres   2.3  6.1 postgres\n");
        if (e.Es("svc.nginx", "activo")) sb.Append("    987 www-data   0.4  0.3 nginx: master process\n");
        if (e.Es("svc.smbd", "activo")) sb.Append("   1302 root       0.2  0.4 smbd\n");
        if (e.Es("svc.reportes", "activo")) sb.Append("   1544 reportes   1.1  2.2 gunicorn reportes:app\n");
        sb.Append("      1 root       0.0  0.1 systemd");
        return sb.ToString();
    }

    public static string NginxT(EstadoEquipo e) => e.Es("nginx.conf", "error")
        ? "nginx: [emerg] unexpected \"}\" in /etc/nginx/sites-enabled/intranet:42\nnginx: configuration file /etc/nginx/nginx.conf test failed"
        : "nginx: the configuration file /etc/nginx/nginx.conf syntax is ok\nnginx: configuration file /etc/nginx/nginx.conf test is successful";

    public static string ConfigNginx(EstadoEquipo e) =>
        "38    location /reportes/ {\n39        proxy_pass http://127.0.0.1:8000/;\n40        proxy_set_header Host $host;\n"
        + (e.Es("nginx.conf", "error") ? "41        proxy_read_timeout 120s\n" : "41        proxy_read_timeout 120s;\n") + "42    }";

    public static string Certificados(EstadoEquipo e)
    {
        var dias = e.Int("cert.dias");
        return $"Certificate Name: intranet.andesdata.pe\n    Domains: intranet.andesdata.pe\n    Expiry Date: {(dias < 0 ? $"2026-12-{17 + dias:00} (INVALID: EXPIRED)" : $"(VALID: {dias} days)")}\n    Certificate Path: /etc/letsencrypt/live/intranet.andesdata.pe/fullchain.pem"
               + (e.Es("cert.cargado", "viejo") ? "\n(nginx sigue sirviendo el certificado anterior hasta que se recargue)" : "");
    }

    public static string LogRespaldo(EstadoEquipo e) => e.Es("backup.ultimo", "fallido")
        ? "2026-12-17 02:00:01 Inicio del respaldo nocturno\n2026-12-17 02:00:01 rsync: mkdir \"/mnt/nas/respaldos/2026-12-17\" failed: No such file or directory (2)\n2026-12-17 02:00:01 ERROR: respaldo FALLIDO"
        : "2026-12-17 02:00:01 Inicio del respaldo nocturno\n2026-12-17 02:41:17 18 432 archivos copiados (12,4 GB)\n2026-12-17 02:41:17 Respaldo OK";

    public static string Permisos(EstadoEquipo e) =>
        "total 12\n" + (e.Es("perm.compartida", "mal") ? "drwx------  9 kramos   kramos   4096 dic 17 08:31 compartida" : "drwxrws--- 9 root     empleados 4096 dic 17 08:31 compartida")
        + "\ndrwxr-xr-x  3 root     root     4096 sep  2 10:12 sistemas";

    public static string Timedatectl(EstadoEquipo e) => e.Es("ntp", "desfasado")
        ? "               Local time: jue 2026-12-17 11:14:20 -05\n           Universal time: jue 2026-12-17 16:14:20 UTC\nSystem clock synchronized: no\n              NTP service: inactive\n(La hora real es 09:14: el reloj va 2 horas adelantado)"
        : "               Local time: jue 2026-12-17 09:14:20 -05\n           Universal time: jue 2026-12-17 14:14:20 UTC\nSystem clock synchronized: yes\n              NTP service: active";

    public static string Journal(EstadoEquipo e, string svc)
    {
        svc = Nombre(svc);
        if (svc == "") return "-- No entries --";
        var l = new List<string>();
        if (NoArranca(e, svc) is { } m && !e.Es("svc." + svc, "activo")) l.Add($"{Hora(e)} {Host} {svc}[2210]: {m}");
        if (svc == "smbd" && e.Es("ntp", "desfasado")) l.Add($"{Hora(e)} {Host} smbd[1302]: Kerberos: Clock skew too great (diferencia de 7200 s con el controlador de dominio)");
        if (svc == "smbd" && e.Es("perm.compartida", "mal")) l.Add($"{Hora(e)} {Host} smbd[1302]: chdir_current_service: vfs_ChDir(/srv/compartida) failed: Permission denied");
        if (svc == "postgresql" && e.Es("pg.conexiones", "llenas")) l.Add($"{Hora(e)} {Host} postgres[1123]: FATAL: sorry, too many clients already (100 de 100 conexiones, 97 de reportes-api en «idle»)");
        if (svc == "smbd" && e.Es("svc.smbd", "detenido")) l.Add($"06:40 {Host} systemd[1]: Stopped Samba SMB Daemon (alguien lo detuvo durante el mantenimiento y no lo volvió a iniciar).");
        if (l.Count == 0) l.Add($"{Hora(e)} {Host} {svc}: sin errores recientes.");
        return string.Join("\n", l);
    }

    /// <summary>Terminal simulada: interpreta una línea. Los comandos que cambian algo devuelven la acción del catálogo.</summary>
    public static (string salida, string? accion, Dictionary<string, string>? p) Terminal(EstadoEquipo e, string linea)
    {
        var l = linea.Trim();
        if (l.StartsWith("sudo ")) l = l[5..].Trim();
        var t = l.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (t.Length == 0) return ("", null, null);
        string A(int i) => t.Length > i ? t[i] : "";
        static Dictionary<string, string> P(params (string, string)[] x) => x.ToDictionary(y => y.Item1, y => y.Item2);
        switch (t[0])
        {
            case "systemctl" when A(1) == "status" && A(2) != "": return (Status(e, A(2).Replace(".service", "")), null, null);
            case "systemctl" when A(1) == "status" || A(1) == "--failed" || (A(1) == "list-units" && A(2) == "--failed"):
            {
                var fallidos = Servicios.Where(s => !e.Es("svc." + s.clave, "activo")).ToList();
                return (fallidos.Count == 0 ? "0 loaded units listed." : string.Join("\n", fallidos.Select(s => $"● {s.unidad}  loaded {(e.Es("svc." + s.clave, "fallido") ? "failed  failed" : "inactive dead")}")), null, null);
            }
            case "systemctl" when A(1) is "start" or "restart" or "reload" or "stop":
            {
                var svc = Nombre(A(2).Replace(".service", ""));
                if (svc == "") return (A(2) == "" ? "Falta el nombre del servicio. Ejemplo: systemctl restart nginx" : $"Failed to {A(1)} {A(2)}.service: Unit {A(2)}.service not found.", null, null);
                return ("", "srv_systemctl", P(("op", A(1)), ("svc", svc)));
            }
            case "systemctl" when A(1) == "enable" && l.Contains("logrotate"): return ("", "srv_logrotate", null);
            case "df": return (Df(e), null, null);
            case "du": return (Du(e), null, null);
            case "free": return ("               total   used   free\nMem:           16Gi   5.1Gi   10Gi\nSwap:          2.0Gi     0B  2.0Gi", null, null);
            case "uptime": return ($" {Hora(e)}:02 up 3 days,  2 users,  load average: {(e.Es("proc.fuga", "si") ? "4.12, 3.98, 3.55" : "0.21, 0.18, 0.15")}", null, null);
            case "top" or "htop" or "ps": return (Top(e), null, null);
            case "kill" when t.Length > 1: return ("", "srv_kill", P(("pid", t.Last(x => x != "-9" && x != "-15"))));
            case "journalctl" when A(1) == "-u": return (Journal(e, A(2).Replace(".service", "")), null, null);
            case "journalctl" when A(1).StartsWith("--vacuum"): return ("Vacuuming done, freed 380.0M of archived journals from /var/log/journal. (Lo que más ocupa son los logs de reportes-api: revisa con du.)", null, null);
            case "nginx" when A(1) == "-t": return (NginxT(e), null, null);
            case "cat" when A(1).Contains("nginx"): return (ConfigNginx(e), null, null);
            case "cat" when A(1).Contains("respaldo") || A(1).Contains("backup"): return (LogRespaldo(e), null, null);
            case "certbot" when A(1) == "certificates": return (Certificados(e), null, null);
            case "certbot" when A(1) == "renew": return ("", "srv_certbot", null);
            case "mount" when A(1) is "-a" or "/mnt/nas": return ("", "srv_montar", null);
            case "mount": return ("/dev/sda2 on / type ext4 (rw)\n/dev/sda1 on /boot/efi type vfat (rw)" + (e.Es("backup.destino", "montado") ? "\n//nas01/respaldos on /mnt/nas type cifs (rw)" : ""), null, null);
            case "ls" when A(1).Contains("/mnt/nas"): return (e.Es("backup.destino", "montado") ? "respaldos" : "(vacío: el NAS no está montado)", null, null);
            case "ls" when A(1) == "-l" && A(2).StartsWith("/srv"): return (Permisos(e), null, null);
            case "ls" when A(1).Contains("/var/log"): return (Du(e), null, null);
            case "chmod" or "chown" when l.Contains("/srv/compartida"): return ("", "srv_permisos", null);
            case "timedatectl" when A(1) == "set-ntp" && A(2) == "true": return ("", "srv_ntp", null);
            case "chronyc" when A(1) == "makestep": return ("", "srv_ntp", null);
            case "timedatectl" or "date": return (Timedatectl(e), null, null);
            case "ping" when A(1).Contains("nas"): return ("PING nas01 (192.168.10.40): 56 data bytes\n64 bytes from 192.168.10.40: icmp_seq=1 ttl=64 time=0.4 ms", null, null);
            case "find" when l.Contains("/var/log/reportes-api") && l.Contains("-delete"): return ("", "srv_vaciar_logs", null);
            case "rm" when l.Contains("/var/log/reportes-api"): return ("", "srv_vaciar_logs", null);
            case "rm": return ("Mejor no borrar a ciegas en un servidor. Para los logs viejos: find /var/log/reportes-api -mtime +7 -delete", null, null);
            case "nano" or "vim" or "vi": return ("(En esta terminal simulada no hay editor: usa el botón «Editar la configuración de nginx» de Herramientas.)", null, null);
            case "clear" or "cls": return ("\f", null, null);
            case "help" or "ayuda": return ("Comandos (simulados): systemctl status|start|restart|reload|stop <servicio>, systemctl --failed, journalctl -u <servicio>, df -h, du -sh /var/log/*, top, kill <PID>, nginx -t, cat /etc/nginx/sites-enabled/intranet, certbot certificates|renew, mount -a, cat /var/log/respaldo.log, ls -l /srv, timedatectl, uptime, free -h\nServicios: nginx, smbd, postgresql, reportes-api", null, null);
            default: return ($"{t[0]}: command not found  (escribe «ayuda» para ver los comandos de esta terminal simulada)", null, null);
        }
    }
}
