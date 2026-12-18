using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Analisista.Core.Soporte;

/// <summary>
/// Simula una computadora de escritorio en el banco de pruebas: energía (cable, interruptor, fuente), memorias
/// en dos slots, disco y su cable SATA, ventilador, pasta térmica, disipador, pila de la placa, BIOS (orden de
/// arranque, modo SATA, fecha) y el cable de video. El arranque (POST) se calcula a partir de ese estado.
/// </summary>
public sealed class SimPc : ISimulador
{
    public string Tipo => "pc";

    public void Preparar(EstadoEquipo e) { }

    public static bool Enciende(EstadoEquipo e) => e.Es("pc.corriente", "conectado") && e.Es("pc.interruptor", "on") && e.Es("pc.fuente", "ok");
    static bool SlotFunciona(string v) => v is "ok" or "danada";   // una dañada se detecta, pero falla al usarla
    public static int RamDetectada(EstadoEquipo e) => new[] { e["pc.ram1"], e["pc.ram2"] }.Count(SlotFunciona) * e.Int("pc.ram.gb");
    public static int RamInstalada(EstadoEquipo e) => 2 * e.Int("pc.ram.gb");
    public static bool HayRam(EstadoEquipo e) => RamDetectada(e) > 0;
    public static bool LlegaBios(EstadoEquipo e) => Enciende(e) && HayRam(e) && e.Es("pc.cable.video", "conectado");
    public static bool DiscoVisible(EstadoEquipo e) => e.Es("pc.disco.cable", "conectado") && !e.Es("pc.disco", "danado");

    /// <summary>Temperatura del procesador (°C) tras unos minutos encendida.</summary>
    public static int Temperatura(EstadoEquipo e)
    {
        if (!Enciende(e) || !HayRam(e)) return 0;
        if (e.Es("pc.disipador", "quitado")) return 105;
        var t = 44;
        if (e.Es("pc.ventilador", "detenido")) t = 102;
        else if (e.Es("pc.ventilador", "polvo")) t += 44;
        if (e.Es("pc.pasta", "seca")) t = Math.Max(t, 91);
        if (e.Es("pc.tapa", "abierta") && t < 90) t -= 3;
        return t;
    }

    public sealed record Arranque(bool Luces, bool Ventiladores, string Pitidos, bool Video, List<string> Pantalla, bool Windows, bool ApagadoTermico, string Resumen);

