using System.Linq;
using Analisista.Core.Soporte;
using Godot;

namespace Analisista.UI;

/// <summary>
/// La consola de turno del SOC (Ciberseguridad): correo de la persona, su cuenta, alertas, reglas del
/// firewall, antivirus de su PC y filtro de correo, todo en una pantalla. Cada panel se usa con clic.
/// </summary>
public partial class VistaSeguridad : VistaEquipo
{
    static readonly Color Fondo = new("#0d1b2a"), Panel = new("#132a40"), Borde = new("#24496b"), Claro = new("#e0f1ff"), Suave = new("#8fb3cf");
    static readonly Color Rojo = new("#ff5d5d"), Ambar = new("#ffb347"), Verde = new("#4cd98a");

    void Marco(Rect2 r, string titulo)
    {
        Caja(r, Panel, Borde, 1.5f);
        DrawRect(new Rect2(r.Position, new Vector2(r.Size.X, 26)), new Color("#1b3a57"));
        Texto(r.Position + new Vector2(10, 18), titulo, 14, Claro, Tema.Bold);
    }

    protected override void Dibujar()
    {
        var e = E;
        var u = SimSeguridad.Usuario(e);
        Caja(new Rect2(Vector2.Zero, Lienzo), Fondo);
        Texto(new Vector2(20, 28), "CONSOLA DEL SOC · turno de mañana", 17, Claro, Tema.Bold);
        Texto(new Vector2(980, 28), $"Caso {T.Id}", 14, Suave, null, HorizontalAlignment.Right, 300);

        // ---- correo ----
        var rc = new Rect2(20, 45, 465, 200);
        Marco(rc, $"Bandeja de entrada de {u}");
        var correos = new (string de, string asunto, bool sosp)[]
        {
            ("Recursos Humanos", "Recordatorio: actualiza tus datos", false),
            ("Valeria Gómez", "Sprint 14: cambios del portal", false),
            e.Es("correo.estado", "bandeja") ? (SimSeguridad.Correo(e).remitente, e["correo.asunto"], true) : ("Patricia Huamán", "Turnos de soporte de la semana", false),
            ("Gerencia", "Indicadores del mes", false),
        };
        for (var i = 0; i < correos.Length; i++)
        {
            var (de, asunto, sosp) = correos[i];
            var fila = new Rect2(rc.Position + new Vector2(8, 34 + i * 40), new Vector2(rc.Size.X - 16, 36));
            Caja(fila, sosp ? new Color("#3a2a12") : new Color("#17324d"));
            if (sosp) DrawRect(new Rect2(fila.Position, new Vector2(4, fila.Size.Y)), Ambar);
            Texto(fila.Position + new Vector2(12, 15), de.Length > 52 ? de[..52] + "…" : de, 12, sosp ? Ambar : Suave);
            Texto(fila.Position + new Vector2(12, 31), asunto, 13, Claro);
            if (sosp && Analisista.Game.Juego.I.Hab("amenazas") > 0)
                Texto(new Vector2(fila.End.X - 170, fila.Position.Y + 15), "⚠ dominio externo", 12, Rojo, Tema.Bold, HorizontalAlignment.Right, 160);
            if (sosp)
                Agregar(fila, "Correo sospechoso",
                    ("Leer el correo", () => Taller.Observar("Leer el correo sospechoso", $"De: {SimSeguridad.Correo(e).remitente}\nAsunto: {e["correo.asunto"]}\n\n{SimSeguridad.Correo(e).cuerpo}")),
                    ("Ver las cabeceras (de dónde viene de verdad)", () => Taller.Observar("Cabeceras del correo", SimSeguridad.Cabeceras(e), true)),
                    ("Ver adónde lleva el enlace (sin abrirlo)", () => Taller.Observar("Enlace del correo", $"El botón «Verificar mi cuenta» lleva a:\n{SimSeguridad.Enlace(e)}\nNo es una página de {SimSeguridad.DominioEmpresa}.", true)),
                    ("Reportar como phishing (cuarentena para todos)", () => Taller.Hacer("seg_reportar_correo")));
        }
        if (e.Es("correo.estado", "cuarentena")) Texto(rc.Position + new Vector2(10, 196), "✓ Correo falso movido a cuarentena en todas las bandejas", 12, Verde);

        // ---- cuenta ----
        var rk = new Rect2(20, 258, 465, 190);
        Marco(rk, $"Cuenta {u}@{SimSeguridad.DominioEmpresa}");
        var bloq = e.Es("usr.cuenta", "bloqueada");
        Texto(rk.Position + new Vector2(14, 52), "Estado:", 14, Suave);
        Texto(rk.Position + new Vector2(120, 52), bloq ? "BLOQUEADA (intentos fallidos)" : "Activa", 14, bloq ? Rojo : Verde, Tema.Bold);
        Texto(rk.Position + new Vector2(14, 76), "Doble verificación:", 14, Suave);
        Texto(rk.Position + new Vector2(170, 76), e.Es("usr.mfa", "si") ? "Activada (app en el celular)" : "DESACTIVADA", 14, e.Es("usr.mfa", "si") ? Verde : Ambar, Tema.Bold);
        Texto(rk.Position + new Vector2(14, 100), "Contraseña:", 14, Suave);
        Texto(rk.Position + new Vector2(120, 100), e.Es("usr.clave", "ok") ? "cambiada hace poco" : "último cambio hace 41 días", 14, Claro);
        Texto(rk.Position + new Vector2(14, 126), "Sesiones abiertas:", 14, Suave);
        Texto(rk.Position + new Vector2(24, 148), $"• {e["pc.nombre"]} · Lima (oficina, piso 3)", 13, Claro);
        if (e.Es("usr.sesiones", "intrusa")) Texto(rk.Position + new Vector2(24, 168), "• Navegador desconocido · otro país", 13, Rojo);
        Agregar(new Rect2(rk.Position + new Vector2(0, 28), rk.Size - new Vector2(0, 28)), $"Cuenta de {u}",
            ("Ver el registro de inicios de sesión", () => Taller.Observar($"Registro de inicios de sesión de {u}", string.Join("\n", SimSeguridad.RegistroLogin(e)))),
            ("Desbloquear la cuenta", () => Taller.Hacer("seg_desbloquear_cuenta")),
            ("Restablecer la contraseña", () => Taller.Hacer("seg_restablecer_clave")),
            ("Cerrar todas las sesiones", () => Taller.Hacer("seg_cerrar_sesiones")),
            (e.Es("usr.mfa", "si") ? "Desactivar la doble verificación" : "Activar la doble verificación (MFA)", () => Taller.Hacer("seg_mfa", P(("valor", e.Es("usr.mfa", "si") ? "no" : "si")))));

        // ---- alertas ----
        var ra = new Rect2(20, 461, 465, 145);
        Marco(ra, "Alertas abiertas");
        var al = SimSeguridad.Alertas(e);
        if (al.Count == 0) Texto(ra.Position + new Vector2(14, 56), "Sin alertas abiertas.", 14, Verde);
        for (var i = 0; i < al.Count && i < 5; i++)
        {
            var (nivel, txt) = al[i];
            var c = nivel == "alta" ? Rojo : nivel == "media" ? Ambar : Suave;
            DrawCircle(ra.Position + new Vector2(18, 44 + i * 21), 5, c);
            Texto(ra.Position + new Vector2(30, 49 + i * 21), txt.Length > 62 ? txt[..62] + "…" : txt, 12, Claro);
        }
        if (al.Count > 0) Agregar(new Rect2(ra.Position + new Vector2(0, 28), ra.Size - new Vector2(0, 28)), "Alertas",
            ("Ver el detalle de las alertas", () => Taller.Observar("Alertas del SOC", string.Join("\n", al.Select(a => $"[{a.nivel.ToUpper()}] {a.texto}")))));

        // ---- firewall ----
        var rf = new Rect2(505, 45, 475, 240);
        Marco(rf, "Firewall de la empresa · reglas de entrada");
        var reglas = new (string nombre, string valor, bool bien, string accion, string otro)[]
        {
            ("Portal de clientes · HTTPS 443", e.Es("fw.portal", "permitir") ? "PERMITIR" : "BLOQUEAR", e.Es("fw.portal", "permitir"), "seg_regla_portal", e.Es("fw.portal", "permitir") ? "bloquear" : "permitir"),
            ("Escritorio remoto · 3389 desde internet", e.Es("fw.rdp", "cerrado") ? "CERRADO" : "ABIERTO", e.Es("fw.rdp", "cerrado"), "seg_regla_rdp", e.Es("fw.rdp", "cerrado") ? "abierto" : "cerrado"),
            ("VPN de empleados · 1194", "PERMITIR", true, "", ""),
            ("Todo lo demás desde internet", "BLOQUEAR", true, "", ""),
        };
        for (var i = 0; i < reglas.Length; i++)
        {
            var (nombre, valor, bien, accion, otro) = reglas[i];
            var fila = new Rect2(rf.Position + new Vector2(8, 34 + i * 34), new Vector2(rf.Size.X - 16, 30));
            Caja(fila, new Color("#17324d"));
            Texto(fila.Position + new Vector2(10, 20), $"{i + 1}. {nombre}", 13, Claro);
            var col = valor is "PERMITIR" or "CERRADO" ? Verde : valor == "BLOQUEAR" && i == 3 ? Suave : bien ? Verde : Rojo;
            Texto(new Vector2(fila.End.X - 130, fila.Position.Y + 20), valor, 13, col, Tema.Bold, HorizontalAlignment.Right, 120);
            if (accion != "") Agregar(fila, $"Regla: {nombre}", ($"Cambiar a «{otro}»", () => Taller.Hacer(accion, P(("valor", otro)))));
        }
        var ips = SimSeguridad.Bloqueadas(e);
        Texto(rf.Position + new Vector2(10, 186), "IP bloqueadas: " + (ips.Count == 0 ? "ninguna (agrégalas en «Herramientas»)" : ""), 13, Suave);
        for (var i = 0; i < ips.Count && i < 4; i++)
        {
            var r = new Rect2(rf.Position + new Vector2(10 + i * 115, 196), new Vector2(110, 26));
            Caja(r, new Color("#3a1f2a"), Rojo, 1);
            Texto(r.Position + new Vector2(6, 18), ips[i], 12, Claro, Tema.Mono);
            var ip = ips[i];
            Agregar(r, $"Bloqueo de {ip}", ("Quitar este bloqueo", () => Taller.Hacer("seg_desbloquear_ip", P(("ip", ip)))));
        }

        // ---- antivirus ----
        var rv = new Rect2(505, 298, 475, 165);
        Marco(rv, $"Antivirus · {e["pc.nombre"]} ({u})");
        var aislada = e.Es("pc.aislada", "si");
        Texto(rv.Position + new Vector2(14, 52), "Firmas:", 14, Suave);
        Texto(rv.Position + new Vector2(110, 52), e.Es("av.firmas", "al_dia") ? "al día (hoy)" : "de hace 94 días", 14, e.Es("av.firmas", "al_dia") ? Verde : Ambar, Tema.Bold);
        Texto(rv.Position + new Vector2(14, 76), "Red:", 14, Suave);
        Texto(rv.Position + new Vector2(110, 76), aislada ? "AISLADA (solo habla con esta consola)" : "conectada", 14, aislada ? Ambar : Verde, Tema.Bold);
        Texto(rv.Position + new Vector2(14, 100), "Actividad:", 14, Suave);
        Texto(rv.Position + new Vector2(110, 100), e.Es("pc.malware", "si") ? "conexiones raras hacia internet" : "normal", 14, e.Es("pc.malware", "si") ? Rojo : Claro);
        Led(rv.Position + new Vector2(440, 60), e.Es("pc.malware", "si") ? "rojo" : e.Es("av.firmas", "vieja") ? "ambar" : "verde", 9);
        Agregar(new Rect2(rv.Position + new Vector2(0, 28), rv.Size - new Vector2(0, 28)), $"Antivirus de {e["pc.nombre"]}",
            (aislada ? "Reconectar la PC a la red" : "Aislar la PC de la red", () => Taller.Hacer("seg_aislar", P(("valor", aislada ? "no" : "si")))),
            ("Actualizar las firmas", () => Taller.Hacer("seg_firmas")),
            ("Escanear la PC completa", () => Taller.Hacer("seg_escanear")));

        // ---- filtro de correo ----
        var rm = new Rect2(505, 476, 475, 130);
        Marco(rm, "Filtro de correo · dominios bloqueados");
        var dom = SimSeguridad.Dominios(e);
        if (dom.Count == 0) Texto(rm.Position + new Vector2(14, 56), "Ninguno. (Agrega dominios en «Herramientas».)", 13, Suave);
        for (var i = 0; i < dom.Count && i < 3; i++)
        {
            var r = new Rect2(rm.Position + new Vector2(10, 36 + i * 30), new Vector2(455, 26));
            Caja(r, new Color("#3a1f2a"), Rojo, 1);
            Texto(r.Position + new Vector2(8, 18), dom[i], 13, Claro, Tema.Mono);
            var d = dom[i];
            Agregar(r, $"Dominio bloqueado {d}", ("Quitar este bloqueo", () => Taller.Hacer("seg_desbloquear_dominio", P(("dominio", d)))));
        }
    }

