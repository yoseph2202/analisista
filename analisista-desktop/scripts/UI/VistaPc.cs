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

    Rect2 Torre => new(30, 50, 540, 540);
    Pc3D _3d = null!;
    bool _orbita;

    public override void _Ready()
    {
        base._Ready();
        _3d = new Pc3D();
        AddChild(_3d);
    }

    void Armar()
    {
        _3d.Girando = _arranque is { Ventiladores: true, ApagadoTermico: false } && !E.Es("pc.ventilador", "detenido");
        _3d.Armar(E, (id, p) => () => Taller.Hacer(id, p), Encender, ProbarFuente, () => Taller.Observar("S.M.A.R.T. del disco", SimPc.Smart(E), SimPc.Smart(E).Contains("MALO")));
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Right } rb) { _orbita = rb.Pressed; AcceptEvent(); return; }
        if (ev is InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }) { _3d.Distancia -= 0.06f; _3d.Camara(); AcceptEvent(); return; }
        if (ev is InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }) { _3d.Distancia += 0.06f; _3d.Camara(); AcceptEvent(); return; }
        if (ev is InputEventMouseMotion mm && _orbita) { _3d.Yaw -= mm.Relative.X * 0.008f; _3d.Pitch -= mm.Relative.Y * 0.006f; _3d.Camara(); AcceptEvent(); return; }
        base._GuiInput(ev);
    }

    void Girar(float yaw, float pitch = 0) { _3d.Yaw += yaw; _3d.Pitch += pitch; _3d.Camara(); }

    static string Foto(EstadoEquipo e) => string.Join(";", e.V.Where(x => !x.Key.StartsWith("pc.bios")).OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value));

    public override void Refrescar()
    {
        var f = Foto(E);
        if (f != _foto) { if (_foto != "") { _arranque = null; _bios = false; } _foto = f; }
        Armar();
    }

    protected override void Dibujar()
    {
        var e = E;
        if (_foto == "") _foto = Foto(e);
        Caja(new Rect2(10, 10, 980, 600), new Color("#d3dde1"));
        Caja(new Rect2(10, 560, 980, 50), new Color("#5c6a72"));   // banco con manta antiestática
        Texto(new Vector2(24, 40), $"Banco de pruebas · {e["pc.nombre"]}", 17);

        var abierta = e.Es("pc.tapa", "abierta");
        DrawTextureRect(_3d.GetTexture(), Torre, false);
        var f = Torre.Size / new Vector2(_3d.Size.X, _3d.Size.Y);
        foreach (var p in _3d.Piezas)
        {
            if (p.Interior && !abierta) continue;
            if (_3d.Rect(p) is not { } r) continue;
            Agregar(new Rect2(Torre.Position + r.Position * f, r.Size * f).Intersection(Torre), p.Nombre, p.Opciones);
        }
        Texto(Torre.Position + new Vector2(10, 22), "Botón derecho y arrastrar: girar · rueda: acercar", 12, new Color("#46636f"));

        Trasera(e);
        Monitor(e);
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
        Armar();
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
        v.AddChild(Taller.Fila(
            Taller.Boton("◀ Girar", () => Girar(-0.5f)),
            Taller.Boton("Girar ▶", () => Girar(0.5f)),
            Taller.Boton("Ver desde arriba", () => Girar(0, -0.3f)),
            Taller.Boton("Vista inicial", () => { _3d.Yaw = 1.05f; _3d.Pitch = -0.3f; _3d.Distancia = 0.78f; _3d.Camara(); })));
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
