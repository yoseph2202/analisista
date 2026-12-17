using System.Collections.Generic;
using System.Linq;
using Analisista.Core.Soporte;
using Godot;

namespace Analisista.UI;

/// <summary>
/// Minijuego de la computadora (Fase 7.4): la torre en el banco de pruebas, con la tapa lateral desmontable,
/// fuente, placa, procesador con disipador y ventilador, dos memorias, disco con su cable SATA y la pila de la
/// placa; atrás, el cable de corriente, el interruptor y el video. Al encenderla se ve el arranque (POST) en el
/// monitor, los ventiladores giran y suenan los pitidos; si llega a dar imagen se puede entrar a la BIOS.
/// </summary>
public partial class VistaPc : VistaEquipo
{
    SimPc.Arranque? _arranque;
    bool _bios;
    string _foto = "";
    float _giro;

    Rect2 Torre => new(40, 60, 520, 520);

    static string Foto(EstadoEquipo e) => string.Join(";", e.V.Where(x => !x.Key.StartsWith("pc.bios")).OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value));

    public override void Refrescar()
    {
        var f = Foto(E);
        if (f != _foto) { if (_foto != "") { _arranque = null; _bios = false; } _foto = f; }
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_arranque is { Ventiladores: true } && !_arranque.ApagadoTermico) _giro += (float)delta * 14f;
    }

    protected override void Dibujar()
    {
        var e = E;
        if (_foto == "") _foto = Foto(e);
        Caja(new Rect2(10, 10, 980, 600), new Color("#d3dde1"));
        Caja(new Rect2(10, 560, 980, 50), new Color("#5c6a72"));   // banco con manta antiestática
        Texto(new Vector2(24, 40), $"Banco de pruebas · {e["pc.nombre"]}", 17);

        var t = Torre;
        var abierta = e.Es("pc.tapa", "abierta");
        Caja(t, new Color("#2b3035"), new Color("#15191c"), 4);
        // botón de encendido (arriba, al frente)
        var boton = new Rect2(t.Position + new Vector2(t.Size.X - 60, -26), new Vector2(40, 26));
        DrawRect(boton, new Color("#15191c"));
        DrawCircle(boton.GetCenter(), 9, _arranque is { Luces: true } && !_arranque.ApagadoTermico ? new Color("#58a8ff") : new Color("#3a4248"));
        Agregar(boton, "Botón de encendido", ("Encender la computadora", Encender));

        if (!abierta)
        {
            var tapa = t.Grow(-10);
            Caja(tapa, new Color("#3a4046"), new Color("#23282c"));
            for (var y = 0; y < 8; y++) for (var x = 0; x < 10; x++) DrawCircle(tapa.Position + new Vector2(300 + x * 16, 80 + y * 16), 4, new Color("#262b2f"));
            DrawCircle(tapa.End - new Vector2(16, 16), 6, new Color("#9aa3a6"));
            DrawCircle(new Vector2(tapa.End.X - 16, tapa.Position.Y + 16), 6, new Color("#9aa3a6"));
            Texto(tapa.Position + new Vector2(30, 40), "Tapa lateral (dos tornillos atrás)", 14, new Color("#aab6bc"));
            Agregar(tapa, "Tapa lateral", ("Quitar la tapa lateral", () => Taller.Hacer("pc_tapa", P(("valor", "abierta")))));
        }
        else Interior(e);

        Trasera(e);
        Monitor(e);
    }

    void Interior(EstadoEquipo e)
    {
        var t = Torre;
        Caja(t.Grow(-10), new Color("#16191c"));
        // placa base
        var placa = new Rect2(t.Position + new Vector2(60, 140), new Vector2(380, 330));
        Caja(placa, new Color("#1d5a3a"), new Color("#0f3a24"));
        for (var i = 0; i < 9; i++) DrawLine(placa.Position + new Vector2(10, 30 + i * 33), placa.Position + new Vector2(370, 30 + i * 33), new Color("#2c7a51"), 1);
        Texto(placa.Position + new Vector2(10, placa.Size.Y - 10), "ASB-H610", 12, new Color("#8fd1ab"));

        // fuente (arriba)
        var fuente = new Rect2(t.Position + new Vector2(30, 24), new Vector2(230, 100));
        Caja(fuente, new Color("#34393d"), new Color("#0c0e10"));
        Texto(fuente.Position + new Vector2(12, 24), "Fuente 500 W", 14, Colors.White);
        for (var i = 0; i < 6; i++) DrawLine(fuente.Position + new Vector2(130 + i * 14, 20), fuente.Position + new Vector2(130 + i * 14, 80), new Color("#1d2124"), 3);
        if (!e.Es("pc.fuente", "ok")) DrawCircle(fuente.Position + new Vector2(60, 70), 12, new Color(0.1f, 0.08f, 0.06f, 0.8f));   // mancha de quemado
        Cable(fuente.Position + new Vector2(60, 100), placa.Position + new Vector2(360, 120), new Color("#e0c050"), 4, 30);
        Agregar(fuente, "Fuente de poder", ("Cambiar la fuente (del almacén)", () => Taller.Hacer("pc_cambiar_fuente")), ("Probar con el probador de fuentes", ProbarFuente));

        // procesador, disipador y ventilador
        var cpu = new Vector2(placa.Position.X + 140, placa.Position.Y + 110);
        if (e.Es("pc.disipador", "puesto"))
        {
            DrawCircle(cpu, 74, new Color("#8d969b"));
            DrawCircle(cpu, 66, new Color("#2a2f33"));
            var paso = e.Es("pc.ventilador", "detenido") ? 0 : _giro;
            for (var i = 0; i < 7; i++)
            {
                var a = paso + i * Mathf.Tau / 7;
                DrawColoredPolygon(new[] { cpu + Vector2.FromAngle(a) * 14, cpu + Vector2.FromAngle(a + 0.35f) * 62, cpu + Vector2.FromAngle(a + 0.75f) * 58, cpu + Vector2.FromAngle(a + 0.4f) * 14 }, new Color("#4a5258"));
            }
            DrawCircle(cpu, 16, new Color("#1a1e21"));
            if (e.Es("pc.ventilador", "polvo"))
            {
                var rnd = new RandomNumberGenerator { Seed = 7 };
                for (var i = 0; i < 60; i++) DrawCircle(cpu + new Vector2(rnd.RandfRange(-60, 60), rnd.RandfRange(-60, 60)), rnd.RandfRange(2, 5), new Color(0.7f, 0.68f, 0.62f, 0.85f));
            }
            Agregar(new Rect2(cpu - new Vector2(74, 74), new Vector2(148, 148)), "Disipador y ventilador del procesador",
                ("Limpiar el polvo con aire comprimido", () => Taller.Hacer("pc_limpiar")),
                ("Cambiar el ventilador (del almacén)", () => Taller.Hacer("pc_cambiar_ventilador")),
                ("Quitar el disipador", () => Taller.Hacer("pc_quitar_disipador")));
        }
        else
        {
            Caja(new Rect2(cpu - new Vector2(40, 40), new Vector2(80, 80)), new Color("#b8bfc3"), new Color("#7c868b"));
            if (e.Es("pc.pasta", "seca"))
            {
                Caja(new Rect2(cpu - new Vector2(30, 30), new Vector2(60, 60)), new Color("#9c9a90"));
                for (var i = 0; i < 6; i++) DrawLine(cpu + new Vector2(-28 + i * 10, -28), cpu + new Vector2(-20 + i * 9, 28), new Color("#6d6a60"), 1.5f);
            }
            else DrawCircle(cpu, 22, new Color("#d9dcdd"));
            // el disipador quedó a un lado, en la manta
            DrawCircle(new Vector2(470, 585), 34, new Color("#8d969b"));
            Agregar(new Rect2(cpu - new Vector2(40, 40), new Vector2(80, 80)), "Procesador (sin disipador)",
                ("Limpiar la pasta vieja y poner pasta nueva", () => Taller.Hacer("pc_pasta")),
                ("Volver a montar el disipador", () => Taller.Hacer("pc_poner_disipador")));
        }

        // memorias
        for (var i = 0; i < 2; i++)
        {
            var slot = (i + 1).ToString();
            var est = e["pc.ram" + slot];
            var r = new Rect2(placa.Position + new Vector2(270 + i * 34, 30), new Vector2(20, 200));
            DrawRect(r.Grow(3), new Color("#121416"));
            var sube = est == "mal_asentada" ? -14 : 0;
            var modulo = new Rect2(r.Position + new Vector2(0, sube), r.Size);
            Caja(modulo, new Color("#1f4f8a"), new Color("#0b2a4a"));
            for (var k = 0; k < 5; k++) DrawRect(new Rect2(modulo.Position + new Vector2(3, 18 + k * 36), new Vector2(14, 22)), new Color("#111"));
            Texto(r.Position + new Vector2(-2, r.Size.Y + 18), "RAM" + slot, 11, new Color("#8fd1ab"));
            Agregar(r.Grow(4), $"Memoria del slot {slot}",
                ("Sacarla y volver a ponerla bien", () => Taller.Hacer("pc_reasentar_ram", P(("slot", slot)))),
                ("Poner una memoria nueva (del almacén)", () => Taller.Hacer("pc_cambiar_ram", P(("slot", slot)))));
        }

        // pila
        var pila = placa.Position + new Vector2(60, 270);
        DrawCircle(pila, 16, new Color("#c9cfd2"));
        DrawCircle(pila, 12, new Color("#e3e7e9"));
        Texto(pila + new Vector2(-12, 4), "CR", 10, new Color("#555"));
        Agregar(new Rect2(pila - new Vector2(18, 18), new Vector2(36, 36)), "Pila de la placa (CR2032)", ("Cambiar la pila (del almacén)", () => Taller.Hacer("pc_cambiar_pila")));

        // disco y cable SATA
        var disco = new Rect2(t.Position + new Vector2(330, 400), new Vector2(150, 90));
        Caja(disco, e["pc.disco.tipo"] == "ssd" ? new Color("#2a3a4a") : new Color("#8d969b"), new Color("#0c0e10"));
        Texto(disco.Position + new Vector2(10, 24), e["pc.disco.tipo"] == "ssd" ? "SSD 480 GB" : "HDD 1 TB", 13, Colors.White);
        var conector = disco.Position + new Vector2(0, 60);
        if (e.Es("pc.disco.cable", "conectado")) Cable(placa.Position + new Vector2(300, 300), conector, new Color("#c23a3a"), 4, 20);
        else Cable(placa.Position + new Vector2(300, 300), conector + new Vector2(-40, 80), new Color("#c23a3a"), 4, 10);
        Agregar(disco, "Disco",
            ("Conectar el cable SATA", () => Taller.Hacer("pc_cable_sata")),
            ("Clonar a un SSD nuevo y cambiarlo (del almacén)", () => Taller.Hacer("pc_clonar_disco")),
            ("Leer el estado S.M.A.R.T.", () => Taller.Observar("S.M.A.R.T. del disco", SimPc.Smart(E))));

        // tapa apoyada
        Agregar(new Rect2(t.Position + new Vector2(10, t.Size.Y - 40), new Vector2(200, 30)), "Tapa lateral (quitada)", ("Volver a poner la tapa", () => Taller.Hacer("pc_tapa", P(("valor", "cerrada")))));
        Texto(t.Position + new Vector2(20, t.Size.Y - 18), "Poner la tapa", 12, new Color("#9fb2bc"));
    }

    void Trasera(EstadoEquipo e)
    {
        var r = new Rect2(580, 60, 80, 520);
        Caja(r, new Color("#23282c"), new Color("#0c0e10"));
        Texto(new Vector2(574, 52), "Atrás", 13, Tema.Suave);
        // enchufe
        var enchufe = new Rect2(r.Position + new Vector2(16, 40), new Vector2(48, 34));
        DrawRect(enchufe, new Color("#0c0e10"));
        if (e.Es("pc.corriente", "conectado")) { DrawRect(enchufe.Grow(-4), new Color("#3a3f43")); Cable(enchufe.GetCenter() + new Vector2(0, 14), new Vector2(700, 600), new Color("#1a1c1e"), 7, 40); }
        else Cable(new Vector2(700, 600) - new Vector2(30, 60), new Vector2(700, 600), new Color("#1a1c1e"), 7, 10);
        Agregar(enchufe, "Cable de corriente", e.Es("pc.corriente", "conectado")
            ? ("Desenchufar", () => Taller.Hacer("pc_corriente", P(("valor", "desconectado"))))
            : ("Enchufar", () => Taller.Hacer("pc_corriente", P(("valor", "conectado")))));
        if (!e.Es("pc.corriente", "conectado")) Agregar(new Rect2(650, 530, 80, 70), "Cable de corriente (suelto)", ("Enchufar", () => Taller.Hacer("pc_corriente", P(("valor", "conectado")))));
        // interruptor
        var inter = new Rect2(r.Position + new Vector2(24, 90), new Vector2(32, 22));
        DrawRect(inter, new Color("#0c0e10"));
        var on = e.Es("pc.interruptor", "on");
        DrawRect(new Rect2(inter.Position + new Vector2(on ? 2 : 16, 2), new Vector2(14, 18)), on ? new Color("#d23b3b") : new Color("#666"));
        Texto(inter.Position + new Vector2(0, 38), on ? "I" : "O", 13, Colors.White);
        Agregar(inter, $"Interruptor de la fuente ({(on ? "I, encendido" : "O, apagado")})", on
            ? ("Pasarlo a O (apagado)", () => Taller.Hacer("pc_interruptor", P(("valor", "off"))))
            : ("Pasarlo a I (encendido)", () => Taller.Hacer("pc_interruptor", P(("valor", "on")))));
        // video
        var video = new Rect2(r.Position + new Vector2(18, 300), new Vector2(44, 20));
        DrawRect(video, new Color("#2f5fb0"));
        Texto(video.Position + new Vector2(0, -6), "HDMI", 11, new Color("#9fb2bc"));
        if (e.Es("pc.cable.video", "conectado")) Cable(video.GetCenter(), new Vector2(830, 330), new Color("#202326"), 5, 60);
        else Cable(new Vector2(830, 330), new Vector2(760, 470), new Color("#202326"), 5, 20);
        Agregar(video, "Salida de video", e.Es("pc.cable.video", "conectado")
            ? ("Revisar el cable (está bien puesto)", () => Taller.Observar("Cable de video", "El cable de video está bien conectado."))
            : ("Conectar el cable de video al monitor", () => Taller.Hacer("pc_cable_video")));
        if (!e.Es("pc.cable.video", "conectado")) Agregar(new Rect2(730, 440, 70, 50), "Cable de video (suelto)", ("Conectarlo a la computadora", () => Taller.Hacer("pc_cable_video")));
    }

    void Monitor(EstadoEquipo e)
    {
        var mon = new Rect2(690, 80, 290, 230);
        Caja(mon, new Color("#15191c"), new Color("#2d3439"), 5);
        DrawRect(new Rect2(mon.Position.X + 125, mon.End.Y, 40, 30), new Color("#2d3439"));
        var pant = new Rect2(mon.Position + new Vector2(10, 10), mon.Size - new Vector2(20, 20));
        var a = _arranque;
        if (a is null || !a.Luces) { Caja(pant, new Color("#050607")); if (a is not null) Texto(pant.Position + new Vector2(10, 24), "(sin imagen)", 12, new Color("#555")); }
        else if (!a.Video) { Caja(pant, new Color("#0a0a12")); Texto(pant.Position + new Vector2(70, 110), "Sin señal", 18, new Color("#7aa8ff")); }
        else if (_bios) Bios(pant, e);
        else
        {
            Caja(pant, a.Pantalla.Any(l => l.StartsWith(":(")) ? new Color("#1b5fbf") : new Color("#030303"));
            var y = 20f;
            foreach (var l in a.Pantalla)
            {
                TextoMultilinea(pant.Position + new Vector2(8, y), l, 11, new Color("#d7dde0"), pant.Size.X - 16, Tema.Mono);
                y += 14 * Mathf.Ceil(Tema.Mono.GetStringSize(l, HorizontalAlignment.Left, -1, 11).X / (pant.Size.X - 16) + 0.001f);
            }
            if (SimPc.LlegaBios(e) && !a.ApagadoTermico) Texto(new Vector2(pant.Position.X + 8, pant.End.Y - 8), "F2: BIOS", 11, new Color("#ffd27a"), Tema.Mono);
        }
        if (a is not null && SimPc.LlegaBios(e) && a.Video && !_bios)
            Agregar(pant, "Monitor", ("Entrar a la BIOS (F2)", EntrarBios));
        // información del arranque
        if (a is not null)
        {
            TextoMultilinea(new Vector2(690, 360), $"Luces: {(a.Luces ? "sí" : "no")} · Ventiladores: {(a.Ventiladores ? (E.Es("pc.ventilador", "detenido") ? "el del procesador NO gira" : "giran") : "no")} · Pitidos: {(a.Pitidos == "" ? "ninguno" : a.Pitidos)}", 13, Tema.Tinta, 290, Tema.SemiBold);
            TextoMultilinea(new Vector2(690, 410), a.Resumen, 13, Tema.Suave, 290);
        }
    }

    void Bios(Rect2 pant, EstadoEquipo e)
    {
        Caja(pant, new Color("#0f2d6b"));
        Texto(pant.Position + new Vector2(8, 20), "Andes BIOS Setup Utility", 12, Colors.White, Tema.MonoBold);
        var filas = new (string etiqueta, string valor, (string, System.Action)[] ops)[]
        {
            ("Fecha", e.Es("pc.bios.fecha", "reiniciada") ? "01/01/2000" : "17/12/2026", new (string, System.Action)[] { ("Poner la fecha y hora correctas", () => Taller.Hacer("pc_bios_fecha")) }),
            ("Primer arranque", e["pc.bios.arranque"] switch { "disco" => "Disco (SATA 0)", "usb" => "USB", _ => "Red (PXE)" },
                new (string, System.Action)[] { ("Disco (SATA 0)", () => Taller.Hacer("pc_bios_arranque", P(("valor", "disco")))), ("USB", () => Taller.Hacer("pc_bios_arranque", P(("valor", "usb")))), ("Red (PXE)", () => Taller.Hacer("pc_bios_arranque", P(("valor", "red")))) }),
            ("Modo SATA", e["pc.bios.sata"].ToUpper(), new (string, System.Action)[] { ("AHCI", () => Taller.Hacer("pc_bios_sata", P(("valor", "ahci")))), ("RAID", () => Taller.Hacer("pc_bios_sata", P(("valor", "raid")))) }),
            ("Guardar y salir (F10)", "", new (string, System.Action)[] { ("Guardar y reiniciar", () => { _bios = false; Encender(); }) }),
        };
        for (var i = 0; i < filas.Length; i++)
        {
            var y = pant.Position.Y + 50 + i * 34;
            Texto(new Vector2(pant.Position.X + 10, y), filas[i].etiqueta, 12, new Color("#c9d6ff"), Tema.Mono);
            Texto(new Vector2(pant.Position.X + 150, y), filas[i].valor, 12, Colors.White, Tema.MonoBold);
            Agregar(new Rect2(pant.Position.X + 4, y - 16, pant.Size.X - 8, 26), "BIOS: " + filas[i].etiqueta, filas[i].ops);
        }
    }

    void Encender()
    {
        var a = SimPc.Encender(E);
        _arranque = a;
        _bios = false;
        _foto = Foto(E);
        if (a.Pitidos != "")
        {
            var m = Taller.GetParent() as Game.Main;
            var n = a.Pitidos.StartsWith("1 largo") ? 3 : 1;
            for (var i = 0; i < n; i++) m?.Sonido.Efecto("pitido", -16, i * 0.45f);
        }
        Taller.Observar("Encender la computadora", a.Resumen, !a.Windows);
    }

    void EntrarBios()
    {
        if (!SimPc.LlegaBios(E)) { Taller.Mensaje("No se puede entrar: la computadora no da imagen.", true); return; }
        _bios = true;
        Taller.Observar("Entrar a la BIOS", $"BIOS: fecha {(E.Es("pc.bios.fecha", "reiniciada") ? "01/01/2000" : "correcta")} · arranque {E["pc.bios.arranque"]} · SATA {E["pc.bios.sata"]}");
    }

    void ProbarFuente() => Taller.Observar("Probador de fuentes", SimPc.ProbarFuente(E), !E.Es("pc.fuente", "ok"));

    public override void Herramientas(VBoxContainer v)
    {
        var e = E;
        v.AddChild(Taller.Titulo("Encender y observar"));
        v.AddChild(Taller.Fila(
            Taller.Boton("Encender", Encender),
            Taller.Boton("Entrar a la BIOS (F2)", () => { if (_arranque is null) Encender(); EntrarBios(); })));
        v.AddChild(Tema.Parrafo("Antes de tocar piezas: desenchufa la computadora (cable de corriente, atrás). Fíjate en luces, ventiladores, pitidos y en lo que dice el monitor.", 13, null, Tema.Suave));
        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo("Herramientas del banco"));
        v.AddChild(Taller.Fila(
            Taller.Boton("Probador de fuentes", ProbarFuente),
            Taller.Boton("Diagnóstico de memoria (USB)", () => Taller.Observar("Diagnóstico de memoria", SimPc.TestMemoria(E), SimPc.TestMemoria(E).Contains("ERRORES") || SimPc.TestMemoria(E).Contains("no detectado"))),
            Taller.Boton("Leer S.M.A.R.T. del disco", () => Taller.Observar("S.M.A.R.T. del disco", SimPc.Smart(E), SimPc.Smart(E).Contains("MALO"))),
            Taller.Boton("Medir temperatura", () => Taller.Observar("Temperatura del procesador", SimPc.Temperatura(E) == 0 ? "No se puede medir: la computadora no arranca." : $"{SimPc.Temperatura(E)} °C después de unos minutos" + (SimPc.Temperatura(E) >= 85 ? " (¡demasiado caliente!)" : " (normal)")))));
        v.AddChild(new HSeparator());
        v.AddChild(Taller.Titulo("Estado a la vista"));
        v.AddChild(Tema.Parrafo($"Cable de corriente: {e["pc.corriente"]} · Interruptor: {(e.Es("pc.interruptor", "on") ? "I" : "O")} · Tapa: {e["pc.tapa"]} · Disipador: {e["pc.disipador"]}", 14));
    }
}
