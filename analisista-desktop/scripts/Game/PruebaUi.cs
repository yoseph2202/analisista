using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Analisista.Core;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Prueba de la interfaz en varias resoluciones y escalas (como la escala de Windows):
/// 1280×720, 1920×1080 y 2560×1440, al 100 % y al 150 %.
/// Comprueba que ningún texto del HUD se aplaste (letra por letra), que los paneles no se tapen entre sí,
/// que todo quede dentro de la pantalla, y recorre todos los mensajes de interacción.
/// Uso (necesita ventana real): godot --path . -- --prueba-ui [--capturas=DIR] [--prefijo=antes]
/// </summary>
public partial class PruebaUi : Node
{
    public Main M = null!;
    readonly List<string> _fallas = new();
    int _ok;
    string? _capturas;
    string _prefijo = "";

    public override async void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        _capturas = args.FirstOrDefault(a => a.StartsWith("--capturas="))?.Split('=', 2)[1];
        _prefijo = args.FirstOrDefault(a => a.StartsWith("--prefijo="))?.Split('=', 2)[1] ?? "";
        try { await Correr(); }
        catch (System.Exception e) { _fallas.Add("Excepción: " + e); }
        GD.Print(_fallas.Count == 0 ? $"PRUEBA UI OK ({_ok} comprobaciones)" : "PRUEBA UI FALLÓ:\n - " + string.Join("\n - ", _fallas.Take(60)));
        GetTree().Quit(_fallas.Count == 0 ? 0 : 1);
    }

    void Comprobar(bool ok, string que)
    {
        if (ok) _ok++; else { _fallas.Add(que); GD.Print("  ✗ " + que); }
    }

    async Task Cuadros(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

    async Task Captura(string nombre)
    {
        if (_capturas is null || DisplayServer.GetName() == "headless") return;
        await Cuadros(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        System.IO.Directory.CreateDirectory(_capturas);
        img.SavePng(System.IO.Path.Combine(_capturas, (_prefijo == "" ? "" : _prefijo + "_") + nombre + ".png"));
        GD.Print("  · captura " + nombre);
    }

    async Task Correr()
    {
        var m = M;
        Juego.I.Graficos.Nivel = Graficos.Calidad.Bajo;
        m.AplicarAjustes();
        await Cuadros(5);
        Juego.I.E.Jugador = new Core.Jugador { Nombre = "Yoseph", Avatar = 2 };
        m.Bienvenida.Visible = false;
        m.IrAOficina();
        await Cuadros(5);
        while (m.Dialogo.Abierto) { m.Dialogo.Avanzar(); m.Dialogo.Avanzar(); await Cuadros(2); }
        m.Hud.MostrarEntrar(false);
        m.Yo.Activo = true;

        // vistas de la oficina para comparar luces y reflejos (calidad Alta, sin HUD)
        if (OS.GetCmdlineUserArgs().Contains("--vistas"))
        {
            Juego.I.Graficos.Nivel = Graficos.Calidad.Alto;
            m.AplicarAjustes();
            DisplayServer.WindowSetSize(new Vector2I(1920, 1080));
            m.Hud.Visible = false;
            foreach (var (n, pos, mira, pitch) in new[]
                     {
                         ("vista_general", new Vector3(-7.6f, 0, 5.4f), new Vector2(2, -4), -0.08f),
                         ("vista_ventanal", new Vector3(7.5f, 0, -1.0f), new Vector2(-2, -5), -0.12f),
                         ("vista_escritorios", new Vector3(-2.6f, 0, 0.9f), new Vector2(1.2f, -1.6f), -0.35f),
                         ("vista_servidores", new Vector3(4.6f, 0, 4.2f), new Vector2(8.3f, 5.4f), -0.05f),
                         ("vista_puerta_servidores", new Vector3(3.6f, 0, 3.4f), new Vector2(8f, 3.7f), -0.05f),
                     })
            {
                m.Yo.Teletransportar(pos, mira, pitch);
                await Cuadros(20);
                await Captura(n);
            }
            if (OS.GetCmdlineUserArgs().Contains("--solo-vistas")) { GD.Print("VISTAS OK"); GetTree().Quit(); return; }
            m.Hud.Visible = true;
            Juego.I.Graficos.Nivel = Graficos.Calidad.Bajo;
            m.AplicarAjustes();
        }

        // escena típica: mirando a Carla, con objetivo, aviso de incidente, flecha y notificación
        var l = Oficina.Lugares["carla"];
        m.Yo.Teletransportar(l.Pos, l.Mira, -0.05f);
        m.Guia = "router";
        m.ObjetivoExtra = "Reiniciar el router de internet en el cuarto de servidores";
        m.ActualizarObjetivo();
        m.Hud.Aviso("Sin internet en la oficina", "El router se colgó. Ve al cuarto de servidores (esquina del fondo, con vidrio) y reinícialo.");
        m.Hud.Notificar("Carla te asignó un caso", "Misión 2: ¿Qué producto se vende más?");
        await Cuadros(10);

        foreach (var (w, h) in new[] { (1280, 720), (1920, 1080), (2560, 1440) })
            foreach (var escala in new[] { 1f, 1.5f })
            {
                if (DisplayServer.GetName() != "headless")
                {
                    DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                    DisplayServer.WindowSetSize(new Vector2I(w, h));
                }
                GetTree().Root.ContentScaleFactor = escala;
                await Cuadros(12);
                var nombre = $"{h}p_{escala * 100:0}";
                m.Hud.Apuntando("carla");
                await Cuadros(4);
                Revisar(m, nombre + " (Hablar con Carla)");
                await Captura(nombre);
                foreach (var k in Conversaciones.Acciones.Keys)
                {
                    m.Hud.Apuntando(k);
                    await Cuadros(2);
                    Revisar(m, $"{nombre} ({k})", soloTextos: true);
                }
                m.Hud.Apuntando("");

                // diálogo
                m.Decir(new[] { new Linea("carla", "Hola, Yoseph. Tengo un caso nuevo para ti: la bodega de la esquina quiere saber qué categoría vende más y en qué día de la semana."), new Linea("yo", "Perfecto.") }, "carla", null);
                await Cuadros(40);
                Textos(m.Dialogo, nombre + " diálogo");
                await Captura(nombre + "_dialogo");
                while (m.Dialogo.Abierto) { m.Dialogo.Avanzar(); m.Dialogo.Avanzar(); await Cuadros(2); }

                // menú de pausa: inicio, opciones y glosario
                m.Pausa.Abrir(); await Cuadros(4);
                Textos(m.Pausa, nombre + " pausa");
                m.Pausa.VerOpciones(); await Cuadros(4);
                Textos(m.Pausa, nombre + " opciones");
                await Captura(nombre + "_opciones");
                m.Pausa.VerGlosario(); await Cuadros(4);
                Textos(m.Pausa, nombre + " glosario");
                m.Pausa.Cerrar();

                // la computadora con cada programa
                m.Pc.Mostrar(1);
                await ToSignal(GetTree().CreateTimer(2.0), SceneTreeTimer.SignalName.Timeout);
                foreach (var app in new[] { "correo", "datos", "glosario", "editor", "chat" })
                {
                    m.Pc.AbrirApp(app);
                    await Cuadros(4);
                    Textos(m.Pc, $"{nombre} computadora/{app}");
                    foreach (var problema in m.Pc.ProblemasDeVentanas()) Comprobar(false, $"{nombre} computadora/{app}: {problema}");
                    _ok++;
                }
                await Captura(nombre + "_computadora");
                m.Pc.Ocultar();
                m.Hud.Visible = true;
                await Cuadros(2);
            }
        GetTree().Root.ContentScaleFactor = 1;
    }

    /// <summary>Ningún texto visible de esta pantalla se aplasta ni se sale de la pantalla.</summary>
    void Textos(Node raiz, string donde)
    {
        var pantalla = GetViewport().GetVisibleRect();
        foreach (var lab in Todos<Label>(raiz).Where(x => x.IsVisibleInTree() && x.Text.Trim() != ""))
        {
            var fuente = lab.GetThemeFont("font");
            var tam = lab.GetThemeFontSize("font_size");
            var palabra = lab.Text.Split(' ', '\n').Max(p => fuente.GetStringSize(p, HorizontalAlignment.Left, -1, tam).X);
            var aplastable = lab.AutowrapMode != TextServer.AutowrapMode.Off && lab.TextOverrunBehavior == TextServer.OverrunBehavior.NoTrimming;
            if (aplastable)
                Comprobar(lab.Size.X + 1 >= Mathf.Min(palabra, 400), $"{donde}: «{Corto(lab.Text)}» se aplasta ({lab.Size.X:0}px para {palabra:0}px)");
            if (!DentroDeScroll(lab))
                Comprobar(pantalla.Encloses(lab.GetGlobalRect().Grow(-1)), $"{donde}: «{Corto(lab.Text)}» se sale de la pantalla");
        }
    }

    static bool DentroDeScroll(Node n)
    {
        for (var p = n.GetParent(); p is not null; p = p.GetParent()) if (p is ScrollContainer) return true;
        return false;
    }

    /// <summary>Los textos no se aplastan, los paneles no se tapan y todo queda dentro de la pantalla.</summary>
    void Revisar(Main m, string donde, bool soloTextos = false)
    {
        var pantalla = m.Hud.GetChild<Control>(0).GetViewportRect();
        var hud = m.Hud.GetChild<Control>(0);
        foreach (var lab in Todos<Label>(hud).Where(x => x.IsVisibleInTree() && x.Text.Trim() != ""))
        {
            var fuente = lab.GetThemeFont("font");
            var tam = lab.GetThemeFontSize("font_size");
            var largo = fuente.GetStringSize(lab.Text.Split('\n').OrderByDescending(s => s.Length).First(), HorizontalAlignment.Left, -1, tam).X;
            var palabra = lab.Text.Split(' ', '\n').Max(p => fuente.GetStringSize(p, HorizontalAlignment.Left, -1, tam).X);
            // una etiqueta "aplastada" es más angosta que su palabra más larga (o que su texto, si es corto)
            Comprobar(lab.Size.X + 1 >= Mathf.Min(largo, palabra), $"{donde}: «{Corto(lab.Text)}» se aplasta ({lab.Size.X:0}px para {palabra:0}px)");
            var r = lab.GetGlobalRect();
            Comprobar(pantalla.Encloses(r.Grow(-1)), $"{donde}: «{Corto(lab.Text)}» se sale de la pantalla");
        }
        if (soloTextos) return;
        var paneles = hud.GetChildren().OfType<Control>()
            .Where(c => c.Visible && c.Size.X > 10 && c.Size.Y > 10 && c.Size.X < pantalla.Size.X * 0.95f)
            .ToList();
        for (var i = 0; i < paneles.Count; i++)
        {
            Comprobar(pantalla.Encloses(paneles[i].GetGlobalRect().Grow(-1)), $"{donde}: el panel {paneles[i].Name} se sale de la pantalla");
            for (var j = i + 1; j < paneles.Count; j++)
                Comprobar(!paneles[i].GetGlobalRect().Intersects(paneles[j].GetGlobalRect()),
                    $"{donde}: se tapan {Describir(paneles[i])} y {Describir(paneles[j])}");
        }
    }

    static string Describir(Control c) => Todos<Label>(c).FirstOrDefault(l => l.Text != "") is { } l ? $"«{Corto(l.Text)}»" : c.Name;
    static string Corto(string t) => t.Length > 30 ? t[..30] + "…" : t;

    static IEnumerable<T> Todos<T>(Node n) where T : Node
    {
        foreach (var c in n.GetChildren())
        {
            if (c is T t) yield return t;
            foreach (var x in Todos<T>(c)) yield return x;
        }
    }
}
