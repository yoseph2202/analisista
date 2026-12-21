using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Analisista.Core.Soporte;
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
        Comprobar(personasConEsqueleto == m.Personas.Count && m.Personas.Count == 12, $"Las 12 personas tienen cuerpo con esqueleto ({personasConEsqueleto})");
        var cuerpos = m.Oficina.FindChildren("*", "StaticBody3D", true, false).Count;
        Comprobar(cuerpos > 35, $"La oficina tiene colisiones físicas ({cuerpos} cuerpos)");
        if (m.Ahora == Main.Modo.Conversando) { while (m.Dialogo.Abierto) { m.Dialogo.Avanzar(); m.Dialogo.Avanzar(); await Cuadros(2); } }
        await Cuadros(2);
        Comprobar(m.Ahora == Main.Modo.Oficina, "Después de la narración se puede caminar");
        m.Hud.MostrarEntrar(false);
        m.Yo.Activo = true;
        await Captura("01_entrada");
        if (OS.GetCmdlineUserArgs().Contains("--solo-edificio")) { await ProbarEdificio(m); await ProbarPiso4(m); await ProbarSoporte(m); await ProbarDepartamentos(m); await ProbarAlas(m); await ProbarServidor(m); await ProbarSO(m); return; }
        if (OS.GetCmdlineUserArgs().Contains("--solo-soporte")) { await ProbarSoporte(m); return; }
        if (OS.GetCmdlineUserArgs().Contains("--solo-habilidades")) { await ProbarHabilidades(m); return; }
        if (OS.GetCmdlineUserArgs().Contains("--solo-piso4")) { await ProbarPiso4(m); return; }
        if (OS.GetCmdlineUserArgs().Contains("--solo-servidor")) { await ProbarServidor(m); return; }
        if (OS.GetCmdlineUserArgs().Contains("--solo-so")) { await ProbarServidor(m); await ProbarSO(m); return; }
        if (OS.GetCmdlineUserArgs().Contains("--solo-deptos")) { await ProbarDepartamentos(m); await ProbarAlas(m); await ProbarServidor(m); await ProbarSO(m); return; }   // atajo para revisar la Fase 7.2-7.4   // atajo para revisar la Fase 7.1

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
        // se puede entrar caminando al cuarto de servidores (puerta en x=6, entre z=3 y z=4,2)
        m.Yo.Teletransportar(new Vector3(4.8f, 0, 3.6f), new Vector2(8f, 3.6f));
        Input.ActionPress(Entradas.Adelante);
        await Fisica(150);
        Input.ActionRelease(Entradas.Adelante);
        var xs = m.Yo.GlobalPosition.X;
        Comprobar(xs > 6.8f, $"Se entra caminando al cuarto de servidores: x={xs:0.00} (puerta en x=6)");
        // ningún objeto de la oficina es más alto que el techo (modelos con otra unidad de medida)
        var gigantes = m.Oficina.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
            .Select(mi => (mi, bb: mi.GlobalTransform * mi.GetAabb())).Where(t => Mathf.Abs(t.bb.GetCenter().X) < Oficina.AN && Mathf.Abs(t.bb.GetCenter().Z) < Oficina.FO)   // lo de afuera (ciudad) no cuenta
            .Where(t => t.mi.GetParent() != m.Oficina.Piso4)   // losas y techo del piso 4 (estructura, no muebles)
            .Where(t => t.bb.Size.Y > 3.1f || t.bb.Size.X > 20f || t.bb.Size.Z > 16f)
            .Select(t => $"{t.mi.GetParent().Name}/{t.mi.Name} {t.bb.Size}").ToList();
        Comprobar(gigantes.Count == 0, "Ningún mueble atraviesa paredes ni techo por su tamaño" + (gigantes.Count > 0 ? ": " + string.Join(", ", gigantes) : ""));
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

        // 7. Fase 4: incidentes (en modo rápido)
        await ProbarIncidentes(m);
        await ProbarRutina(m);
        await ProbarEdificio(m);
        await ProbarPiso4(m);
        await ProbarSoporte(m);
        await ProbarDepartamentos(m);
        await ProbarAlas(m);
        await ProbarServidor(m);
        await ProbarSO(m);
        await ProbarHabilidades(m);

        // 8. guardado: el archivo existe y se puede leer
        var json = Juego.LeerTexto("user://prueba-partida.json");
        var e2 = Core.Estado.DesdeJson(json);
        Comprobar(e2.Est(1).Hecho && e2.Jugador?.Nombre == "Yoseph", "La partida se guardó en disco y se vuelve a leer");
    }

    async Task CerrarDialogos(Main m, int maxCuadros = 600)
    {
        for (var i = 0; i < maxCuadros; i++)
        {
            if (m.Dialogo.Abierto) { m.Dialogo.Avanzar(); m.Dialogo.Avanzar(); }
            await Cuadros(2);
            if (!m.Dialogo.Abierto && m.Ahora == Main.Modo.Oficina) return;
        }
    }

    async Task Esperar(System.Func<bool> cond, Main m, int maxCuadros = 900)
    {
        for (var i = 0; i < maxCuadros && !cond(); i++)
        {
            if (m.Dialogo.Abierto) { m.Dialogo.Avanzar(); m.Dialogo.Avanzar(); }
            await Cuadros(2);
        }
    }

    async Task ProbarIncidentes(Main m)
    {
        var inc = m.Inc;
        var e = Juego.I.E;
        inc.Rapido = true;
        await CerrarDialogos(m);
        var antes = e.Total();

        // internet
        inc.EmpezarInternet();
        Comprobar(e.Inc.GetValueOrDefault("internet") == 1 && Incidentes.SinInternet, "Internet: se cae y queda marcado");
        await CerrarDialogos(m);
        Comprobar(m.Guia == "router" && m.Hud.AvisoVisible, "Internet: aviso y flecha hacia el router");
        m.Yo.Teletransportar(Oficina.Lugares["router"].Pos, Oficina.Lugares["router"].Mira, 0);
        Comprobar(inc.Usar("router"), "Internet: usar el router lo reinicia");
        await Esperar(() => e.Inc.GetValueOrDefault("internet") == 2, m);
        await CerrarDialogos(m);
        Comprobar(e.Inc.GetValueOrDefault("internet") == 2 && !Incidentes.SinInternet && e.Bonos.GetValueOrDefault("internet") == 15, "Internet: vuelve y da +15");

        // servidor
        inc.EmpezarServidor();
        await CerrarDialogos(m);
        Comprobar(inc.Usar("pc"), "Servidor caído: la PC espera a que se arregle");
        await CerrarDialogos(m);
        Comprobar(inc.Usar("servidor"), "Servidor caído: se reinicia desde el rack");
        await Esperar(() => e.Inc.GetValueOrDefault("servidor") == 2, m);
        await CerrarDialogos(m);
        Comprobar(e.Bonos.GetValueOrDefault("servidor") == 15 && !inc.Usar("pc"), "Servidor: vuelve, da +15 y la PC se puede usar");
        await CerrarDialogos(m);

        // corte de luz
        var techo0 = m.Oficina.LucesTecho[0].LightEnergy;
        inc.EmpezarApagon();
        await Esperar(() => m.Dialogo.Abierto, m, 200);
        await Cuadros(30);
        m.Yo.Teletransportar(new Vector3(-1.5f, 0, 2.6f), new Vector2(0.3f, -1), -0.05f);
        await Captura("10_corte_de_luz");
        Comprobar(m.Oficina.LucesTecho[0].LightEnergy < techo0 * 0.3f && m.Oficina.LucesEmergencia.Any(l => l.LightEnergy > 0), "Corte de luz: se apagan las luces y prenden las de emergencia");
        await Esperar(() => e.Inc.GetValueOrDefault("luz") == 2, m);
        await Cuadros(60);
        Comprobar(e.Bonos.GetValueOrDefault("luz") == 10 && m.Oficina.LucesTecho[0].LightEnergy > techo0 * 0.8f, "Corte de luz: vuelve con el grupo electrógeno y da +10");

        // sismo: me agacho junto a la columna con letrero de zona segura
        await CerrarDialogos(m);
        var col = Oficina.Columnas[0];
        m.Yo.Teletransportar(new Vector3(col.X + 0.9f, 0, col.Y), new Vector2(-1, 0), 0);
        inc.EmpezarSismo();
        Comprobar(inc.FaseSismo == 1 && m.Guia == "zona", "Sismo: empieza y guía a la zona segura");
        m.Yo.Agachado = true;
        await Cuadros(20);
        Comprobar(m.Yo.Temblor > 0, "Sismo: la cámara tiembla");
        await Captura("11_sismo");
        Comprobar(inc.Usar("pc"), "Sismo: primero la seguridad (no se puede usar la PC)");
        await Esperar(() => inc.FaseSismo == 2, m);
        Comprobar(inc.FaseSismo == 2 && m.Guia == "salida", "Sismo: termina y pide evacuar");
        await CerrarDialogos(m);
        var s = Oficina.Lugares["salida"];
        m.Yo.Teletransportar(new Vector3(s.Mira.X, 0, s.Mira.Y - 0.5f), new Vector2(0, 1), 0);
        await Esperar(() => e.Inc.GetValueOrDefault("sismo") == 2, m);
        await CerrarDialogos(m);
        Comprobar(e.Bonos.GetValueOrDefault("sismo") == 25, $"Sismo: protegerse y evacuar da +25 ({e.Bonos.GetValueOrDefault("sismo")})");
        Comprobar(e.Total() == antes + 65, $"Incidentes: solo suman puntos ({antes} → {e.Total()})");
        Comprobar(m.Yo.Temblor == 0 && m.Guia is null, "Incidentes: todo vuelve a la normalidad");
    }

    async Task ProbarRutina(Main m)
    {
        // la ruta no atraviesa muebles ni paredes (cápsula del ancho de una persona)
        var espacio = m.Oficina.GetWorld3D().DirectSpaceState;
        var forma = new CapsuleShape3D { Radius = 0.2f, Height = 1.2f };
        var q = new PhysicsShapeQueryParameters3D { Shape = forma, CollideWithAreas = false };
        var choques = new List<string>();
        var r = Rutinas.RutaCafe;
        for (var i = 0; i + 1 < r.Length; i++)
            for (var t = 0f; t <= 1f; t += 0.05f)
            {
                var p = r[i].Lerp(r[i + 1], t);
                q.Transform = new Transform3D(Basis.Identity, p + Vector3.Up * 0.95f);
                foreach (var h in espacio.IntersectShape(q, 4))
                    if (h["collider"].AsGodotObject() is StaticBody3D sb && sb.GetParent() is not Persona) choques.Add($"{sb.GetParent()?.Name}/{sb.Name} en ({p.X:0.0}, {p.Z:0.0})");
            }
        Comprobar(choques.Count == 0, "La ruta de Diego no choca con nada" + (choques.Count > 0 ? ": " + string.Join(", ", choques.Distinct().Take(5)) : ""));

        var ru = m.Rutina;
        var d = ru.Quien;
        var casa = d.GlobalPosition;
        ru.Rapido = true;
        m.Yo.Teletransportar(new Vector3(0, 0, 5.4f), new Vector2(0, -1), 0);
        await CerrarDialogos(m);
        ru.SalirYa();
        await Esperar(() => ru.Caminando, m, 100);
        await Cuadros(20);
        m.Yo.Teletransportar(new Vector3(1.5f, 0, 5.6f), new Vector2(0.5f, -0.9f), -0.05f);
        await Captura("12_diego_camina");
        Comprobar(ru.Caminando && d.EstadoAnimacion == "caminar", $"Diego camina con la animación de caminar ({d.EstadoAnimacion})");
        await Esperar(() => ru.EnCafe, m, 3000);
        var cafe = Oficina.Lugares["cafe"].Mira;
        Comprobar(ru.EnCafe && new Vector2(d.GlobalPosition.X - cafe.X, d.GlobalPosition.Z - cafe.Y).Length() < 1.6f, "Diego llega a la cafetera");
        await Esperar(() => ru.Paseos == 1, m, 3000);
        Comprobar(ru.Paseos == 1 && d.GlobalPosition.DistanceTo(casa) < 0.05f, "Diego vuelve a su sitio");
        await Cuadros(60);
        Comprobar(d.EstadoAnimacion == "de_pie", $"Diego queda de pie al volver ({d.EstadoAnimacion})");
    }

    /// <summary>Fase 7.1: pasillo, soporte técnico y redes; malla de navegación, puerta automática y NPC que cambian de oficina.</summary>
    async Task ProbarEdificio(Main m)
    {
        GD.Print("Fase 7.1: edificio ampliado");
        var malla = m.Oficina.Navegable.NavigationMesh;
        Comprobar(malla.GetPolygonCount() > 50, $"Se horneó la malla de navegación ({malla.GetPolygonCount()} polígonos)");
        await Fisica(3);
        var mapa = m.Oficina.GetWorld3D().NavigationMap;
        var desde = Oficina.Lugares["pc"].Pos;
        foreach (var k in new[] { "banco_pc", "rack_red", "impresora_soporte", "patricia", "impresora_datos", "almacen", "cafe", "redes", "soporte" })
        {
            var meta = Oficina.Lugares[k].Pos;
            var ruta = NavigationServer3D.MapGetPath(mapa, desde, meta, true);
            var fin = ruta.Length > 0 ? ruta[^1] : desde;
            Comprobar(ruta.Length > 1 && new Vector2(fin.X - meta.X, fin.Z - meta.Z).Length() < 0.5f, $"Hay camino desde mi escritorio hasta {k} ({ruta.Length} puntos)");
        }
        // los lugares de "Ir directo" nuevos no quedan dentro de un mueble
        var espacio = m.Oficina.GetWorld3D().DirectSpaceState;
        var q = new PhysicsShapeQueryParameters3D { Shape = new CapsuleShape3D { Radius = 0.3f, Height = 1.6f }, CollideWithAreas = false };
        foreach (var k in new[] { "pasillo", "soporte", "redes", "banco_pc", "impresora_soporte", "impresora_datos", "rack_red", "almacen", "patricia", "julio" })
        {
            q.Transform = new Transform3D(Basis.Identity, Oficina.Lugares[k].Pos + Vector3.Up * 0.95f);
            var choques = espacio.IntersectShape(q, 4).Where(h => h["collider"].AsGodotObject() is StaticBody3D sb && sb.GetParent() is not Persona).ToList();
            Comprobar(choques.Count == 0, $"El punto «{k}» está libre para el jugador");
        }

        // puerta automática entre Análisis de datos y el pasillo
        var puerta = m.Oficina.PuertasAuto[0];
        m.Yo.Teletransportar(new Vector3(-4, 0, 5.5f), new Vector2(0, 1), 0);
        await Fisica(90);
        Comprobar(!puerta.Abierta, "La puerta del pasillo está cerrada si no hay nadie cerca");
        m.Yo.Teletransportar(new Vector3(-1, 0, 6.0f), new Vector2(0, 1), 0);
        await Fisica(90);
        Comprobar(puerta.Abierta, "La puerta se abre sola al acercarme");
        m.Yo.Teletransportar(Oficina.Lugares["pasillo"].Pos, Oficina.Lugares["pasillo"].Mira, -0.05f);
        await Fisica(10);
        Comprobar(m.Yo.GlobalPosition.Z > 7.5f, "Puedo pasar al pasillo");
        m.Yo.Teletransportar(new Vector3(-7.6f, 0, 8.6f), new Vector2(8, 8.9f), -0.05f);
        await Cuadros(20);
        await Captura("13_pasillo");
        m.Yo.Teletransportar(new Vector3(-4.5f, 0, 10.6f), new Vector2(-6.5f, 16), -0.1f);
        await Cuadros(30);
        await Captura("14_soporte");
        m.Yo.Teletransportar(new Vector3(4.6f, 0, 10.6f), new Vector2(3.6f, 16.5f), -0.05f);
        await Cuadros(30);
        await Captura("15_redes");
        var l = Oficina.Lugares["patricia"];
        m.Yo.Teletransportar(l.Pos, l.Mira, -0.15f);
        await Fisica(8);
        await Cuadros(4);
        Comprobar(m.Yo.Apuntado == "patricia", $"Puedo hablar con Patricia en soporte (apunta: '{m.Yo.Apuntado}')");
        l = Oficina.Lugares["banco_pc"];
        m.Yo.Teletransportar(l.Pos, l.Mira, -0.45f);
        await Fisica(8);
        await Cuadros(4);
        Comprobar(m.Yo.Apuntado == "banco_pc", $"Puedo usar el banco de pruebas (apunta: '{m.Yo.Apuntado}')");
        l = Oficina.Lugares["rack_red"];
        m.Yo.Teletransportar(l.Pos, l.Mira, -0.1f);
        await Fisica(8);
        await Cuadros(4);
        Comprobar(m.Yo.Apuntado == "rack_red", $"Puedo usar el rack de red (apunta: '{m.Yo.Apuntado}')");

        // Marco recorre su agenda: banco → impresora de soporte → conversa con Julio → café en Análisis de datos
        m.Yo.Teletransportar(Oficina.Lugares["pasillo"].Pos + new Vector3(5, 0, 0), new Vector2(0, 9.5f), 0);
        var marco = m.Vidas["marco"];
        marco.Rapido = true;
        marco.Activa = true;
        marco.SalirYa();
        await Esperar(() => marco.Caminando, m, 200);
        await Cuadros(20);
        Comprobar(m.Personas["marco"].EstadoAnimacion == "caminar", $"Marco camina con la animación de caminar ({m.Personas["marco"].EstadoAnimacion})");
        await Esperar(() => marco.Llegadas >= 3, m, 6000);
        Comprobar(marco.Llegadas >= 3 && marco.Conversaciones >= 1, $"Marco va al centro de redes y conversa con Julio (llegadas {marco.Llegadas}, charlas {marco.Conversaciones})");
        await Esperar(() => marco.Llegadas >= 4, m, 8000);
        var cafe = marco.Agenda[3].Lugar;
        var pm = m.Personas["marco"].GlobalPosition;
        Comprobar(marco.Llegadas >= 4 && new Vector2(pm.X - cafe.X, pm.Z - cafe.Z).Length() < 0.6f && pm.Z < Oficina.FO,
            $"Marco cruza el pasillo y la puerta hasta la cafetera de Análisis de datos ({pm.X:0.0}, {pm.Z:0.0})");
        marco.Activa = false;
    }

    /// <summary>Fase 7.2-7.4: Patricia presenta la mesa de ayuda, llegan tickets y se resuelven en los tres talleres.</summary>
    async Task ProbarSoporte(Main m)
    {
        GD.Print("Fase 7.2-7.4: mesa de ayuda y talleres");
        Comprobar(!m.Mesa.Activa && m.Oficina.TableroTickets!.Text.Contains("Patricia"), "Antes de hablar con Patricia, el tablero invita a hacerlo");
        var l = Oficina.Lugares["patricia"];
        m.Yo.Teletransportar(l.Pos, l.Mira, -0.15f);
        await Fisica(8);
        await Cuadros(4);
        Input.ActionPress(Entradas.Usar);
        m.Yo._UnhandledInput(new InputEventAction { Action = Entradas.Usar, Pressed = true });
        Input.ActionRelease(Entradas.Usar);
        await Cuadros(20);
        Comprobar(m.Dialogo.Abierto, "Patricia presenta la mesa de ayuda");
        await CerrarDialogos(m);
        var s = MesaAyuda.Datos;
        var t1 = m.Mesa.TicketEn("impresora_soporte");
        Comprobar(m.Mesa.Activa && t1 is not null && t1.Fallas.SequenceEqual(new[] { "imp_sin_papel" }), $"Llega el primer ticket: la impresora de soporte sin papel ({t1?.Id})");
        Comprobar(m.GuiaTicket == "impresora_soporte", "La flecha guía hasta la impresora del ticket");
        Comprobar(m.Oficina.TableroTickets!.Text.Contains(t1?.Id ?? "?"), "El tablero de la oficina muestra el ticket");
        m.Pc.HD.Pintar();

        // taller de la impresora: se usa de verdad, haciendo clic en las piezas dibujadas
        l = Oficina.Lugares["impresora_soporte"];
        m.Yo.Teletransportar(l.Pos, l.Mira, -0.55f);
        await Fisica(8);
        await Cuadros(4);
        Comprobar(m.Yo.Apuntado == "impresora_soporte", $"Puedo usar la impresora de soporte (apunta: '{m.Yo.Apuntado}')");
        Input.ActionPress(Entradas.Usar);
        m.Yo._UnhandledInput(new InputEventAction { Action = Entradas.Usar, Pressed = true });
        Input.ActionRelease(Entradas.Usar);
        await Cuadros(6);
        Comprobar(m.Ahora == Main.Modo.Taller && m.Taller.Vista is UI.VistaImpresora, "Al usar la impresora se abre su taller");
        Comprobar(m.GuiaTicket is null, "Al llegar al equipo se apaga la flecha");
        Comprobar(m.Taller.GuiaVisible, "La primera vez, el taller muestra la guía paso a paso");
        await Captura("16_taller_impresora");
        if (m.Taller.Vista is null) m.AbrirTaller(t1!);
        await Cuadros(3);
        var v = m.Taller.Vista!;
        Comprobar(v.UsarZona("Bandeja de papel"), "Se saca la bandeja de papel haciendo clic");
        await Cuadros(3);
        Comprobar(v.UsarZona("Bandeja de papel (abierta)", 0), "Se carga papel");
        await Cuadros(3);
        v.UsarZona("Bandeja de papel (abierta)", 1);
        await Cuadros(3);
        await Captura("17_impresora_reparada");
        m.Taller.CerrarTicket();
        Comprobar(t1!.Cerrado && s.Xp.GetValueOrDefault("impresoras") > 0, $"El ticket se cierra porque la impresora funciona (+{t1.GanadoXp} XP)");
        m.Taller.Cerrar();
        await Cuadros(4);
        Comprobar(m.Ahora == Main.Modo.Oficina, "Desde el taller se vuelve a la oficina");

        // taller de red: el cable del proveedor está en un puerto LAN
        var t2 = Jornada.NuevoTicket(s, MesaAyuda.Motor, new OpcionesTicket { Fallas = new() { "red_wan_puerto" }, Lugar = "rack_red" });
        Comprobar(t2 is not null, "Se genera un ticket de red");
        m.AbrirTaller(t2!);
        await Cuadros(4);
        v = m.Taller.Vista!;
        Comprobar(v is UI.VistaRed, "Se abre el taller del rack de red");
        await Captura("18_taller_red");
        Comprobar(!MesaAyuda.Motor.Verificar(t2!).Funciona, "Antes de tocar nada, la red falla");
        Comprobar(v.Arrastrar("Conector del cable del proveedor (arrástralo a un puerto)", "wan"), "Se arrastra el cable del proveedor al puerto WAN");
        await Cuadros(3);
        Comprobar(MesaAyuda.Motor.Verificar(t2!).Funciona, "Con el cable en WAN, la PC vuelve a tener internet");
        m.Taller.CerrarTicket();
        Comprobar(t2!.Cerrado, "El ticket de red se cierra");
        m.Taller.Cerrar();
        await Cuadros(3);

        // taller de la computadora: una memoria floja (con desenchufe, tapa y POST)
        var t3 = Jornada.NuevoTicket(s, MesaAyuda.Motor, new OpcionesTicket { Fallas = new() { "pc_ram_mitad" }, Lugar = "banco_pc" });
        m.AbrirTaller(t3!);
        await Cuadros(4);
        v = m.Taller.Vista!;
        Comprobar(v is UI.VistaPc, "Se abre el taller del banco de pruebas");
        foreach (var (zona, op) in new[] { ("Botón de encendido", 0), ("Cable de corriente", 0), ("Tapa lateral", 0), ("Memoria del slot 2", 0), ("Tapa lateral (quitada)", 0), ("Cable de corriente (suelto)", 0), ("Botón de encendido", 0) })
        {
            Comprobar(v.UsarZona(zona, op), $"Computadora: «{zona}»");
            await Cuadros(3);
            if (zona == "Memoria del slot 2") await Captura("19_taller_pc");
        }
        Comprobar(MesaAyuda.Motor.Verificar(t3!).Funciona && t3!.Historial.All(h => h.Tipo != "advertencia"), "La memoria quedó bien puesta, sin trabajar con la corriente puesta");
        m.Taller.CerrarTicket();
        Comprobar(t3!.Cerrado, "El ticket de la computadora se cierra");
        m.Taller.Cerrar();
        await Cuadros(3);

        // la jornada avanza y llegan tickets solos (reloj acelerado)
        var antes = s.Tickets.Count;
        var escala = m.Mesa.Escala;
        m.Mesa.Escala = 90;
        await Esperar(() => s.Tickets.Count > antes, m, 900);
        m.Mesa.Escala = escala;
        Comprobar(s.Tickets.Count > antes, $"Durante la jornada llegan tickets nuevos ({s.Tickets.Count - antes} nuevos, son las {Jornada.Hora(s.Minuto)})");
        Juego.I.Guardar();
        var e2 = Core.Estado.DesdeJson(Juego.LeerTexto("user://prueba-partida.json"));
        Comprobar(e2.Soporte is { VioIntro: true } && e2.Soporte.Tickets.Count == s.Tickets.Count, "Los tickets se guardan en la partida");
    }

    async Task Usar(Main m)
    {
        Input.ActionPress(Entradas.Usar);
        m.Yo._UnhandledInput(new InputEventAction { Action = Entradas.Usar, Pressed = true });
        Input.ActionRelease(Entradas.Usar);
        await Cuadros(4);
    }

    async Task Apuntar(Main m, string k, float pitch)
    {
        var l = Oficina.Lugares[k];
        m.Yo.Teletransportar(l.Pos, l.Mira, pitch);
        await Fisica(8);
        await Cuadros(4);
    }

    /// <summary>Fase 7: el piso 4 (desarrollo, ciberseguridad, gerencia y reuniones) y el ascensor.</summary>
    async Task ProbarPiso4(Main m)
    {
        GD.Print("Fase 7: piso 4 y ascensor");
        await Apuntar(m, "ascensor", -0.1f);
        Comprobar(m.Yo.Apuntado == "ascensor", $"Se puede llamar al ascensor desde el pasillo (apunta: '{m.Yo.Apuntado}')");
        Comprobar(!m.Oficina.Piso4.Visible, "En el piso 3 no se dibuja el piso 4");
        await Usar(m);
        await Esperar(() => Oficina.EnPiso4(m.Yo.GlobalPosition), m, 400);
        await Cuadros(10);
        Comprobar(Oficina.EnPiso4(m.Yo.GlobalPosition) && m.Oficina.Piso4.Visible, $"El ascensor sube al piso 4 (y={m.Yo.GlobalPosition.Y:0.0})");
        await Fisica(30);
        Comprobar(Oficina.EnPiso4(m.Yo.GlobalPosition), "En el piso 4 se está de pie sobre el piso (no se cae)");
        var mapa = m.Oficina.GetWorld3D().NavigationMap;
        var desde = Oficina.Lugares["ascensor4"].Pos;
        foreach (var k in new[] { "desarrollo", "ciberseguridad", "gerencia", "reuniones", "valeria", "andres", "elena" })
        {
            var meta = Oficina.Lugares[k].Pos;
            var ruta = NavigationServer3D.MapGetPath(mapa, desde, meta, true);
            var fin = ruta.Length > 0 ? ruta[^1] : desde;
            Comprobar(ruta.Length > 1 && new Vector2(fin.X - meta.X, fin.Z - meta.Z).Length() < 0.5f && Mathf.Abs(fin.Y - meta.Y) < 0.5f, $"Piso 4: hay camino desde el ascensor hasta {k}");
        }
        foreach (var (k, pitch) in new[] { ("valeria", -0.3f), ("andres", -0.3f), ("elena", -0.25f) })
        {
            await Apuntar(m, k, pitch);
            Comprobar(m.Yo.Apuntado == k, $"Piso 4: puedo hablar con {k} (apunta: '{m.Yo.Apuntado}')");
        }
        await Apuntar(m, "desarrollo", -0.05f);
        await Captura("20_desarrollo");
        await Apuntar(m, "ciberseguridad", 0.05f);
        await Captura("21_ciberseguridad");
        await Apuntar(m, "gerencia", -0.1f);
        await Captura("22_gerencia");
        await Apuntar(m, "reuniones", -0.1f);
        await Captura("23_reuniones");
        await Apuntar(m, "ascensor4", -0.1f);
        Comprobar(m.Yo.Apuntado == "ascensor4", $"En el piso 4 está el ascensor para bajar (apunta: '{m.Yo.Apuntado}')");
        await Usar(m);
        await Esperar(() => !Oficina.EnPiso4(m.Yo.GlobalPosition), m, 400);
        await Cuadros(6);
        Comprobar(!Oficina.EnPiso4(m.Yo.GlobalPosition) && !m.Oficina.Piso4.Visible, "El ascensor baja al piso 3 y el piso 4 deja de dibujarse");
    }

    /// <summary>Fase 7: el trabajo de cada departamento del piso 4 (SOC, Desarrollo, reunión diaria y gerencia).</summary>
    async Task ProbarDepartamentos(Main m)
    {
        GD.Print("Fase 7: departamentos del piso 4");
        if (!m.Mesa.Activa) m.Mesa.Empezar();
        var s = MesaAyuda.Datos;
        var motor = MesaAyuda.Motor;

        // Ciberseguridad: Andrés abre el área y llega un phishing
        await Apuntar(m, "andres", -0.3f);
        Comprobar(m.Yo.Apuntado == "andres", $"Puedo hablar con Andrés (apunta: '{m.Yo.Apuntado}')");
        await Usar(m);
        await Cuadros(10);
        Comprobar(m.Dialogo.Abierto, "Andrés presenta el SOC");
        await CerrarDialogos(m);
        var t1 = m.Mesa.TicketEn("soc_consola");
        Comprobar(s.Areas.Contains("seguridad") && t1 is not null && t1.Fallas.SequenceEqual(new[] { "seg_phishing" }), $"Andrés pasa el primer caso de seguridad ({t1?.Id})");
        Comprobar(m.GuiaTicket == "soc_consola", "La flecha lleva a la consola del SOC");
        await Apuntar(m, "soc_consola", -0.45f);
        Comprobar(m.Yo.Apuntado == "soc_consola", $"Puedo usar la consola del SOC (apunta: '{m.Yo.Apuntado}')");
        await Usar(m);
        await Cuadros(4);
        Comprobar(m.Ahora == Main.Modo.Taller && m.Taller.Vista is UI.VistaSeguridad, "Se abre la consola del SOC");
        Comprobar(m.Taller.GuiaVisible, "La primera vez sale la guía de seguridad");
        m.Taller.MostrarGuia(false);
        await Cuadros(3);
        await Captura("24_soc_phishing");
        var v = m.Taller.Vista!;
        Comprobar(v.UsarZona("Correo sospechoso", 1), "Se leen las cabeceras del correo");
        Comprobar(t1!.Historial.Any(h => h.Texto.Contains("Cabeceras")), "Las cabeceras quedan en la bitácora");
        Comprobar(v.UsarZona("Correo sospechoso", 3), "Se reporta el correo como phishing");
        await Cuadros(2);
        m.Taller.Hacer("seg_bloquear_dominio", new() { ["dominio"] = t1.Dispositivo["correo.dominio"] });
        await Cuadros(2);
        Comprobar(motor.Verificar(t1).Funciona, "Con el correo en cuarentena y el dominio bloqueado, el caso queda resuelto");
        m.Taller.CerrarTicket();
        Comprobar(t1.Cerrado && s.Xp.GetValueOrDefault("seguridad") > 0, $"Se cierra el caso de phishing (+{t1.GanadoXp} XP de ciberseguridad)");
        m.Taller.Cerrar();
        await Cuadros(3);

        // fuerza bruta: desbloquear sin cortar el ataque no alcanza
        var t2 = Jornada.NuevoTicket(s, motor, new OpcionesTicket { Fallas = new() { "seg_fuerza_bruta" }, Lugar = "soc_consola" })!;
        m.AbrirTaller(t2);
        await Cuadros(4);
        v = m.Taller.Vista!;
        var cuenta = $"Cuenta de {t2.Dispositivo["usr.nombre"]}";
        Comprobar(v.UsarZona(cuenta, 0), "Se revisa el registro de inicios de sesión");
        v.UsarZona(cuenta, 1);
        Comprobar(t2.Dispositivo["usr.cuenta"] == "bloqueada", "Si desbloqueo sin cortar el ataque, la cuenta se vuelve a bloquear");
        m.Taller.Hacer("seg_bloquear_ip", new() { ["ip"] = t2.Dispositivo["ataque.ip"] });
        await Cuadros(2);
        v.UsarZona(cuenta, 1);
        await Cuadros(2);
        v.UsarZona(cuenta, 4);
        await Cuadros(3);
        await Captura("25_soc_fuerza_bruta");
        Comprobar(motor.Verificar(t2).Funciona, "Bloqueando la IP, desbloqueando y activando la doble verificación se resuelve la fuerza bruta");
        m.Taller.CerrarTicket();
        m.Taller.Cerrar();
        await Cuadros(3);

        // Desarrollo: Valeria abre el área y el script se cae
        await Apuntar(m, "valeria", -0.3f);
        await Usar(m);
        await Cuadros(10);
        Comprobar(m.Dialogo.Abierto, "Valeria presenta Desarrollo");
        await CerrarDialogos(m);
        var t3 = m.Mesa.TicketEn("dev_puesto");
        Comprobar(s.Areas.Contains("desarrollo") && t3 is not null && t3.Fallas.SequenceEqual(new[] { "cod_import" }), $"Valeria pasa el primer caso de código ({t3?.Id})");
        await Apuntar(m, "dev_puesto", -0.45f);
        Comprobar(m.Yo.Apuntado == "dev_puesto", $"Puedo sentarme en el puesto de desarrollo (apunta: '{m.Yo.Apuntado}')");
        await Usar(m);
        await Cuadros(4);
        Comprobar(m.Ahora == Main.Modo.Taller && m.Taller.Vista is UI.VistaCodigo, "Se abre el editor de código");
        m.Taller.MostrarGuia(false);
        v = m.Taller.Vista!;
        await Cuadros(3);
        Comprobar(v.UsarZona("Ejecutar el script"), "Se ejecuta el script");
        Comprobar(t3!.Historial.Any(h => h.Texto.Contains("NameError")), "Al ejecutarlo se ve el NameError en la bitácora");
        await Cuadros(3);
        await Captura("26_codigo_error");
        Comprobar(v.UsarZona("Línea 2 (clic para reescribirla)", 0), "Se reescribe la línea 2 desde el editor");
        await Cuadros(2);
        Comprobar(v.UsarZona("Correr las pruebas"), "Se corren las pruebas");
        await Cuadros(3);
        await Captura("27_codigo_pruebas");
        Comprobar(motor.Verificar(t3).Funciona, "Con «import pandas as pd» el script vuelve a funcionar");
        m.Taller.CerrarTicket();
        Comprobar(t3.Cerrado && s.Xp.GetValueOrDefault("desarrollo") > 0, $"Se cierra el caso de código (+{t3.GanadoXp} XP de desarrollo)");
        m.Taller.Cerrar();
        await Cuadros(3);

        // reunión diaria (al día siguiente, a primera hora)
        s.Dia = Math.Max(2, s.Dia);
        s.Minuto = 10;
        s.ReunionDia = 0;
        m.ActualizarObjetivo();
        await Cuadros(2);
        Comprobar(m.Hud.ObjetivoTexto.Contains("reunión diaria"), $"A primera hora el objetivo invita a la reunión diaria ({m.Hud.ObjetivoTexto})");
        var puntos = s.Puntos;
        await Apuntar(m, "reunion", -0.1f);
        Comprobar(m.Yo.Apuntado == "reunion", $"Puedo usar la pantalla de la sala (apunta: '{m.Yo.Apuntado}')");
        await Usar(m);
        await Cuadros(10);
        Comprobar(m.Dialogo.Abierto, "Empieza la reunión diaria");
        await CerrarDialogos(m);
        Comprobar(s.ReunionDia == s.Dia && s.Puntos == puntos + 5, "La reunión queda hecha y da 5 puntos");

        // ascenso con la gerente
        s.Xp["seguridad"] = s.Xp.GetValueOrDefault("seguridad") + 200;
        Comprobar(s.NivelGeneral > s.NivelFelicitado, $"Con más experiencia sube el nivel ({s.Cargo})");
        await Apuntar(m, "elena", -0.25f);
        await Usar(m);
        await Cuadros(10);
        Comprobar(m.Dialogo.Abierto, "Elena llama para el ascenso");
        await CerrarDialogos(m);
        Comprobar(s.NivelFelicitado == s.NivelGeneral, "El ascenso queda registrado");
        await Apuntar(m, "indicadores", -0.05f);
        Comprobar(m.Oficina.IndicadoresGerencia.Text.Contains("Tickets resueltos"), "La pantalla de gerencia muestra los indicadores reales");
        await Captura("28_gerencia_indicadores");

        Juego.I.Guardar();
        var e2 = Core.Estado.DesdeJson(Juego.LeerTexto("user://prueba-partida.json"));
        Comprobar(e2.Soporte!.Areas.Contains("seguridad") && e2.Soporte.Areas.Contains("desarrollo") && e2.Soporte.ReunionDia == s.ReunionDia, "Las áreas abiertas y la reunión se guardan en la partida");
        await Apuntar(m, "ascensor", -0.1f);   // de vuelta al piso 3
        await Cuadros(4);
    }

    /// <summary>Fase 7: recepción y almacén de equipos, al fondo del pasillo del piso 3.</summary>
    async Task ProbarAlas(Main m)
    {
        GD.Print("Fase 7: recepción y almacén de equipos");
        var mapa = m.Oficina.GetWorld3D().NavigationMap;
        var desde = Oficina.Lugares["pasillo"].Pos;
        foreach (var k in new[] { "recepcion", "milagros", "almacen_equipos", "inventario" })
        {
            var meta = Oficina.Lugares[k].Pos;
            var ruta = NavigationServer3D.MapGetPath(mapa, desde, meta, true);
            var fin = ruta.Length > 0 ? ruta[^1] : desde;
            Comprobar(ruta.Length > 1 && new Vector2(fin.X - meta.X, fin.Z - meta.Z).Length() < 0.5f, $"Hay camino desde el pasillo hasta {k}");
        }
        // se entra caminando a la recepción por el vano de la puerta
        m.Yo.Teletransportar(new Vector3(-Oficina.AN + 1.2f, 0, Oficina.PuertaAlaZ), new Vector2(-Oficina.AN - 3, Oficina.PuertaAlaZ));
        Input.ActionPress(Entradas.Adelante);
        await Fisica(90);
        Input.ActionRelease(Entradas.Adelante);
        Comprobar(m.Yo.GlobalPosition.X < -Oficina.AN - 0.5f, $"Se entra caminando a la recepción (x={m.Yo.GlobalPosition.X:0.0})");
        foreach (var (k, pitch) in new[] { ("milagros", -0.3f), ("visitas", -0.6f), ("inventario", -0.55f) })
        {
            await Apuntar(m, k, pitch);
            Comprobar(m.Yo.Apuntado == k, $"Puedo usar {k} (apunta: '{m.Yo.Apuntado}')");
            if (k == "milagros")
            {
                await Usar(m);
                await Cuadros(8);
                Comprobar(m.Dialogo.Abierto, "Milagros habla de los pedidos");
                await CerrarDialogos(m);
            }
        }
        await Apuntar(m, "recepcion", -0.05f);
        await Captura("29_recepcion");
        await Apuntar(m, "almacen_equipos", -0.05f);
        await Captura("30_almacen_equipos");
    }

    /// <summary>Fase 7: el servidor Linux del centro de redes (Julio abre el área; se usa la terminal).</summary>
    async Task ProbarServidor(Main m)
    {
        GD.Print("Fase 7: servidor Linux");
        if (!m.Mesa.Activa) m.Mesa.Empezar();
        var s = MesaAyuda.Datos;
        var motor = MesaAyuda.Motor;
        await Apuntar(m, "julio", -0.3f);
        Comprobar(m.Yo.Apuntado == "julio", $"Puedo hablar con Julio (apunta: '{m.Yo.Apuntado}')");
        await Usar(m);
        await Cuadros(10);
        Comprobar(m.Dialogo.Abierto, "Julio presenta el servidor Linux");
        await CerrarDialogos(m);
        var t1 = m.Mesa.TicketEn("servidor_linux");
        Comprobar(s.Areas.Contains("servidores") && t1 is not null && t1.Fallas.SequenceEqual(new[] { "srv_samba_detenido" }), $"Julio pasa el primer caso de servidores ({t1?.Id})");
        await Apuntar(m, "servidor_linux", -0.25f);
        Comprobar(m.Yo.Apuntado == "servidor_linux", $"Puedo conectarme al servidor (apunta: '{m.Yo.Apuntado}')");
        await Usar(m);
        await Cuadros(4);
        Comprobar(m.Ahora == Main.Modo.Taller && m.Taller.Vista is UI.VistaServidor, "Se abre la terminal del servidor");
        m.Taller.MostrarGuia(false);
        var v = (UI.VistaServidor)m.Taller.Vista!;
        v.Comando("systemctl --failed");
        v.Comando("sudo systemctl status smbd");
        Comprobar(t1!.Historial.Any(h => h.Texto.Contains("systemctl --failed")), "Los comandos quedan en la bitácora");
        await Cuadros(3);
        await Captura("31_servidor_diagnostico");
        Comprobar(v.UsarZona("Servicio smbd.service", 2), "Se inicia smbd con clic");
        await Cuadros(2);
        Comprobar(motor.Verificar(t1).Funciona, "Con smbd iniciado, la carpeta compartida vuelve");
        m.Taller.CerrarTicket();
        Comprobar(t1.Cerrado && s.Xp.GetValueOrDefault("servidores") > 0, $"Se cierra el caso del servidor (+{t1.GanadoXp} XP de servidores)");
        m.Taller.Cerrar();
        await Cuadros(3);

        // disco lleno: reiniciar sin liberar espacio no sirve
        var t2 = Jornada.NuevoTicket(s, motor, new OpcionesTicket { Fallas = new() { "srv_disco_lleno" }, Lugar = "servidor_linux" })!;
        m.AbrirTaller(t2);
        await Cuadros(4);
        v = (UI.VistaServidor)m.Taller.Vista!;
        v.Comando("systemctl restart postgresql");
        Comprobar(t2.Dispositivo["svc.postgresql"] == "fallido", "Sin espacio en disco, PostgreSQL no arranca");
        foreach (var c in new[] { "df -h", "du -sh /var/log/*", "find /var/log/reportes-api -mtime +7 -delete", "systemctl enable --now logrotate.timer", "systemctl start postgresql", "systemctl restart reportes-api" }) v.Comando(c);
        await Cuadros(3);
        await Captura("32_servidor_reparado");
        Comprobar(motor.Verificar(t2).Funciona, "Liberando espacio, activando logrotate y levantando los servicios se resuelve el disco lleno");
        m.Taller.CerrarTicket();
        m.Taller.Cerrar();
        await Cuadros(3);
    }

    /// <summary>Fase 7: asistencia remota al sistema operativo de las PC (Patricia abre el área tras el primer ticket cerrado).</summary>
    async Task ProbarHabilidades(Main m)
    {
        GD.Print("Fase 8: árbol de habilidades");
        if (!m.Mesa.Activa) m.Mesa.Empezar();
        var e = Juego.I.E;
        var s = MesaAyuda.Datos;
        var antes = e.Hab.Avisados;
        // niveles de soporte suficientes para las habilidades que piden especialidad
        foreach (var k in new[] { "hardware", "servidores", "seguridad" }) s.Xp[k] = System.Math.Max(s.Xp.GetValueOrDefault(k), DatosSoporte.Niveles[2].xp);
        e.Est(1).Hecho = true;
        Juego.I.Guardar();
        await Cuadros(2);
        var ganados = Core.Habilidades.Ganados(e, Juego.I.Casos);
        Comprobar(ganados >= 7 && e.Hab.Avisados == ganados && ganados > antes, $"Al subir de nivel se avisan los puntos de habilidad ({antes} → {ganados})");

        m.Pc.Mostrar(1);
        await Cuadros(3);
        m.Pc.AbrirApp("carrera");
        await Cuadros(3);
        var c = m.Pc.Carrera;
        Comprobar(c.FindChild("hab_ojo_datos", true, false) is not null && c.FindChild("hab_paso_ligero", true, false) is not null, "«Mi carrera» muestra el árbol con sus cuatro ramas");
        Comprobar(!c.Mejorar("autocompletar"), "No se puede aprender una habilidad sin la anterior");
        foreach (var id in new[] { "ojo_datos", "autocompletar", "fragmentos", "primer_vistazo", "priorizar", "paso_ligero" })
            Comprobar(c.Mejorar(id), $"Se aprende «{Juego.I.Arbol.Def(id)!.Nombre}»");
        m.Pc.AbrirApp("datos");
        await Cuadros(3);
        Comprobar(m.Pc.VePerfilDeColumnas, "Con «Ojo para los datos» el visor muestra el resumen de cada columna");
        Comprobar(m.Pc.EditorSugiere && m.Pc.VeFragmentos, "Con «Autocompletar» y «Mis fragmentos» el editor sugiere y guarda código");
        Comprobar(m.Pc.GuardarFragmento("df = pd.read_csv('ventas.csv')\nprint(df.head())") == "df = pd.read_csv('ventas.csv')", "Se guarda un fragmento con el nombre de su primera línea");
        await Captura("fase8_mi_carrera_datos");
        m.Pc.AbrirApp("carrera");
        await Cuadros(3);
        await Captura("fase8_mi_carrera");
        m.Pc.EmitSignal(UI.Escritorio.SignalName.VolverOficina);
        for (var i = 0; i < 200 && m.Ahora != Main.Modo.Oficina && m.Ahora != Main.Modo.Conversando; i++) await Cuadros(1);
        while (m.Dialogo.Abierto) { m.Dialogo.Avanzar(); m.Dialogo.Avanzar(); await Cuadros(2); }
        foreach (var x in s.Abiertos.ToList()) { x.Cerrado = true; x.Estado = EstadoTicket.Resuelto; }

        // «Primer vistazo» en el taller
        var t = Jornada.NuevoTicket(s, MesaAyuda.Motor, new OpcionesTicket { Fallas = new() { "pc_ram_mitad" }, Lugar = "banco_pc" });
        Comprobar(t is not null, "Se genera un ticket para probar «Primer vistazo»");
        if (t is not null)
        {
            m.AbrirTaller(t);
            await Cuadros(3);
            Comprobar(m.Taller.MensajeActual.Contains("Primer vistazo"), "Con «Primer vistazo» el taller dice por dónde empezar");
            m.Taller.Cerrar();
            await Cuadros(3);
        }

        // «Paso ligero»: caminar más rápido
        m.Yo.Teletransportar(new Vector3(0, 0, 4.5f), new Vector2(-4, 4.5f));
        Input.ActionPress(Entradas.Adelante);
        await Fisica(60);
        var vel = m.Yo.Velocity.Length();
        Input.ActionRelease(Entradas.Adelante);
        Comprobar(vel > m.Yo.VelCaminar * 1.05f, $"Con «Paso ligero» se camina más rápido ({vel:0.00} m/s; normal {m.Yo.VelCaminar:0.00})");

        // reiniciar es gratis y devuelve todo
        var gastados = Core.Habilidades.Gastados(e);
        Comprobar(Core.Habilidades.Reiniciar(e) == gastados && Core.Habilidades.Disponibles(e, Juego.I.Casos) == ganados, "Reiniciar el árbol devuelve todos los puntos");
        Juego.I.Guardar();
        await Fisica(10);
    }

    async Task ProbarSO(Main m)
    {
        GD.Print("Fase 7: sistema operativo (asistencia remota)");
        if (!m.Mesa.Activa) m.Mesa.Empezar();
        var s = MesaAyuda.Datos;
        var motor = MesaAyuda.Motor;
        foreach (var t in s.Abiertos.ToList()) { t.Cerrado = true; t.Estado = EstadoTicket.Resuelto; }
        Comprobar(s.Tickets.Any(t => t.Cerrado) && !s.Areas.Contains("so"), "Con un ticket cerrado, Patricia tiene algo nuevo");
        await Apuntar(m, "patricia", -0.3f);
        Comprobar(m.Yo.Apuntado == "patricia", $"Puedo hablar con Patricia (apunta: '{m.Yo.Apuntado}')");
        await Usar(m);
        await Cuadros(10);
        Comprobar(m.Dialogo.Abierto, "Patricia presenta la asistencia remota");
        await CerrarDialogos(m);
        var t1 = m.Mesa.TicketEn("puesto_remoto");
        Comprobar(s.Areas.Contains("so") && t1 is not null && t1.Fallas.SequenceEqual(new[] { "so_disco_lleno" }), $"Patricia pasa el primer caso de asistencia remota ({t1?.Id})");
        await Apuntar(m, "puesto_remoto", -0.3f);
        Comprobar(m.Yo.Apuntado == "puesto_remoto", $"Puedo sentarme en el puesto remoto (apunta: '{m.Yo.Apuntado}')");
        await Captura("33_puesto_remoto");
        await Usar(m);
        await Cuadros(4);
        Comprobar(m.Ahora == Main.Modo.Taller && m.Taller.Vista is UI.VistaSO, "Se abre el escritorio remoto");
        await Cuadros(2);
        await Captura("33b_so_guia");
        m.Taller.MostrarGuia(false);
        var v = (UI.VistaSO)m.Taller.Vista!;
        Comprobar(v.UsarZona("Este equipo"), "Se mira el almacenamiento desde el escritorio");
        Comprobar(t1!.Historial.Any(h => h.Texto.Contains("Almacenamiento")), "Mirar el disco queda en la bitácora");
        await Cuadros(2);
        await Captura("34_so_disco_lleno");
        Comprobar(v.UsarZona("Almacenamiento"), "Se libera espacio con clic");
        await Cuadros(2);
        Comprobar(motor.Verificar(t1).Funciona, "Con espacio libre, la persona puede guardar");
        m.Taller.CerrarTicket();
        Comprobar(t1.Cerrado && s.Xp.GetValueOrDefault("sistemas") > 0, $"Se cierra el caso remoto (+{t1.GanadoXp} XP de sistemas)");
        m.Taller.Cerrar();
        await Cuadros(3);

        // actualizaciones trabadas + perfil temporal: la caché no se borra con el servicio corriendo
        var t2 = Jornada.NuevoTicket(s, motor, new OpcionesTicket { Fallas = new() { "so_actualizacion_atascada", "so_perfil_temporal" }, Lugar = "puesto_remoto" })!;
        m.AbrirTaller(t2);
        await Cuadros(4);
        v = (UI.VistaSO)m.Taller.Vista!;
        await Captura("35_so_perfil_temporal");
        await Cuadros(1);
        Comprobar(!v.UsarZona("Actualizaciones", 2) || t2.Dispositivo["so.actualizacion"] == "atascada", "Con el servicio corriendo, la caché no se borra");
        v.UsarZona("Actualizaciones", 1);   // detener
        await Cuadros(1);
        v.UsarZona("Actualizaciones", 2);   // borrar caché
        await Cuadros(1);
        v.UsarZona("Actualizaciones", 1);   // iniciar
        await Cuadros(1);
        v.UsarZona("Actualizaciones", 0);   // buscar
        await Cuadros(1);
        v.UsarZona("Cuenta y perfil", 0);   // reparar perfil
        await Cuadros(1);
        m.Taller.Hacer("so_reiniciar");
        await Cuadros(3);
        await Captura("36_so_reparado");
        Comprobar(motor.Verificar(t2).Funciona, "Servicio, caché, búsqueda, perfil y reinicio resuelven las dos fallas: " + string.Join(" | ", motor.Verificar(t2).Problemas));
        m.Taller.CerrarTicket();
        m.Taller.Cerrar();
        await Cuadros(3);
    }
}
