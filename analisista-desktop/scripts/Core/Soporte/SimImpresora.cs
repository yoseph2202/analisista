using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Analisista.Core.Soporte;

/// <summary>
/// Simula una impresora láser multifunción y la computadora que le manda trabajos: papel, atascos por zona,
/// puertas, cartucho (nivel, mal colocado, cinta de sellado), conexión por red o USB, IP, y del lado de la PC:
/// puerto, controlador, servicio de cola de impresión, trabajos trabados, pausa e impresora predeterminada.
/// </summary>
public sealed class SimImpresora : ISimulador
{
    public string Tipo => "impresora";

    public void Preparar(EstadoEquipo e)
    {
        if (e["pc.puerto"] is "" or "{puerto}") e["pc.puerto"] = e["imp.conexion"] == "usb" ? "USB001" : e["imp.ip"];
    }

    public enum Hoja { Ninguna, Bien, Tenue, EnBlanco, Simbolos, Pdf }
    public sealed record Impresion(Hoja Hoja, string Mensaje);

    public static string ZonaTexto(string z) => z switch { "bandeja" => "bandeja 1", "interior" => "interior (detrás del tóner)", "trasera" => "tapa trasera", _ => z };

    /// <summary>Lo que muestra la pantallita de la impresora.</summary>
    public static string Panel(EstadoEquipo e)
    {
        if (!e.Es("imp.encendida", "si")) return "";
        if (!e.Es("imp.atasco", "ninguno")) return $"Atasco de papel: {ZonaTexto(e["imp.atasco"])}";
        if (e.Es("imp.puerta", "abierta")) return "Cierre la puerta delantera";
        if (e.Es("imp.trasera", "abierta")) return "Cierre la tapa trasera";
        if (e.Es("imp.bandeja", "abierta")) return "Cierre la bandeja 1";
        if (e.Es("imp.toner.estado", "ausente")) return "Instale el cartucho de tóner";
        if (e.Es("imp.toner.estado", "mal_colocado")) return "Error de tóner: vuelva a colocar el cartucho";
        if (e.Int("imp.papel") <= 0) return "Cargue papel A4 en la bandeja 1";
        if (e.Int("imp.toner") < 15) return $"Tóner bajo ({e.Int("imp.toner")} %) · Lista";
        return "Lista";
    }

    public static bool Lista(EstadoEquipo e) { var p = Panel(e); return p == "Lista" || p.EndsWith("· Lista"); }

    /// <summary>Luces del panel: lista (verde), atención (ámbar), tóner (ámbar).</summary>
    public static (string lista, string atencion, string toner) Luces(EstadoEquipo e)
    {
        if (!e.Es("imp.encendida", "si")) return ("apagado", "apagado", "apagado");
        var lista = Lista(e);
        var errToner = e["imp.toner.estado"] is "ausente" or "mal_colocado" || e.Int("imp.toner") < 15;
        return (lista ? "verde" : "apagado", lista ? "apagado" : "parpadeo", errToner ? "ambar" : "apagado");
    }

    public static string InfoRed(EstadoEquipo e)
    {
        if (e["imp.conexion"] == "usb") return $"Conexión: USB directa a la PC\nCable USB: {e["imp.cable.usb"]}";
        var enlace = e.Es("imp.cable.red", "conectado") ? "100 Mbps, dúplex completo" : "SIN ENLACE (cable desconectado)";
        return $"Conexión: red cableada\nEnlace: {enlace}\nDirección IP: {e["imp.ip"]}\nMáscara: {e["imp.mascara"]}\nPuerta de enlace: {e["imp.gateway"]}";
    }