    /// <summary>Lo que pasa al apretar el botón de encendido.</summary>
    public static Arranque Encender(EstadoEquipo e)
    {
        var p = new List<string>();
        if (!e.Es("pc.corriente", "conectado") || !e.Es("pc.interruptor", "on"))
            return new(false, false, "", false, p, false, false, "No pasa nada: ninguna luz, ningún ventilador.");
        if (!e.Es("pc.fuente", "ok"))
            return new(false, false, "", false, p, false, false, "No pasa nada. Se siente un leve olor a quemado cerca de la fuente.");
        if (!HayRam(e))
            return new(true, true, "1 largo, 2 cortos (se repite)", false, p, false, false, "Se encienden las luces y los ventiladores, suenan pitidos y el monitor no recibe imagen.");
        var video = e.Es("pc.cable.video", "conectado");
        var temp = Temperatura(e);
        p.Add("Andes BIOS v2.17  ·  Placa ASB-H610");
        p.Add($"Procesador: Core i5-12400  ·  Temperatura: {temp} °C");
        p.Add($"Memoria: {RamDetectada(e)} GB{(RamDetectada(e) < RamInstalada(e) ? $"  (instalados: {RamInstalada(e)} GB)" : "")}");
        p.Add($"SATA 0: {(DiscoVisible(e) ? (e["pc.disco.tipo"] == "ssd" ? "SSD 480 GB" : "HDD 1 TB 7200 rpm") : "No detectado")}");
        if (e.Es("pc.pila", "agotada")) { p.Add("CMOS Checksum Error - Defaults Loaded"); p.Add("Fecha: 01/01/2000 00:00   Pulse F1 para continuar"); }
        if (temp >= 100)
        {
            p.Add("CPU Over Temperature Error! System will shut down now.");
            return new(true, true, "1 corto", video, p, false, true, "Arranca, pero a los pocos segundos se apaga sola: el procesador pasó los 100 °C.");
        }
        if (e.Es("pc.disco", "fallando") && DiscoVisible(e)) { p.Add("S.M.A.R.T. Status BAD, Backup and Replace"); p.Add("Press F1 to Resume"); }
        string resumen;
        var windows = false;
        if (e["pc.bios.arranque"] == "red")
        {
            p.Add("Intel PXE ROM ... DHCP....."); p.Add("PXE-E61: Media test failure, check cable"); p.Add("PXE-M0F: Exiting Intel PXE ROM.");
            p.Add("No bootable device -- insert boot disk and press any key");
            resumen = "Intenta arrancar desde la red (PXE) y se detiene.";
        }
        else if (!DiscoVisible(e))
        {
            p.Add("Reboot and Select proper Boot device"); p.Add("or Insert Boot Media in selected Boot device and press a key");
            resumen = "No encuentra un disco desde donde arrancar.";
        }
        else if (e["pc.bios.sata"] != "ahci")
        {
            p.Add(":(  Tu PC tuvo un problema y debe reiniciarse."); p.Add("Código de detención: INACCESSIBLE_BOOT_DEVICE");
            resumen = "Empieza a cargar Windows y sale una pantalla azul.";
        }
        else
        {
            windows = true;
            if (e.Es("pc.ram1", "danada") || e.Es("pc.ram2", "danada")) { p.Add("Windows inicia..."); p.Add("(a los minutos) Pantalla azul: MEMORY_MANAGEMENT"); resumen = "Windows inicia pero al rato sale una pantalla azul de memoria."; windows = false; }
            else if (temp >= 85) { p.Add("Windows inicia. El ventilador suena muy fuerte y todo va lento."); resumen = $"Windows inicia, pero el procesador está a {temp} °C y baja su velocidad."; }
            else if (e.Es("pc.disco", "fallando")) { p.Add("Windows inicia lentísimo. Se oyen clics del disco."); resumen = "Windows inicia muy lento y con avisos del disco."; }
            else if (e.Es("pc.bios.fecha", "reiniciada")) { p.Add("Windows inicia. La hora dice 01/01/2000."); resumen = "Windows inicia con la fecha equivocada (las páginas web dan error de certificado)."; }
            else if (RamDetectada(e) < RamInstalada(e)) { p.Add($"Windows inicia con {RamDetectada(e)} GB de memoria."); resumen = $"Windows inicia, pero solo ve {RamDetectada(e)} de {RamInstalada(e)} GB de memoria."; }
            else { p.Add("Windows inicia normalmente. Escritorio listo."); resumen = "Arranca normalmente hasta el escritorio de Windows."; }
        }
        if (!video) resumen += " (El monitor dice «Sin señal»: no le llega imagen.)";
        return new(true, true, "1 corto", video, video ? p : new List<string> { "Sin señal" }, windows, false, resumen);
    }

    /// <summary>Diagnóstico de memoria del banco (arranca desde un USB de pruebas).</summary>
    public static string TestMemoria(EstadoEquipo e)
    {
        if (!Enciende(e)) return "La computadora no enciende.";
        if (!HayRam(e)) return "No se puede correr: la placa no detecta memoria.";
        var sb = new StringBuilder("Diagnóstico de memoria (4 pasadas)\n");
        foreach (var (slot, k) in new[] { ("1", "pc.ram1"), ("2", "pc.ram2") })
            sb.Append($"  Slot {slot}: " + e[k] switch
            {
                "ok" => $"{e["pc.ram.gb"]} GB · 0 errores",
                "danada" => $"{e["pc.ram.gb"]} GB · 1.284 ERRORES",
                "mal_asentada" => "no detectado (¿bien puesta?)",
                _ => "vacío",
            } + "\n");
        return sb.ToString().TrimEnd();
    }

    public static string ProbarFuente(EstadoEquipo e) =>
        e.Es("pc.fuente", "ok") ? "Probador de fuentes: +12 V 12,1 · +5 V 5,02 · +3,3 V 3,31 · PG 320 ms → FUENTE OK" : "Probador de fuentes: +12 V — · +5 V — · +3,3 V — · PG — → SIN VOLTAJE: la fuente no funciona";

