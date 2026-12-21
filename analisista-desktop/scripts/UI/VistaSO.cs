using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Analisista.Core.Soporte;
using Godot;

namespace Analisista.UI;

/// <summary>
/// Asistencia remota a la PC de un empleado (sistema operativo genérico, sin marca): a la izquierda su escritorio
/// tal como lo ve la persona; a la derecha el panel de sistema (almacenamiento, programas de inicio,
/// actualizaciones, cuenta y pantalla). Todo se maneja con clic; el visor de eventos está en «Herramientas».
/// </summary>
public partial class VistaSO : VistaEquipo
{
    static readonly Color Fondo = new("#1b2633"), Panel = new("#f4f6f9"), Borde = new("#c9d2dc"), Oscuro = new("#1f2a36"), Suave = new("#5d6b7a");
    static readonly Color Rojo = new("#d64545"), Ambar = new("#d98a1c"), Verde = new("#2f9e5b"), Azul = new("#2f6fb3");

    protected override void Dibujar()
    {
        var e = E;
        var inv = CultureInfo.InvariantCulture;
        Caja(new Rect2(Vector2.Zero, Lienzo), Fondo);
        Texto(new Vector2(20, 26), $"Asistencia remota · {e["pc.nombre"]} · {T.Solicitante}", 16, Colors.White, Tema.Bold);
        Led(new Vector2(985, 20), "verde", 5);

        // ---------- escritorio de la persona ----------
        var esc = new Rect2(20, 40, 560, 565);
        var generico = e.Es("so.video", "generico");
        var temporal = e.Es("so.perfil", "temporal") || e.Es("so.perfil", "reparado");
        Caja(esc, temporal ? new Color("#3a6ea5") : new Color("#2d6a6a"), new Color("#0d1319"), 3);
        if (!temporal)
        {
            // fondo de pantalla: unas colinas
            var piso = esc.End.Y - 40;
            DrawColoredPolygon(new[] { new Vector2(esc.Position.X, piso), new Vector2(esc.Position.X, piso - 120), new Vector2(esc.Position.X + 160, piso - 190), new Vector2(esc.Position.X + 340, piso - 110), new Vector2(esc.End.X, piso - 170), new Vector2(esc.End.X, piso) }, new Color("#3f8a7a"));
            DrawColoredPolygon(new[] { new Vector2(esc.Position.X, piso), new Vector2(esc.Position.X, piso - 50), new Vector2(esc.Position.X + 260, piso - 95), new Vector2(esc.End.X, piso - 40), new Vector2(esc.End.X, piso) }, new Color("#357566"));
        }
        var tam = generico ? 1.6f : 1f;
        var iconos = new List<(string nombre, Color c, System.Action? usar)>
        {
            ("Este equipo", new Color("#8fb3d9"), () => Taller.Observar("Almacenamiento de C:", $"C: tiene {SimSO.Libre(e).ToString("0.#", inv)} GB libres de 237 GB (temporales y papelera: {e["so.temp"]} GB).", SimSO.Libre(e) < 5)),
            ("Papelera", new Color("#c7d0d9"), null),
            ("Software", new Color("#7fc48f"), () => Taller.Hacer("so_instalar_pdf")),
        };
        if (!temporal) { iconos.Add(("Ventas 2025", new Color("#5fae6e"), null)); iconos.Add(("Informes", new Color("#e0c068"), null)); iconos.Add(("Fotos equipo", new Color("#e0c068"), null)); }
        for (var i = 0; i < iconos.Count; i++)
        {
            var (nombre, c, usar) = iconos[i];
            var paso = 78 * tam;
            var r = new Rect2(esc.Position + new Vector2(10 + (i / 5) * 104 * tam, 14 + (i % 5) * paso), new Vector2(96, 66) * tam);
            if (r.End.Y > esc.End.Y - 50) continue;
            DrawRect(new Rect2(r.Position + new Vector2(30, 6) * tam, new Vector2(36, 32) * tam), c);
            Texto(r.Position + new Vector2(0, 56 * tam), nombre, (int)(12 * tam), generico ? new Color(1, 1, 1, 0.75f) : Colors.White, null, HorizontalAlignment.Center, 96 * tam);
            if (usar is not null) Agregar(r, nombre, ("Abrir", usar));
        }
        if (generico) Texto(esc.Position + new Vector2(280, 30), "800 × 600 · borroso", 14, new Color(1, 1, 1, 0.6f));
        if (temporal)
        {
            var aviso = new Rect2(esc.Position + new Vector2(250, 330), new Vector2(295, 120));
            Caja(aviso, Panel, Borde, 1);
            Texto(aviso.Position + new Vector2(12, 24), "Ha iniciado sesión con un perfil temporal", 13, Oscuro, Tema.Bold);
            TextoMultilinea(aviso.Position + new Vector2(12, 46), "No puede acceder a sus archivos y los que cree en este perfil se borrarán al cerrar sesión.", 12, Suave, 270);
        }
        if (e.Es("so.actualizacion", "pendiente"))
        {
            var aviso = new Rect2(esc.Position + new Vector2(250, 360), new Vector2(295, 90));
            Caja(aviso, Panel, Borde, 1);
            Texto(aviso.Position + new Vector2(12, 24), "Reinicio necesario", 13, Oscuro, Tema.Bold);
            TextoMultilinea(aviso.Position + new Vector2(12, 46), "Su dispositivo necesita reiniciarse para terminar de instalar actualizaciones.", 12, Suave, 270);
        }
        if (e.Es("so.app", "colgada"))
        {
            var v = new Rect2(esc.Position + new Vector2(110, 60), new Vector2(420, 250));
            Caja(v, new Color("#e9ecef"), new Color("#9aa5b1"), 1);
            Caja(new Rect2(v.Position, new Vector2(v.Size.X, 26)), new Color("#2f7a4b"));
            Texto(v.Position + new Vector2(10, 18), "ventas_2025.xlsx - Hoja de cálculo (No responde)", 12, Colors.White);
            for (var f = 0; f < 8; f++) for (var c = 0; c < 6; c++)
                DrawRect(new Rect2(v.Position + new Vector2(8 + c * 67, 36 + f * 25), new Vector2(66, 24)), new Color(1, 1, 1, 0.55f), false, 1);
            DrawRect(new Rect2(v.Position + new Vector2(0, 26), v.Size - new Vector2(0, 26)), new Color(1, 1, 1, 0.45f));
            Agregar(v, "Hoja de cálculo (No responde)", ("Esperar a que responda", () => Taller.Observar("Esperar a la hoja de cálculo", "Esperaste un minuto: sigue sin responder.", true)));
        }
        // barra de tareas
        var barra = new Rect2(esc.Position.X, esc.End.Y - 40, esc.Size.X, 40);
        Caja(barra, new Color("#e8edf2"));
        DrawCircle(barra.Position + new Vector2(22, 20), 11, Azul);
        Agregar(new Rect2(barra.Position + new Vector2(60, 4), new Vector2(150, 32)), "Administrador de tareas",
            ("Ver procesos", () => Taller.Observar("Administrador de tareas", e.Es("so.app", "colgada") ? "Hoja de cálculo: No responde (CPU 0 %, 1,9 GB de memoria)." : "Todos los programas responden.", e.Es("so.app", "colgada"))),
            ("Finalizar la hoja de cálculo", () => Taller.Hacer("so_finalizar")));
        Texto(barra.Position + new Vector2(66, 26), "Administrador de tareas", 12, Oscuro);
        var idioma = e.Es("so.teclado", "es") ? "ESP" : "ENG";
        var rIdioma = new Rect2(barra.End - new Vector2(150, 34), new Vector2(46, 28));
        Caja(rIdioma, e.Es("so.teclado", "es") ? new Color("#dfe6ee") : new Color("#ffe1b3"));
        Texto(rIdioma.Position + new Vector2(0, 19), idioma, 12, Oscuro, Tema.Bold, HorizontalAlignment.Center, 46);
        Agregar(rIdioma, $"Idioma del teclado: {idioma}", ("Español (Latinoamérica)", () => Taller.Hacer("so_teclado", P(("valor", "es")))), ("Inglés (EE. UU.)", () => Taller.Hacer("so_teclado", P(("valor", "en")))));
        Texto(barra.End - new Vector2(90, 14), "09:05", 13, Oscuro, null, HorizontalAlignment.Right, 80);

        // ---------- panel del sistema ----------
        var x = 595f;
        // almacenamiento
        var ra = new Rect2(x, 40, 385, 80);
        Marco(ra, "Almacenamiento (C:)");
        var libre = SimSO.Libre(e);
        var usado = Mathf.Clamp(1 - (float)libre / 237f, 0, 1);
        var b = new Rect2(ra.Position + new Vector2(12, 36), new Vector2(360, 14));
        Caja(b, new Color("#dde3ea"));
        DrawRect(new Rect2(b.Position, new Vector2(b.Size.X * usado, b.Size.Y)), libre < 5 ? Rojo : Azul);
        Texto(ra.Position + new Vector2(12, 70), $"{libre.ToString("0.#", inv)} GB libres de 237 GB", 13, libre < 5 ? Rojo : Suave, libre < 5 ? Tema.Bold : null);
        Agregar(ra, "Almacenamiento", ("Liberar espacio (temporales, papelera, caché)", () => Taller.Hacer("so_limpiar")));

        // programas de inicio
        var ri = new Rect2(x, 128, 385, 200);
        Marco(ri, $"Programas de inicio · arranque: {SimSO.Arranque(e)} s");
        for (var i = 0; i < SimSO.Inicio.Length; i++)
        {
            var (clave, nombre, necesario) = SimSO.Inicio[i];
            var on = e.Es("ini." + clave, "si");
            var r = new Rect2(ri.Position + new Vector2(8, 30 + i * 28), new Vector2(369, 26));
            Caja(r, i % 2 == 0 ? new Color("#ffffff") : new Color("#eef2f6"));
            Texto(r.Position + new Vector2(8, 18), necesario ? nombre.Replace(" de la empresa", "") + " (empresa)" : nombre, 12, Oscuro);
            Texto(r.Position + new Vector2(262, 18), on ? "Habilitado" : "Deshabilitado", 12, on ? (necesario ? Verde : Ambar) : (necesario ? Rojo : Suave), Tema.Bold);
            var c = clave;
            Agregar(r, $"Inicio: {nombre}", (on ? "Deshabilitar" : "Habilitar", () => Taller.Hacer("so_inicio", P(("programa", c), ("valor", on ? "no" : "si")))));
        }

        // actualizaciones
        var ru = new Rect2(x, 336, 385, 92);
        Marco(ru, "Actualizaciones del sistema");
        var (txt, col) = e["so.actualizacion"] switch
        {
            "pendiente" => ("Reinicio pendiente para terminar", Ambar),
            "atascada" => ("Descargando… 0 % (sin avance)", Rojo),
            "lista" => ("Caché borrada: busca otra vez", Ambar),
            _ => ("El sistema está al día", Verde),
        };
        Texto(ru.Position + new Vector2(12, 50), txt, 13, col, Tema.Bold);
        var svc = e.Es("so.svc.update", "iniciado");
        Texto(ru.Position + new Vector2(12, 76), "Servicio: " + (svc ? "en ejecución" : "detenido"), 12, svc ? Suave : Rojo);
        Agregar(ru, "Actualizaciones",
            ("Buscar e instalar actualizaciones", () => Taller.Hacer("so_buscar_actualizaciones")),
            (svc ? "Detener el servicio de actualizaciones" : "Iniciar el servicio de actualizaciones", () => Taller.Hacer("so_svc_update", P(("valor", svc ? "detenido" : "iniciado")))),
            ("Borrar la caché de actualizaciones", () => Taller.Hacer("so_borrar_cache")));

        // cuenta y perfil
        var rc = new Rect2(x, 436, 385, 80);
        Marco(rc, "Cuenta y perfil");
        Texto(rc.Position + new Vector2(12, 50), "Perfil: " + (e["so.perfil"] switch { "temporal" => "TEMPORAL", "reparado" => "reparado (falta iniciar sesión otra vez)", _ => "normal" }), 13, e.Es("so.perfil", "ok") ? Suave : Rojo, Tema.Bold);
        Texto(rc.Position + new Vector2(12, 72), "Tipo de cuenta: " + (e.Es("so.admin", "si") ? "Administrador" : "Estándar"), 12, e.Es("so.admin", "si") ? Ambar : Suave);
        Agregar(rc, "Cuenta y perfil",
            ("Reparar el perfil (registro)", () => Taller.Hacer("so_reparar_perfil")),
            (e.Es("so.admin", "si") ? "Volver a cuenta estándar" : "Hacerla administradora", () => Taller.Hacer("so_admin", P(("valor", e.Es("so.admin", "si") ? "no" : "si")))));

        // pantalla
        var rp = new Rect2(x, 524, 385, 81);
        Marco(rp, "Pantalla");
        Texto(rp.Position + new Vector2(12, 50), generico ? "Controlador básico de pantalla · 800 × 600" : "Controlador del fabricante · 1920 × 1080", 13, generico ? Ambar : Suave, Tema.Bold);
        Agregar(rp, "Pantalla", ("Usar el controlador del fabricante", () => Taller.Hacer("so_driver_video", P(("driver", "fabricante")))), ("Usar el controlador básico", () => Taller.Hacer("so_driver_video", P(("driver", "generico")))));
    }

    void Marco(Rect2 r, string titulo)
    {
        Caja(r, Panel, Borde, 1.5f);
        Texto(r.Position + new Vector2(12, 22), titulo, 14, Oscuro, Tema.Bold);
    }

    public override void Herramientas(VBoxContainer v)
    {
        var e = E;
        v.AddChild(Taller.Titulo("Visor de eventos del sistema"));
        v.AddChild(Taller.CajaConsola(Taller.ConsolaLog(string.Join("\n", SimSO.Eventos(e)))));
        v.AddChild(Tema.Parrafo("El visor de eventos casi siempre dice qué pasó y cuándo. Léelo antes de tocar nada.", 13, null, Tema.Suave));
        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo($"Acciones sobre {e["pc.nombre"]}"));
        v.AddChild(Taller.Fila(
            Taller.Boton("Reiniciar la PC", () => Taller.Hacer("so_reiniciar"), "Avísale a la persona: se cierra lo que no haya guardado"),
            Taller.Boton("Liberar espacio en C:", () => Taller.Hacer("so_limpiar")),
            Taller.Boton("Finalizar programa que no responde", () => Taller.Hacer("so_finalizar"))));
        v.AddChild(Taller.Titulo("Portal de software de la empresa"));
        v.AddChild(Taller.Fila(Taller.Boton("Instalar «Lector de PDF» (aprobado)", () => Taller.Hacer("so_instalar_pdf"), "Se instala sin que la persona sea administradora")));
        v.AddChild(Tema.Parrafo("Los programas aprobados se instalan desde el portal; la persona no necesita ser administradora.", 13, null, Tema.Suave));
        if (!Game.MesaAyuda.Datos.Aprendizaje) return;
        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo("Arreglos frecuentes (modo aprendizaje)"));
        v.AddChild(Tema.Parrafo("• Actualizaciones en 0 %: detén el servicio → borra la caché → inicia el servicio → busca de nuevo → reinicia.\n• Perfil temporal: repara la entrada del perfil y reinicia (los archivos no se perdieron).\n• Inicio lento: deshabilita solo lo que no es de la empresa.", 13, null, null, 420));
    }
}
