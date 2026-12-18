using System.Linq;
using Analisista.Core.Soporte;
using Godot;

namespace Analisista.UI;

/// <summary>
/// Minijuego de la impresora (Fase 7.4): la impresora de frente con su pantallita, luces, puerta delantera
/// (tóner y atascos), bandeja de papel, tapa trasera y cables. La hoja que sale muestra el resultado real de
/// la simulación (bien, clarita, en blanco, con símbolos...). Del lado de la PC: imprimir, cola, servicio de cola
/// de impresión, controlador, puerto e impresora predeterminada.
/// </summary>
public partial class VistaImpresora : VistaEquipo
{
    SimImpresora.Impresion? _hoja;
    string? _pantallaExtra;

    Rect2 Cuerpo => new(160, 130, 460, 380);

    protected override void Dibujar()
    {
        var e = E;
        Caja(new Rect2(10, 10, 980, 600), new Color("#d9e2e6"));
        Caja(new Rect2(110, 500, 560, 30), new Color("#9a7b5a"));   // mesa
        Texto(new Vector2(24, 40), "Impresora láser multifunción", 17);
        Texto(new Vector2(24, 62), T.EquipoNombre, 13, Tema.Suave);

        var c = Cuerpo;
        Caja(c, new Color("#eef0f0"), new Color("#a8b0b4"), 3);
        // escáner arriba
        Caja(new Rect2(c.Position + new Vector2(0, -40), new Vector2(c.Size.X, 44)), new Color("#e0e3e4"), new Color("#a8b0b4"), 2);
        // bandeja de salida con la hoja
        var salida = new Rect2(c.Position + new Vector2(90, 20), new Vector2(240, 40));
        Caja(salida, new Color("#3b4246"));
        if (_hoja is { } h && h.Hoja is not SimImpresora.Hoja.Ninguna and not SimImpresora.Hoja.Pdf) DrawRect(new Rect2(salida.Position + new Vector2(30, -8), new Vector2(180, 30)), Colors.White);
        Agregar(salida, "Bandeja de salida", ("Mirar la última hoja impresa", () => Taller.Mensaje(_hoja?.Mensaje ?? "No ha salido ninguna hoja todavía.", false)));

        // panel de control
        var panel = new Rect2(c.Position + new Vector2(c.Size.X - 190, 20), new Vector2(170, 110));
        Caja(panel, new Color("#2b3136"), new Color("#11161a"));
        var pantalla = new Rect2(panel.Position + new Vector2(10, 10), new Vector2(150, 54));
        var encendida = e.Es("imp.encendida", "si");
        Caja(pantalla, encendida ? new Color("#bfe3f5") : new Color("#1c2226"));
        if (encendida) TextoMultilinea(pantalla.Position + new Vector2(6, 16), _pantallaExtra ?? SimImpresora.Panel(e), 12, new Color("#0b2a3a"), 140, Tema.SemiBold);
        var (lista, atencion, toner) = SimImpresora.Luces(e);
        Led(panel.Position + new Vector2(22, 84), lista, 5);
        Led(panel.Position + new Vector2(52, 84), atencion == "parpadeo" ? "ambar_parpadeo" : atencion, 5);
        Led(panel.Position + new Vector2(82, 84), toner, 5);
        Texto(panel.Position + new Vector2(10, 104), "lista · error · tóner", 10, new Color("#9fb2bc"));
        var boton = new Rect2(panel.End - new Vector2(40, 44), new Vector2(30, 30));
        DrawCircle(boton.GetCenter(), 13, new Color("#11161a"));
        DrawArc(boton.GetCenter(), 7, -1.1f, 4.2f, 16, encendida ? new Color("#7df59a") : new Color("#8b969c"), 2);
        if (!encendida) Agregar(boton, "Botón de encendido", ("Encender la impresora", () => Taller.Hacer("imp_encender")));
        Agregar(pantalla, "Panel de la impresora",
            ("Leer la pantalla", () => Taller.Observar("Pantalla de la impresora", encendida ? SimImpresora.Panel(e) : "Apagada")),
            ("Menú → Red: ver la configuración", () => { _pantallaExtra = null; Taller.Observar("Panel → Red", SimImpresora.InfoRed(e)); }),
            ("Imprimir la página de configuración", PaginaPrueba));

        // puerta delantera
        var puerta = new Rect2(c.Position + new Vector2(20, 150), new Vector2(c.Size.X - 40, 110));
        var abierta = e.Es("imp.puerta", "abierta");
        if (abierta)
        {
            Caja(puerta, new Color("#1f2427"));
            // la puerta abatida hacia abajo
            DrawColoredPolygon(new[] { puerta.Position + new Vector2(0, puerta.Size.Y), puerta.End, puerta.End + new Vector2(30, 60), puerta.Position + new Vector2(-30, puerta.Size.Y + 60) }, new Color("#dde1e2"));
            // cartucho
            var cart = new Rect2(puerta.Position + new Vector2(60, 20), new Vector2(240, 62));
            var est = e["imp.toner.estado"];
            if (est != "ausente")
            {
                var torcido = est == "mal_colocado";
                var (esc, off) = Ajuste();
                var baseT = new Transform2D(0, new Vector2(esc, esc), 0, off);
                if (torcido) DrawSetTransformMatrix(baseT * new Transform2D(0.08f, cart.GetCenter()) * new Transform2D(0, -cart.GetCenter()));
                Caja(cart, new Color("#24292c"), new Color("#0c0f10"));
                Texto(cart.Position + new Vector2(12, 26), "Tóner 85A", 14, Colors.White);
                var nivel = Mathf.Clamp(e.Int("imp.toner") / 100f, 0, 1);
                DrawRect(new Rect2(cart.Position + new Vector2(12, 38), new Vector2(120, 10)), new Color("#444"));
                DrawRect(new Rect2(cart.Position + new Vector2(12, 38), new Vector2(120 * nivel, 10)), nivel < 0.15f ? new Color("#e0662d") : new Color("#9cd67a"));
                if (est == "sello") { DrawRect(new Rect2(cart.End - new Vector2(30, 50), new Vector2(46, 14)), new Color("#f2c14e")); Texto(cart.End - new Vector2(26, 39), "TIRE", 10, Tema.Tinta); }
                if (torcido) Texto(cart.Position + new Vector2(140, 26), "(no encaja bien)", 12, new Color("#ffcf7a"));
                DrawSetTransformMatrix(baseT);
                if (est == "sello")
                    Agregar(cart, "Cartucho de tóner (nuevo, con cinta de sellado)", ("Tirar de la cinta de sellado", () => Taller.Hacer("imp_quitar_sello")), ("Sacar el cartucho", () => Taller.Hacer("imp_sacar_toner")));
                else
                    Agregar(cart, $"Cartucho de tóner ({e.Int("imp.toner")} %)", ("Sacar el cartucho", () => Taller.Hacer("imp_sacar_toner")));
            }
            else
            {
                Caja(cart, new Color("#121516"), new Color("#2b3136"));
                Texto(cart.Position + new Vector2(20, 36), "(hueco del cartucho)", 13, new Color("#8b969c"));
                var ops = new System.Collections.Generic.List<(string, System.Action)>();
                if (e["imp.toner.guardado"] != "") ops.Add(("Volver a poner el mismo cartucho", () => Taller.Hacer("imp_poner_toner")));
                ops.Add(("Instalar un cartucho nuevo (del almacén)", () => Taller.Hacer("imp_toner_nuevo")));
                Agregar(cart, "Hueco del cartucho", ops.ToArray());
            }
            if (e.Es("imp.atasco", "interior"))
            {
                var hoja = new Rect2(puerta.Position + new Vector2(330, 30), new Vector2(70, 50));
                DrawColoredPolygon(new[] { hoja.Position, hoja.Position + new Vector2(70, 8), hoja.End, hoja.Position + new Vector2(6, 46) }, Colors.White);
                Agregar(hoja, "Papel atascado adentro", ("Retirar el papel atascado", () => Taller.Hacer("imp_retirar_atasco", P(("zona", "interior")))));
            }
            Agregar(new Rect2(puerta.Position + new Vector2(-30, puerta.Size.Y + 10), new Vector2(puerta.Size.X + 60, 46)), "Puerta delantera (abierta)", ("Cerrar la puerta delantera", () => Taller.Hacer("imp_puerta", P(("valor", "cerrada")))));
        }
        else
        {
            Caja(puerta, new Color("#e6e9ea"), new Color("#b6bec2"));
            DrawRect(new Rect2(puerta.Position + new Vector2(puerta.Size.X / 2 - 40, 8), new Vector2(80, 10)), new Color("#c3c9cc"));
            Agregar(puerta, "Puerta delantera", ("Abrir la puerta delantera", () => Taller.Hacer("imp_puerta", P(("valor", "abierta")))));
        }

        // bandeja de papel
        var bandeja = new Rect2(c.Position + new Vector2(30, c.Size.Y - 100), new Vector2(c.Size.X - 60, 70));
        if (e.Es("imp.bandeja", "abierta"))
        {
            var fuera = new Rect2(bandeja.Position + new Vector2(-20, 40), bandeja.Size + new Vector2(40, 10));
            Caja(bandeja, new Color("#1f2427"));
            Caja(fuera, new Color("#d9dddf"), new Color("#a8b0b4"));
            var hojas = Mathf.Clamp(e.Int("imp.papel") / 500f, 0, 1);
            if (hojas > 0) DrawRect(new Rect2(fuera.Position + new Vector2(40, fuera.Size.Y - 10 - 40 * hojas), new Vector2(fuera.Size.X - 80, 40 * hojas)), Colors.White);
            Texto(fuera.Position + new Vector2(16, 22), $"Bandeja 1 · {(e.Int("imp.papel") > 0 ? $"unas {e.Int("imp.papel")} hojas" : "vacía")}", 13);
            if (e.Es("imp.atasco", "bandeja"))
            {
                var hoja = new Rect2(fuera.Position + new Vector2(fuera.Size.X - 130, 4), new Vector2(80, 30));
                DrawColoredPolygon(new[] { hoja.Position, hoja.Position + new Vector2(80, 10), hoja.End, hoja.Position + new Vector2(10, 30) }, new Color("#fafafa"));
                Agregar(hoja, "Hoja arrugada en la bandeja", ("Retirar el papel atascado", () => Taller.Hacer("imp_retirar_atasco", P(("zona", "bandeja")))));
            }
            Agregar(fuera, "Bandeja de papel (abierta)", ("Cargar una resma de papel A4", () => Taller.Hacer("imp_cargar_papel")), ("Cerrar la bandeja", () => Taller.Hacer("imp_bandeja", P(("valor", "cerrada")))));
        }
        else
        {
            Caja(bandeja, new Color("#e2e5e6"), new Color("#b6bec2"));
            DrawRect(new Rect2(bandeja.Position + new Vector2(bandeja.Size.X / 2 - 50, 10), new Vector2(100, 12)), new Color("#c3c9cc"));
            Agregar(bandeja, "Bandeja de papel", ("Sacar la bandeja", () => Taller.Hacer("imp_bandeja", P(("valor", "abierta")))));
        }

        // vista trasera
        var tras = new Rect2(680, 130, 290, 210);
        Caja(tras, new Color("#c7cfd3"), new Color("#a8b0b4"));
        Texto(tras.Position + new Vector2(12, 22), "Parte de atrás", 14, Tema.Suave);
        var tapa = new Rect2(tras.Position + new Vector2(20, 40), new Vector2(150, 150));
        if (e.Es("imp.trasera", "abierta"))
        {
            Caja(tapa, new Color("#1f2427"));
            for (var i = 0; i < 3; i++) DrawRect(new Rect2(tapa.Position + new Vector2(14, 30 + i * 40), new Vector2(122, 12)), new Color("#3e464b"));
            if (e.Es("imp.atasco", "trasera"))
            {
                var hoja = new Rect2(tapa.Position + new Vector2(30, 50), new Vector2(90, 50));
                DrawColoredPolygon(new[] { hoja.Position, hoja.Position + new Vector2(90, 12), hoja.End, hoja.Position + new Vector2(8, 46) }, Colors.White);
                Agregar(hoja, "Papel atascado atrás", ("Retirar el papel atascado", () => Taller.Hacer("imp_retirar_atasco", P(("zona", "trasera")))));
            }
            Agregar(new Rect2(tapa.Position, new Vector2(tapa.Size.X, 24)), "Tapa trasera (abierta)", ("Cerrar la tapa trasera", () => Taller.Hacer("imp_trasera", P(("valor", "cerrada")))));
        }
        else
        {
            Caja(tapa, new Color("#dde2e4"), new Color("#a8b0b4"));
            Agregar(tapa, "Tapa trasera", ("Abrir la tapa trasera", () => Taller.Hacer("imp_trasera", P(("valor", "abierta")))));
        }
        // conectores
        var red = new Rect2(tras.Position + new Vector2(200, 60), new Vector2(40, 30));
        Puerto(red, e.Es("imp.cable.red", "conectado"));
        Texto(red.Position + new Vector2(0, -6), "Red", 11, Tema.Suave);
        if (e.Es("imp.cable.red", "conectado")) Cable(red.GetCenter() + new Vector2(0, 14), new Vector2(950, 600), new Color("#3d7bd9"), 5, 30);
        Agregar(red, "Conector de red de la impresora", e.Es("imp.cable.red", "conectado") ? ("Revisar el cable (está bien puesto)", () => Taller.Observar("Cable de red de la impresora", "El cable de red está bien conectado y hace clic.")) : ("Conectar el cable de red", () => Taller.Hacer("imp_cable_red")));
        var usb = new Rect2(tras.Position + new Vector2(200, 130), new Vector2(30, 22));
        DrawRect(usb, new Color("#1a1d1f"));
        DrawRect(new Rect2(usb.Position + new Vector2(6, 5), new Vector2(18, 12)), e.Es("imp.cable.usb", "conectado") ? new Color("#b9c1c5") : new Color("#050505"));
        Texto(usb.Position + new Vector2(0, -6), "USB", 11, Tema.Suave);
        if (e.Es("imp.cable.usb", "conectado")) Cable(usb.GetCenter() + new Vector2(0, 10), new Vector2(900, 600), new Color("#2a2e31"), 5, 30);
        Agregar(usb, "Conector USB", e.Es("imp.cable.usb", "conectado") ? ("Revisar el cable USB (está bien puesto)", () => Taller.Observar("Cable USB", "El cable USB está bien conectado.")) : ("Conectar el cable USB", () => Taller.Hacer("imp_cable_usb")));

        // la hoja impresa (resultado)
        var papel = new Rect2(700, 370, 170, 220);
        if (_hoja is { } r)
        {
            if (r.Hoja == SimImpresora.Hoja.Pdf)
            {
                Caja(new Rect2(680, 380, 290, 120), Colors.White, new Color("#7a8a90"));
                Texto(new Vector2(694, 406), "Guardar salida de impresión como", 13);
                Caja(new Rect2(694, 420, 260, 26), new Color("#f3f5f6"), new Color("#b6bec2"), 1);
                Texto(new Vector2(700, 438), "Reporte_ventas.pdf", 12, Tema.Suave, Tema.Mono);
            }
            else if (r.Hoja != SimImpresora.Hoja.Ninguna)
            {
                Caja(papel, Colors.White, new Color("#c5ccd0"), 1);
                for (var i = 0; i < 12; i++)
                {
                    var y = papel.Position.Y + 24 + i * 15;
                    var ancho = 120 - (i * 37 % 50);
                    switch (r.Hoja)
                    {
                        case SimImpresora.Hoja.Bien: DrawRect(new Rect2(papel.Position.X + 16, y, ancho, 5), new Color("#1d1d1d")); break;
                        case SimImpresora.Hoja.Tenue: DrawRect(new Rect2(papel.Position.X + 16, y, ancho, 5), new Color(0.1f, 0.1f, 0.1f, 0.18f)); break;
                        case SimImpresora.Hoja.Simbolos: Texto(new Vector2(papel.Position.X + 10, y + 6), "@PJL %-12345X ÿ#~¬", 10, new Color("#333"), Tema.Mono); break;
                    }
                }
                if (r.Hoja == SimImpresora.Hoja.Tenue) DrawRect(new Rect2(papel.Position.X + 60, papel.Position.Y, 18, papel.Size.Y), new Color(1, 1, 1, 0.8f));
            }
            Texto(new Vector2(680, 365), "Última hoja", 13, Tema.Suave);
        }
    }

