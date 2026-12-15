using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Prueba automática del recorrido de la Fase 1 dentro del juego real:
///   godot --path . -- --prueba [--capturas=CARPETA]
/// Comprueba colisiones, hablar con Carla, recibir el ticket, sentarse en la PC, ejecutar Python,
/// revisar el caso 1, cortar un bucle infinito sin congelar el juego y volver a la oficina.
/// Termina con código 0 si todo pasa y 1 si algo falla.
/// </summary>
public partial class PruebaHumo : Node
{
    readonly List<string> _fallas = new();
    string? _capturas;
    Main M => GetParent<Main>();

    public override async void _Ready()
    {
        _capturas = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--capturas="))?.Split('=', 2)[1];
        try { await Correr(); }
        catch (Exception ex) { _fallas.Add("Excepción: " + ex); }
        GD.Print(_fallas.Count == 0 ? "PRUEBA OK" : "PRUEBA FALLÓ:\n - " + string.Join("\n - ", _fallas));
        GetTree().Quit(_fallas.Count == 0 ? 0 : 1);
    }

    void Comprobar(bool ok, string que)
    {
        GD.Print((ok ? "  ✓ " : "  ✗ ") + que);
        if (!ok) _fallas.Add(que);
    }

    async Task Cuadros(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    async Task Fisica(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    async Task Captura(string nombre)
    {
        if (_capturas is null || DisplayServer.GetName() == "headless") return;
        await Cuadros(3);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        System.IO.Directory.CreateDirectory(_capturas);
        img.SavePng(System.IO.Path.Combine(_capturas, nombre + ".png"));
        GD.Print("  · captura " + nombre);
    }

    async Task Correr()
    {
        GD.Print("Prueba de humo de Analisista (Fase 1)");
        var m = M;
        await Cuadros(5);

        // 1. personaje y oficina
        Comprobar(m.Ahora == Main.Modo.Personaje, "Sin partida, el juego pide crear el personaje");
        Juego.I.E.Jugador = new Core.Jugador { Nombre = "Yoseph", Avatar = 2 };
        Juego.I.Guardar();
        m.Bienvenida.Visible = false;
        m.IrAOficina();
        await Cuadros(5);
        var personasConEsqueleto = m.Personas.Values.Count(p => p.FindChildren("*", "Skeleton3D", true, false).Count > 0);
        Comprobar(personasConEsqueleto == 5, $"Las 5 personas tienen cuerpo con esqueleto ({personasConEsqueleto})");
        var cuerpos = m.Oficina.FindChildren("*", "StaticBody3D", true, false).Count;
        Comprobar(cuerpos > 35, $"La oficina tiene colisiones físicas ({cuerpos} cuerpos)");
        if (m.Ahora == Main.Modo.Conversando) { while (m.Dialogo.Abierto) { m.Dialogo.Avanzar(); m.Dialogo.Avanzar(); await Cuadros(2); } }
        await Cuadros(2);
        Comprobar(m.Ahora == Main.Modo.Oficina, "Después de la narración se puede caminar");
        m.Hud.MostrarEntrar(false);
        m.Yo.Activo = true;
        await Captura("01_entrada");

        // 2. colisiones: caminar 3 s contra el ventanal norte
        m.Yo.Teletransportar(new Vector3(2.0f, 0, -5.8f), new Vector2(2.0f, -7));
        Input.ActionPress(Entradas.Adelante);
        await Fisica(180);
        Input.ActionRelease(Entradas.Adelante);
        var z = m.Yo.GlobalPosition.Z;
        Comprobar(z > -7 + 0.2f && z < -6.3f, $"No se atraviesa la pared: llegó a z={z:0.00} (pared en -7)");
        // contra un escritorio
        m.Yo.Teletransportar(new Vector3(-1.45f, 0, 0.6f), new Vector2(-1.45f, -1.2f));
        Input.ActionPress(Entradas.Adelante);
        await Fisica(120);
        Input.ActionRelease(Entradas.Adelante);
        z = m.Yo.GlobalPosition.Z;
        Comprobar(z > -0.85f, $"No se atraviesa un escritorio: z={z:0.00}");
        // aceleración progresiva
        m.Yo.Teletransportar(new Vector3(0, 0, 4.5f), new Vector2(-4, 4.5f));
        Input.ActionPress(Entradas.Adelante);
        await Fisica(3);
        var v1 = m.Yo.Velocity.Length();
        await Fisica(30);
        var v2 = m.Yo.Velocity.Length();
        Input.ActionRelease(Entradas.Adelante);
        Comprobar(v1 < v2 && v2 > 2.4f, $"Acelera suave: {v1:0.00} → {v2:0.00} m/s");

        // 3. hablar con Carla
        var l = Oficina.Lugares["carla"];
        m.Yo.Teletransportar(l.Pos, l.Mira, -0.12f);
        await Fisica(8);
        await Cuadros(4);
        Comprobar(m.Yo.Apuntado == "carla", $"Mirando a Carla se ve «E · Hablar con Carla» (apunta: '{m.Yo.Apuntado}')");
        await Captura("02_carla");
        Input.ActionPress(Entradas.Usar);
        m.Yo._UnhandledInput(new InputEventAction { Action = Entradas.Usar, Pressed = true });
        Input.ActionRelease(Entradas.Usar);
        await Cuadros(30);
        Comprobar(m.Dialogo.Abierto, "Se abre la conversación con Carla");
        Comprobar(m.Personas["carla"].Hablando, "Carla gesticula mientras habla");
        Comprobar(m.Personas["carla"].EstadoAnimacion == "de_pie" && m.Personas["rosa"].EstadoAnimacion == "sentado",
            $"Animaciones con AnimationTree: Carla «{m.Personas["carla"].EstadoAnimacion}», Rosa «{m.Personas["rosa"].EstadoAnimacion}»");
        await Cuadros(60);
        await Captura("03_dialogo");
        for (var i = 0; i < 10 && m.Dialogo.Abierto; i++) { m.Dialogo.Avanzar(); m.Dialogo.Avanzar(); await Cuadros(3); }
        Comprobar(Juego.I.E.Est(1).Ticket, "Carla entregó el ticket del caso 1");

        // 4. ir a la computadora
        l = Oficina.Lugares["pc"];
        m.Yo.Teletransportar(l.Pos, l.Mira, -0.35f);
        await Fisica(8);
        await Cuadros(4);
        Comprobar(m.Yo.Apuntado == "pc", $"Mirando el monitor se puede usar la computadora (apunta: '{m.Yo.Apuntado}')");
        await Captura("04_mi_escritorio");
        m.Yo._UnhandledInput(new InputEventAction { Action = Entradas.Usar, Pressed = true });
        for (var i = 0; i < 300 && m.Ahora != Main.Modo.Computadora; i++) await Cuadros(1);
        Comprobar(m.Ahora == Main.Modo.Computadora && m.Pc.Abierto, "Al sentarse se abre el escritorio nativo");
        await Cuadros(120);
        await Captura("05_computadora");

        // 5. Python real: ejecutar y revisar el caso 1
        await Juego.I.Python.Iniciar();
        var py = Juego.I.Python.Estado;
        Comprobar(py == PythonBridge.EstadoPy.Listo, $"Python con pandas disponible ({Juego.I.Python.Detalle})");
        if (py == PythonBridge.EstadoPy.Listo)
        {
            var aviso = await m.Pc.ProbarCodigo(Juego.I.Casos[0].CodigoInicial, false);
            Comprobar(aviso.Contains("Falta completar"), "El código inicial explica que falta completar el espacio ___");
            await Cuadros(20);
            await Captura("06_error_explicado");
            aviso = await m.Pc.ProbarCodigo(Juego.I.Casos[0].Solucion, true);
            Comprobar(Juego.I.E.Est(1).Hecho && Juego.I.E.Est(1).Puntos == 110, $"El caso 1 se aprueba a la primera: 100 + 10 de bonus (puntos: {Juego.I.E.Est(1).Puntos}; intentos: {Juego.I.E.Est(1).Intentos})");
            await Cuadros(40);
            await Captura("07_caso_resuelto");
            if (PythonBridge.SoloIncluido)
                Comprobar(Juego.I.Python.EsIncluido, $"Se usa el Python que viene con el juego ({Juego.I.Python.Ejecutable})");
            // las 5 misiones con su solución (sin tocar la partida): respuestas correctas y gráficos
            foreach (var c in Juego.I.Casos)
            {
                var r = await Juego.I.Python.Ejecutar(c.Solucion);
                var items = c.Respuestas.Select(kv => Core.Puntaje.Compara(c, kv.Key, r.Vars.TryGetValue(kv.Key, out var v) ? v : null, kv.Value)).ToList();
                var imagenes = r.Salidas.Count(x => x.GetProperty("tipo").GetString() == "imagen");
                var tieneGrafico = c.Solucion.Contains("plot");
                Comprobar(r.Estado == ResultadoPython.Fin.Listo && r.Error is null && items.All(x => x.Ok) && (!tieneGrafico || imagenes > 0),
                    $"Misión {c.Id} ({c.Titulo}) se resuelve con Python" + (tieneGrafico ? $" y muestra su gráfico ({imagenes})" : "")
                    + (r.Error is { } er ? $" · error: {er.Tipo} {er.Mensaje}" : "") + (r.Estado != ResultadoPython.Fin.Listo ? " · " + r.Mensaje : ""));
            }
            var g = await Juego.I.Python.Ejecutar("import pandas as pd\nimport matplotlib.pyplot as plt\ndf = pd.read_csv('caso1_ventas_bodega.csv')\ndf.groupby('categoria')['total'].sum().plot(kind='bar')\nplt.title('Ventas')");
            Comprobar(g.Salidas.Any(x => x.GetProperty("tipo").GetString() == "imagen"), "Un gráfico de matplotlib llega como imagen");
            var prot = await Juego.I.Python.Ejecutar($"open(r'{System.IO.Path.Combine(Juego.I.Python.CarpetaDatos, "caso1_ventas_bodega.csv")}', 'w')");
            Comprobar(prot.Error?.Tipo == "PermissionError", "El código no puede tocar los CSV originales del juego");
            // bucle infinito: el juego sigue dibujando mientras Python está trabado
            Juego.I.Python.LimiteSegundos = 3;
            // cuadros por segundo normales de esta máquina (con GPU por software son muy pocos)
            var b0 = Engine.GetProcessFrames(); var bt = Time.GetTicksMsec();
            await ToSignal(GetTree().CreateTimer(1.5), SceneTreeTimer.SignalName.Timeout);
            var fpsBase = (Engine.GetProcessFrames() - b0) / ((Time.GetTicksMsec() - bt) / 1000.0);
            var antes = Engine.GetProcessFrames();
            var t0 = Time.GetTicksMsec();
            aviso = await m.Pc.ProbarCodigo("while True:\n    pass", false);
            var cuadros = Engine.GetProcessFrames() - antes;
            var seg = (Time.GetTicksMsec() - t0) / 1000.0;
            Comprobar(aviso.Contains("tardó"), "Un bucle infinito se detiene con un mensaje claro");
            Comprobar(cuadros >= fpsBase * seg * 0.5, $"El juego no se congela mientras Python trabaja ({cuadros} cuadros en {seg:0.0} s; normal: {fpsBase:0.0} por segundo)");
            await Juego.I.Python.Iniciar();
            aviso = await m.Pc.ProbarCodigo("print('hola de nuevo')", false);
            Comprobar(aviso.Contains("funcionó"), "Después del bucle infinito, Python vuelve a funcionar");
            Juego.I.Python.LimiteSegundos = 15;
        }

        // 6. volver a la oficina
        m.Pc.EmitSignal(UI.Escritorio.SignalName.VolverOficina);
        for (var i = 0; i < 200 && m.Ahora != Main.Modo.Oficina && m.Ahora != Main.Modo.Conversando; i++) await Cuadros(1);
        Comprobar(m.Ahora is Main.Modo.Oficina or Main.Modo.Conversando, "Se vuelve a la oficina sin recargar la escena");
        while (m.Dialogo.Abierto) { m.Dialogo.Avanzar(); m.Dialogo.Avanzar(); await Cuadros(2); }
        Comprobar(Juego.I.E.Total() >= 100, $"El marcador conserva los puntos ({Juego.I.E.Total()})");
        // vista general de la oficina para la captura
        m.Yo.Teletransportar(new Vector3(-7.6f, 0, 5.4f), new Vector2(2, -4), -0.08f);
        await Cuadros(30);
        await Captura("08_oficina_general");
        m.Yo.Teletransportar(new Vector3(7.5f, 0, -1.0f), new Vector2(-2, -5), -0.12f);
        await Cuadros(30);
        await Captura("09_diego_ventanal");

        // 7. guardado: el archivo existe y se puede leer
        var json = Juego.LeerTexto("user://prueba-partida.json");
        var e2 = Core.Estado.DesdeJson(json);
        Comprobar(e2.Est(1).Hecho && e2.Jugador?.Nombre == "Yoseph", "La partida se guardó en disco y se vuelve a leer");
    }
}