    /// <summary>¿La PC le puede mandar trabajos a la impresora (llega al puerto configurado)?</summary>
    public static bool Alcanzable(EstadoEquipo e)
    {
        if (!e.Es("imp.encendida", "si")) return false;
        if (e["imp.conexion"] == "usb") return e.Es("imp.cable.usb", "conectado") && e["pc.puerto"] == "USB001";
        var subred = e["red.subred"];
        return e.Es("imp.cable.red", "conectado") && Ip.Normal(e["pc.puerto"]) == Ip.Normal(e["imp.ip"])
               && (subred == "" || Ip.MismaRed(e["imp.ip"], "255.255.255.0", subred + ".1"));
    }

    /// <summary>Hoja que sale con la mecánica y el tóner actuales (sin pasar por la PC).</summary>
    static Impresion HojaFisica(EstadoEquipo e)
    {
        if (e.Es("imp.toner.estado", "sello")) return new(Hoja.EnBlanco, "La hoja salió totalmente en blanco.");
        if (e.Int("imp.toner") < 8) return new(Hoja.Tenue, "La hoja salió casi en blanco, con rayas claras: no hay tóner suficiente.");
        if (e.Int("imp.toner") < 15) return new(Hoja.Tenue, "La hoja se lee, pero clarita: el tóner está por acabarse.");
        return new(Hoja.Bien, "La hoja salió bien: texto negro y nítido.");
    }

    /// <summary>Página de configuración impresa desde el panel (no usa la PC).</summary>
    public static Impresion PaginaDePrueba(EstadoEquipo e)
    {
        if (!e.Es("imp.encendida", "si")) return new(Hoja.Ninguna, "La impresora está apagada.");
        if (!Lista(e)) return new(Hoja.Ninguna, "La impresora no puede imprimir: " + Panel(e) + ".");
        var h = HojaFisica(e);
        return h.Hoja == Hoja.Bien ? h with { Mensaje = "Salió la página de configuración. " + InfoRed(e).Replace("\n", " · ") } : h;
    }

    /// <summary>Imprimir un documento desde la PC de quien reportó.</summary>
    public static Impresion ImprimirDesdePc(EstadoEquipo e)
    {
        if (!e.Es("pc.spooler", "iniciado")) return new(Hoja.Ninguna, "Windows: «El servicio de cola de impresión local no se está ejecutando».");
        if (!e.Es("pc.predeterminada", "si")) return new(Hoja.Pdf, "Se abrió «Guardar como PDF»: la impresora predeterminada es «Microsoft Print to PDF».");
        if (e.Es("pc.pausada", "si")) return new(Hoja.Ninguna, "El documento quedó en la cola: la impresora está «En pausa» en esta PC.");
        if (e.Es("pc.cola", "atascada")) return new(Hoja.Ninguna, "El documento quedó «En cola» detrás de un trabajo con error.");
        if (!Alcanzable(e)) return new(Hoja.Ninguna, "Windows: «La impresora está sin conexión». El trabajo espera en la cola.");
        if (!Lista(e)) return new(Hoja.Ninguna, "El trabajo llegó, pero la impresora muestra: " + Panel(e) + ".");
        if (e.Es("pc.driver", "otro_modelo")) return new(Hoja.Simbolos, "Salieron hojas llenas de símbolos sin sentido (@PJL ENTER... %-12345X).");
        return HojaFisica(e);
    }

    /// <summary>La cola de impresión de la PC.</summary>
    public static List<string> Cola(EstadoEquipo e)
    {
        var l = new List<string>();
        if (!e.Es("pc.spooler", "iniciado")) { l.Add("(No se puede abrir la cola: el servicio «Cola de impresión» está detenido.)"); return l; }
        var estado = e.Es("pc.pausada", "si") ? "En pausa" : !Alcanzable(e) ? "Sin conexión" : !Lista(e) ? "Error: " + Panel(e) : "Lista";
        l.Add($"Impresora: Láser multifunción · {estado}");
        if (e.Es("pc.cola", "atascada")) l.Add("1. Informe_anual_final_v7.pdf — 214 MB — Error · Imprimiendo");
        l.Add($"{l.Count}. Reporte_ventas.xlsx — 84 KB — {(e.Es("pc.cola", "atascada") || estado != "Lista" ? "En cola" : "Impreso")}");
        return l;
    }