    void PaginaPrueba()
    {
        var r = SimImpresora.PaginaDePrueba(E);
        if (r.Hoja != SimImpresora.Hoja.Ninguna) { _hoja = r; ConsumirHoja(); }
        Taller.Observar("Página de configuración desde el panel", r.Mensaje, r.Hoja != SimImpresora.Hoja.Bien);
    }

    void ImprimirPc()
    {
        var r = SimImpresora.ImprimirDesdePc(E);
        if (r.Hoja != SimImpresora.Hoja.Ninguna) { _hoja = r; if (r.Hoja != SimImpresora.Hoja.Pdf) ConsumirHoja(); }
        Taller.Observar($"Imprimir desde la PC de {T.Solicitante}", r.Mensaje, r.Hoja != SimImpresora.Hoja.Bien);
    }

    void ConsumirHoja()
    {
        if (E.Int("imp.papel") > 0) E["imp.papel"] = (E.Int("imp.papel") - 1).ToString();
    }

    public override void Herramientas(VBoxContainer v)
    {
        var e = E;
        v.AddChild(Taller.Titulo("Probar"));
        v.AddChild(Taller.Fila(
            Taller.Boton("Imprimir página de configuración (panel)", PaginaPrueba, "Prueba la impresora sola, sin la PC."),
            Taller.Boton($"Imprimir desde la PC de {T.Solicitante.Split(' ')[0]}", ImprimirPc, "Prueba todo el camino: PC → red → impresora.")));

        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo($"En la PC de {T.Solicitante}: impresoras y cola"));
        v.AddChild(Taller.CajaConsola(Taller.Consola(string.Join("\n", SimImpresora.Cola(e)))));
        v.AddChild(Taller.Fila(
            Taller.Boton("Cancelar el trabajo con error", () => Taller.Hacer("imp_cancelar_trabajo")),
            Taller.Boton("Reanudar (quitar «En pausa»)", () => Taller.Hacer("imp_reanudar")),
            Taller.Boton("Poner como predeterminada", () => Taller.Hacer("imp_predeterminada"))));
        v.AddChild(Tema.Parrafo($"Predeterminada: {(e.Es("pc.predeterminada", "si") ? "la láser" : "Microsoft Print to PDF")} · Estado en la PC: {(e.Es("pc.pausada", "si") ? "En pausa" : "normal")}", 13, null, Tema.Suave));

