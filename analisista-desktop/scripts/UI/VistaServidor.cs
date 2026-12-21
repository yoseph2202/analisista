using System.Collections.Generic;
using System.Linq;
using Analisista.Core.Soporte;
using Godot;

namespace Analisista.UI;

/// <summary>
/// El servidor Linux del rack A4: a la izquierda el equipo y el monitoreo (servicios, CPU, disco, respaldo);
/// a la derecha su terminal SSH. Los comandos se escriben en «Herramientas» (o con los botones rápidos) y
/// los servicios también se manejan con clic.
/// </summary>
public partial class VistaServidor : VistaEquipo
{
    static readonly Color Fondo = new("#10161c"), Panel = new("#18222c"), Borde = new("#2c3e50"), Claro = new("#e6eef5"), Suave = new("#8aa1b5");
    static readonly Color Rojo = new("#ff5d5d"), Ambar = new("#ffb347"), Verde = new("#4cd98a"), Term = new("#0b0f12"), TermTxt = new("#c8f7c5");
    bool _enfocar;
    readonly List<string> _terminal = new() { $"Conectado por SSH a {SimServidor.Host} (Ubuntu 24.04 LTS)", "Escribe «ayuda» para ver los comandos." };

    protected override void Dibujar()
    {
        var e = E;
        Caja(new Rect2(Vector2.Zero, Lienzo), Fondo);
        Texto(new Vector2(20, 30), $"{SimServidor.Host} · rack A4", 18, Claro, Tema.Bold);

        // el servidor 2U visto de frente
        var srv = new Rect2(20, 45, 440, 90);
        Caja(srv, new Color("#2a2f35"), new Color("#4a525b"));
        for (var i = 0; i < 8; i++)
        {
            var bahia = new Rect2(srv.Position + new Vector2(14 + i * 34, 14), new Vector2(30, 62));
            Caja(bahia, new Color("#1b1f23"), new Color("#3a4148"), 1);
            Led(bahia.Position + new Vector2(15, 52), i < 4 ? ((int)(Tiempo * (3 + i)) % 3 == 0 ? "verde" : "apagado") : "apagado", 3);
        }
        var problemas = MesaAyuda().Sim(T.Equipo).Problemas(e).Count > 0;
        Led(srv.Position + new Vector2(310, 30), "verde", 6);
        Texto(srv.Position + new Vector2(322, 35), "Encendido", 12, Suave);
        Led(srv.Position + new Vector2(310, 58), problemas ? "ambar_parpadeo" : "azul", 6);
        Texto(srv.Position + new Vector2(322, 63), problemas ? "Alerta" : "Estado OK", 12, Suave);

        // servicios
        var rs = new Rect2(20, 150, 440, 210);
        Caja(rs, Panel, Borde, 1.5f);
        Texto(rs.Position + new Vector2(12, 22), "Servicios (systemd)", 14, Claro, Tema.Bold);
        for (var i = 0; i < SimServidor.Servicios.Length; i++)
        {
            var s = SimServidor.Servicios[i];
            var st = SimServidor.Svc(e, s.clave);
            var fila = new Rect2(rs.Position + new Vector2(10, 34 + i * 42), new Vector2(420, 38));
            Caja(fila, new Color("#1f2d3a"));
            Led(fila.Position + new Vector2(18, 19), st == "activo" ? "verde" : st == "fallido" ? "rojo" : "apagado", 6);
            Texto(fila.Position + new Vector2(34, 16), s.unidad, 13, Claro, Tema.Mono);
            Texto(fila.Position + new Vector2(34, 32), s.para, 11, Suave);
            Texto(new Vector2(fila.End.X - 110, fila.Position.Y + 24), st == "activo" ? "active" : st == "fallido" ? "FAILED" : "inactive", 13, st == "activo" ? Verde : st == "fallido" ? Rojo : Ambar, Tema.Bold, HorizontalAlignment.Right, 100);
            var nombre = s.clave == "reportes" ? "reportes-api" : s.clave;
            Agregar(fila, $"Servicio {s.unidad}",
                ($"systemctl status {nombre}", () => Comando($"systemctl status {nombre}")),
                ($"journalctl -u {nombre}", () => Comando($"journalctl -u {nombre}")),
                ($"systemctl start {nombre}", () => Comando($"systemctl start {nombre}")),
                ($"systemctl restart {nombre}", () => Comando($"systemctl restart {nombre}")),
                ($"systemctl reload {nombre}", () => Comando($"systemctl reload {nombre}")),
                ($"systemctl stop {nombre}", () => Comando($"systemctl stop {nombre}")));
        }

        // medidores
        var cpu = e.Es("proc.fuga", "si") ? 99 : 6;
        var disco = SimServidor.Disco(e);
        Medidor(new Rect2(20, 375, 215, 70), "CPU", cpu, () => Comando("top"));
        Medidor(new Rect2(245, 375, 215, 70), "Disco /", disco, () => Comando("df -h"));
        var rb = new Rect2(20, 455, 440, 50);
        Caja(rb, Panel, Borde, 1.5f);
        var okResp = e.Es("backup.ultimo", "ok");
        Texto(rb.Position + new Vector2(12, 30), "Respaldo nocturno (02:00):", 14, Suave);
        Texto(rb.Position + new Vector2(215, 30), okResp ? "OK" : "FALLÓ", 14, okResp ? Verde : Rojo, Tema.Bold);
        Agregar(rb, "Respaldo nocturno", ("cat /var/log/respaldo.log", () => Comando("cat /var/log/respaldo.log")), ("Lanzar el respaldo a mano", () => Taller.Hacer("srv_respaldo")));
        Texto(new Vector2(20, 535), "Clic en un servicio o medidor para usarlo.", 12, Suave);

        // terminal
        var rt = new Rect2(475, 45, 510, 560);
        Caja(rt, Term, Borde, 1.5f);
        Caja(new Rect2(rt.Position, new Vector2(rt.Size.X, 24)), new Color("#1d252d"));
        Texto(rt.Position + new Vector2(10, 17), $"soporte@{SimServidor.Host}: ~", 12, Suave, Tema.Mono);
        var lineas = new List<string>();
        _leerLogs = Analisista.Game.Juego.I.Hab("lectura_logs") > 0;
        foreach (var l in _terminal)
            for (var i = 0; i < l.Length; i += 62) lineas.Add(l.Substring(i, System.Math.Min(62, l.Length - i)));
        var vis = lineas.TakeLast(28).ToList();
        for (var i = 0; i < vis.Count; i++)
        {
            var l = vis[i];
            var c = l.StartsWith("$ ") ? Claro : l.Contains("failed") || l.Contains("FAILED") || l.Contains("ERROR") || l.Contains("emerg") || l.Contains("FATAL") ? Rojo : TermTxt;
            if (_leerLogs && !l.StartsWith("$ ")) c = Analisista.Core.Habilidades.Gravedad(l) switch { 2 => Rojo, 1 => Ambar, _ => c };
            Texto(rt.Position + new Vector2(10, 44 + i * 18.5f), l, 12, c, Tema.Mono);
        }
    }