    /// <summary>Cabeceras del correo; con «Ojo de analista de amenazas» se resalta lo que no calza.</summary>
    static Control Cabeceras(EstadoEquipo e)
    {
        var txt = SimSeguridad.Cabeceras(e);
        if (Analisista.Game.Juego.I.Hab("amenazas") <= 0) return Taller.Consola(txt);
        var dom = e["correo.dominio"];
        var lineas = txt.Split('\n').Select(l =>
            l.Contains("FALLÓ") || (dom != "" && l.Contains(dom) && !l.StartsWith("Dominio real"))
                ? $"[color=#ff8a80]⚠ {Analisista.Core.Bb.Esc(l)}[/color]"
                : l.StartsWith("Dominio real") ? $"[color=#9be7b0]{Analisista.Core.Bb.Esc(l)}[/color]" : Analisista.Core.Bb.Esc(l));
        var r = Tema.Rico(string.Join("\n", lineas), 13);
        r.AddThemeFontOverride("normal_font", Tema.Mono);
        r.AddThemeColorOverride("default_color", Tema.CodigoTinta);
        r.Name = "CabecerasResaltadas";
        return r;
    }

    public override void Herramientas(VBoxContainer v)
    {
        var e = E;
        var u = SimSeguridad.Usuario(e);
        v.AddChild(Taller.Titulo($"Registro de inicios de sesión de {u}"));
        v.AddChild(Taller.CajaConsola(Taller.ConsolaLog(string.Join("\n", SimSeguridad.RegistroLogin(e)))));
        v.AddChild(Tema.Parrafo("Fíjate desde qué IP vienen los intentos: las de la oficina empiezan con 192.168.; las de afuera, no.", 13, null, Tema.Suave));

        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo("Firewall: bloquear una dirección IP"));
        var ip = new LineEdit { PlaceholderText = "ejemplo: 203.0.113.45", CustomMinimumSize = new Vector2(190, 0) };
        v.AddChild(Taller.Fila(ip, Taller.Boton("Bloquear IP", () => Taller.Hacer("seg_bloquear_ip", P(("ip", ip.Text))))));

        v.AddChild(Taller.Titulo("Filtro de correo: bloquear un dominio"));
        var dom = new LineEdit { PlaceholderText = "ejemplo: dominio-falso.com", CustomMinimumSize = new Vector2(240, 0) };
        v.AddChild(Taller.Fila(dom, Taller.Boton("Bloquear dominio", () => Taller.Hacer("seg_bloquear_dominio", P(("dominio", dom.Text))))));
        v.AddChild(Tema.Parrafo($"El dominio real de la empresa es {SimSeguridad.DominioEmpresa}. Nunca lo bloquees.", 13, null, Tema.Suave));

        if (e["correo.dominio"] != "")
        {
            v.AddChild(new HSeparator());
            v.AddChild(Taller.Titulo("Cabeceras del correo sospechoso"));
            v.AddChild(Taller.CajaConsola(Cabeceras(e)));
        }
    }
}