        v.AddChild(Taller.Titulo("Servicios de Windows"));
        v.AddChild(Taller.Fila(
            Tema.Etiqueta($"Cola de impresión (Spooler): {(e.Es("pc.spooler", "iniciado") ? "En ejecución" : "Detenido")}", 14),
            Taller.Boton(e.Es("pc.spooler", "iniciado") ? "Detener" : "Iniciar", () => Taller.Hacer("imp_spooler", P(("valor", e.Es("pc.spooler", "iniciado") ? "detenido" : "iniciado"))))));

        v.AddChild(Taller.Titulo("Propiedades de la impresora"));
        v.AddChild(Tema.Parrafo("Controlador: " + SimImpresora.Controlador(e), 14));
        var drv = new OptionButton();
        foreach (var (k, n) in new[] { ("correcto", "Del fabricante (PCL6, este modelo)"), ("generico", "Genérico IPP de Microsoft"), ("otro_modelo", "PostScript de otro modelo") }) { drv.AddItem(n); drv.SetItemMetadata(drv.ItemCount - 1, k); }
        v.AddChild(Taller.Fila(drv, Taller.Boton("Instalar controlador", () => Taller.Hacer("imp_driver", P(("driver", drv.GetItemMetadata(drv.Selected).AsString()))))));
        var puerto = new LineEdit { Text = e["pc.puerto"], CustomMinimumSize = new Vector2(150, 0), TooltipText = "IP de la impresora (red) o USB001 (USB)" };
        v.AddChild(Taller.Fila(Tema.Etiqueta("Puerto:", 14), puerto, Taller.Boton("Guardar puerto", () => Taller.Hacer("imp_pc_puerto", P(("puerto", puerto.Text))))));

        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo("Panel de la impresora → Red"));
        v.AddChild(Taller.CajaConsola(Taller.Consola(SimImpresora.InfoRed(e))));
        var ip = new LineEdit { Text = e["imp.ip"], CustomMinimumSize = new Vector2(150, 0) };
        v.AddChild(Taller.Fila(Tema.Etiqueta("IP fija:", 14), ip, Taller.Boton("Guardar en la impresora", () => Taller.Hacer("imp_ip", P(("ip", ip.Text))))));
        v.AddChild(Tema.Parrafo($"Desde la PC: ping {e["imp.ip"]} → {(SimImpresora.Alcanzable(e) || (e.Es("imp.cable.red", "conectado") && e.Es("imp.encendida", "si") && e["imp.conexion"] == "red") ? "responde" : "no responde")}", 13, null, Tema.Suave));
    }
}