    public static string Smart(EstadoEquipo e) => !DiscoVisible(e) ? "No hay disco conectado." : e["pc.disco"] switch
    {
        "fallando" => "S.M.A.R.T.: MALO · Sectores reasignados: 2.140 · Pendientes: 312 · Recomendación: copiar los datos y cambiar el disco YA.",
        _ => $"S.M.A.R.T.: BUENO · {(e["pc.disco.tipo"] == "ssd" ? "Vida útil restante 96 %" : "0 sectores reasignados")}",
    };

    public List<string> Problemas(EstadoEquipo e)
    {
        var r = new List<string>();
        var a = Encender(e);
        if (!a.Luces) r.Add("La computadora no enciende.");
        else if (!a.Video) r.Add("El monitor no recibe imagen.");
        if (a.Luces && !a.Windows) r.Add("No llega al escritorio de Windows: " + a.Resumen);
        if (Temperatura(e) >= 80) r.Add($"El procesador está muy caliente ({Temperatura(e)} °C).");
        if (Enciende(e) && HayRam(e) && RamDetectada(e) < RamInstalada(e)) r.Add($"Solo detecta {RamDetectada(e)} de {RamInstalada(e)} GB de memoria.");
        if (e.Es("pc.ram1", "danada") || e.Es("pc.ram2", "danada")) r.Add("Hay un módulo de memoria con errores.");
        if (e.Es("pc.disco", "fallando")) r.Add("El disco está fallando (S.M.A.R.T.).");
        if (e.Es("pc.pila", "agotada")) r.Add("La pila de la placa está agotada.");
        if (e.Es("pc.bios.fecha", "reiniciada")) r.Add("La fecha de la BIOS es incorrecta.");
        if (e.Es("pc.disipador", "quitado")) r.Add("Falta montar el disipador del procesador.");
        if (e.Es("pc.tapa", "abierta")) r.Add("Falta cerrar la tapa lateral.");
        if (!e.Es("pc.corriente", "conectado")) r.Add("Falta volver a enchufar la computadora.");
        return r.Distinct().ToList();
    }

    public string? Calcular(string nombre, EstadoEquipo e) => nombre switch
    {
        "pc_bios" => LlegaBios(e) ? "si" : "no",
        "pc_windows" => Encender(e).Windows ? "si" : "no",
        _ => null,
    };

    public bool Regla(string regla, string valor, EstadoEquipo e) => false;

    public string Especial(string especial, EstadoEquipo e, IReadOnlyDictionary<string, string> p)
    {
        var slot = p.GetValueOrDefault("slot", "1");
        var k = "pc.ram" + slot;
        switch (especial)
        {
            case "reasentar_ram":
                switch (e[k])
                {
                    case "mal_asentada": e[k] = "ok"; return $"Sacaste la memoria del slot {slot}, limpiaste los contactos y la volviste a poner hasta que trabaron las pestañas.";
                    case "ok": return $"La memoria del slot {slot} ya estaba bien puesta. La volviste a trabar por si acaso.";
                    case "danada": return $"Volviste a poner la memoria del slot {slot}. Por fuera se ve bien.";
                    default: return $"El slot {slot} está vacío.";
                }
            case "cambiar_ram":
                var antes = e[k];
                e[k] = "ok";
                return antes == "ok" ? $"Cambiaste la memoria del slot {slot}. La anterior funcionaba bien: queda de repuesto." : $"Pusiste una memoria nueva de {e["pc.ram.gb"]} GB en el slot {slot}.";
            case "limpiar":
                if (e.Es("pc.ventilador", "polvo")) { e["pc.ventilador"] = "ok"; return "Soplaste el disipador y el ventilador: salió una nube de polvo gris. Ahora el aire pasa bien."; }
                return "Limpiaste el polvo. No había mucho.";
            case "bios_fecha":
                e["pc.bios.fecha"] = "ok";
                return e.Es("pc.pila", "agotada")
                    ? "Pusiste la fecha y hora correctas. (Ojo: con la pila agotada se volverá a borrar al desenchufar.)"
                    : "Pusiste la fecha y hora correctas y guardaste la configuración (F10).";
        }
        return "";
    }

    /// <summary>Con la pila agotada, la BIOS olvida la fecha cada vez que se desenchufa.</summary>
    public void Despues(EstadoEquipo e)
    {
        if (e.Es("pc.pila", "agotada") && !e.Es("pc.corriente", "conectado")) e["pc.bios.fecha"] = "reiniciada";
    }
}