    public static string Controlador(EstadoEquipo e) => e["pc.driver"] switch
    {
        "correcto" => "Controlador del fabricante para este modelo (PCL6)",
        "generico" => "Controlador genérico «Microsoft IPP Class Driver»",
        _ => "Controlador de OTRO modelo de impresora (PostScript de otra marca)",
    };

    public List<string> Problemas(EstadoEquipo e)
    {
        var r = new List<string>();
        if (!e.Es("imp.encendida", "si")) r.Add("La impresora está apagada.");
        else if (!Lista(e)) r.Add("La impresora muestra: " + Panel(e) + ".");
        if (e.Int("imp.toner") < 15 && !e.Es("imp.toner.estado", "ausente")) r.Add("El tóner está casi vacío: las hojas salen tenues.");
        if (e.Es("imp.toner.estado", "sello")) r.Add("El cartucho tiene puesta la cinta de sellado: las hojas salen en blanco.");
        var h = ImprimirDesdePc(e);
        if (h.Hoja != Hoja.Bien && h.Hoja != Hoja.Tenue && h.Hoja != Hoja.EnBlanco) r.Add("Desde la PC no se puede imprimir: " + h.Mensaje);
        if (e.Es("pc.driver", "generico")) r.Add("La PC usa un controlador genérico (sin las funciones del modelo).");
        return r.Distinct().ToList();
    }

    public string? Calcular(string nombre, EstadoEquipo e) => nombre switch
    {
        "imp_alcanzable" => Alcanzable(e) ? "si" : "no",
        "imp_lista" => Lista(e) ? "si" : "no",
        _ => null,
    };

    public bool Regla(string regla, string valor, EstadoEquipo e) => regla == "ip" && Ip.Valida(valor);

    public string Especial(string especial, EstadoEquipo e, IReadOnlyDictionary<string, string> p)
    {
        switch (especial)
        {
            case "retirar_atasco":
            {
                var zona = p.GetValueOrDefault("zona", "");
                var acceso = zona switch
                {
                    "bandeja" => e.Es("imp.bandeja", "abierta") ? null : "Primero saca la bandeja 1.",
                    "interior" => !e.Es("imp.puerta", "abierta") ? "Primero abre la puerta delantera." : !e.Es("imp.toner.estado", "ausente") ? "El cartucho tapa el paso: sácalo primero." : null,
                    "trasera" => e.Es("imp.trasera", "abierta") ? null : "Primero abre la tapa trasera.",
                    _ => "Esa zona no existe.",
                };
                if (acceso is not null) return acceso;
                if (e["imp.atasco"] == zona)
                {
                    e["imp.atasco"] = "ninguno";
                    return $"Sacaste una hoja arrugada de la {ZonaTexto(zona)}. Tirando despacio y con las dos manos, salió entera.";
                }
                return $"Revisaste la {ZonaTexto(zona)}: no hay papel atascado aquí.";
            }
            case "sacar_toner":
                e["imp.toner.guardado"] = e["imp.toner.estado"];
                e["imp.toner.estado"] = "ausente";
                return e["imp.toner.guardado"] == "sello"
                    ? "Sacaste el cartucho. Tiene una cinta naranja que sale por un costado."
                    : $"Sacaste el cartucho (le queda {e.Int("imp.toner")} % de tóner).";
            case "poner_toner":
            {
                var antes = e["imp.toner.guardado"];
                e["imp.toner.estado"] = antes == "mal_colocado" ? "ok" : antes;
                e["imp.toner.guardado"] = "";
                return antes == "mal_colocado" ? "Pusiste el cartucho hasta escuchar el clic. Ahora quedó bien encajado." : "Volviste a poner el cartucho hasta escuchar el clic.";
            }
            case "quitar_sello":
                return "Tiraste de la cinta de sellado: salió completa (unos 50 cm).";
        }
        return "";
    }
}