    static MotorIncidentes MesaAyuda() => Game.MesaAyuda.Motor;

    void Medidor(Rect2 r, string nombre, int pct, System.Action usar)
    {
        Caja(r, Panel, Borde, 1.5f);
        Texto(r.Position + new Vector2(12, 24), nombre, 14, Suave);
        Texto(new Vector2(r.End.X - 110, r.Position.Y + 24), $"{pct} %", 16, pct >= 90 ? Rojo : pct >= 75 ? Ambar : Verde, Tema.Bold, HorizontalAlignment.Right, 100);
        var barra = new Rect2(r.Position + new Vector2(12, 40), new Vector2(r.Size.X - 24, 14));
        Caja(barra, new Color("#0f1820"));
        DrawRect(new Rect2(barra.Position, new Vector2(barra.Size.X * pct / 100f, barra.Size.Y)), pct >= 90 ? Rojo : pct >= 75 ? Ambar : Verde);
        Agregar(r, nombre, (nombre == "CPU" ? "Ver los procesos (top)" : "Ver el espacio (df -h)", usar));
    }

    /// <summary>Ejecuta una línea en la terminal: los comandos que cambian algo pasan por el motor (quedan en el ticket).</summary>
    public void Comando(string linea)
    {
        var (salida, accion, p) = SimServidor.Terminal(E, linea);
        _terminal.Add("$ " + linea);
        if (salida == "\f") { _terminal.Clear(); return; }
        if (accion is not null)
        {
            var r = Taller.Hacer(accion, p);
            _terminal.AddRange(r.Mensaje.Split('\n'));
        }
        else
        {
            _terminal.AddRange(salida.Split('\n'));
            Taller.Observar(linea, salida.Split('\n').FirstOrDefault(x => x.Trim() != "") ?? "");
        }
        while (_terminal.Count > 80) _terminal.RemoveAt(0);
        QueueRedraw();
    }

    /// <summary>Comandos ya usados (habilidad «Historial de comandos»); se conservan entre tickets.</summary>
    static readonly List<string> Historial = new();
    static readonly string[] Conocidos =
    {
        "systemctl --failed", "systemctl status ", "systemctl restart ", "journalctl -u ", "df -h", "du -sh /var/log/*", "top", "kill ",
        "nginx -t", "certbot certificates", "certbot renew", "mount -a", "ls -l /srv", "chmod ", "timedatectl", "cat /var/log/respaldo.log", "ayuda", "clear",
    };
    bool _leerLogs;

    public override void Herramientas(VBoxContainer v)
    {
        v.AddChild(Taller.Titulo($"Terminal SSH de {SimServidor.Host}"));
        var entrada = Taller.EntradaTerminal("systemctl --failed", Historial, Conocidos, t => { _enfocar = true; Comando(t); });
        v.AddChild(entrada);
        if (_enfocar) { _enfocar = false; entrada.CallDeferred(Control.MethodName.GrabFocus); }
        v.AddChild(Tema.Parrafo("Escribe un comando y pulsa Enter. La salida aparece en la terminal de la izquierda.", 13, null, Tema.Suave));
        v.AddChild(Taller.Titulo("Comandos rápidos para diagnosticar"));
        v.AddChild(Taller.Fila(
            Taller.Boton("systemctl --failed", () => Comando("systemctl --failed"), "Qué servicios no están corriendo"),
            Taller.Boton("df -h", () => Comando("df -h"), "Espacio en disco"),
            Taller.Boton("du -sh /var/log/*", () => Comando("du -sh /var/log/*"), "Qué ocupa el disco"),
            Taller.Boton("top", () => Comando("top"), "Procesos y CPU"),
            Taller.Boton("nginx -t", () => Comando("nginx -t"), "Revisa la configuración de nginx"),
            Taller.Boton("certbot certificates", () => Comando("certbot certificates"), "Días que le quedan al certificado HTTPS"),
            Taller.Boton("timedatectl", () => Comando("timedatectl"), "Hora y sincronización NTP"),
            Taller.Boton("ls -l /srv", () => Comando("ls -l /srv"), "Dueños y permisos de las carpetas"),
            Taller.Boton("journalctl -u smbd", () => Comando("journalctl -u smbd"), "Errores de las carpetas compartidas"),
            Taller.Boton("cat /var/log/respaldo.log", () => Comando("cat /var/log/respaldo.log"), "Resultado del respaldo nocturno")));
        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo("Configuración de nginx (/etc/nginx/sites-enabled/intranet)"));
        v.AddChild(Taller.CajaConsola(Taller.Consola(SimServidor.ConfigNginx(E))));
        v.AddChild(Taller.Fila(Taller.Boton("Editar: agregar el «;» que falta en la línea 41", () => Taller.Hacer("srv_nginx_editar"))));
        if (!Game.MesaAyuda.Datos.Aprendizaje) return;
        v.AddChild(Taller.Titulo("Arreglos frecuentes (modo aprendizaje)"));
        v.AddChild(Taller.Fila(
            Taller.Boton("find /var/log/reportes-api -mtime +7 -delete", () => Comando("find /var/log/reportes-api -mtime +7 -delete"), "Borra los logs de más de 7 días"),
            Taller.Boton("systemctl enable --now logrotate.timer", () => Comando("systemctl enable --now logrotate.timer"), "Que los logs se roten solos"),
            Taller.Boton("certbot renew", () => Comando("certbot renew")),
            Taller.Boton("mount -a", () => Comando("mount -a"), "Monta lo que dice /etc/fstab (el NAS)"),
            Taller.Boton("chown -R root:empleados /srv/compartida && chmod 2770 /srv/compartida", () => Comando("chmod 2770 /srv/compartida"), "Devuelve la carpeta al grupo empleados"),
            Taller.Boton("timedatectl set-ntp true", () => Comando("timedatectl set-ntp true"), "Sincroniza la hora")));
        v.AddChild(Tema.Parrafo("Para terminar un proceso: mira su PID con top y escribe kill PID. Ojo: no mates a postgres, nginx ni systemd.", 13, null, Tema.Suave));
    }
}
