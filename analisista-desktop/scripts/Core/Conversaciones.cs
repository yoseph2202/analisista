using System.Collections.Generic;
using System.Linq;

namespace Analisista.Core;

public sealed record Linea(string Quien, string Texto);

public sealed class Conversacion
{
    public enum Accion { Nada, EntregarTicket, AbrirComputadora }
    public List<Linea> Lineas { get; init; } = new();
    public Accion AlTerminar { get; init; } = Accion.Nada;
    public int CasoId { get; init; }
    public static Conversacion Yo(string t) => new() { Lineas = { new("yo", t) } };
}

/// <summary>Lo que dicen las personas de la oficina (interactuar() y usar() del HTML).</summary>
public static class Conversaciones
{
    public static readonly Dictionary<string, string> Acciones = new()
    {
        ["carla"] = "Hablar con Carla", ["diego"] = "Hablar con Diego", ["pc"] = "Sentarme en mi computadora",
        ["cafe"] = "Tomar un café", ["pizarra"] = "Mirar la pizarra", ["rosa"] = "Saludar a Rosa", ["luis"] = "Saludar a Luis",
        ["ana"] = "Saludar a Ana", ["agua"] = "Servirme agua", ["servidor"] = "Revisar el servidor", ["router"] = "Revisar el router de internet",
        // Fase 7
        ["patricia"] = "Hablar con Patricia", ["marco"] = "Hablar con Marco", ["julio"] = "Hablar con Julio",
        ["banco_pc"] = "Usar el banco de pruebas", ["impresora_soporte"] = "Revisar la impresora", ["impresora_datos"] = "Revisar la impresora",
        ["rack_red"] = "Revisar el rack de red", ["modem_isp"] = "Mirar el equipo del proveedor", ["almacen"] = "Ver el almacén de repuestos",
        ["tablero"] = "Mirar el tablero de tickets", ["en_obras"] = "Mirar la puerta",
        ["ascensor"] = "Subir al piso 4", ["ascensor4"] = "Bajar al piso 3",
        ["valeria"] = "Hablar con Valeria", ["andres"] = "Hablar con Andrés", ["elena"] = "Hablar con la gerente",
        ["sprint"] = "Mirar el tablero del sprint", ["soc_muro"] = "Mirar el muro de monitoreo", ["firewall"] = "Mirar el firewall",
        ["indicadores"] = "Mirar los indicadores", ["reunion"] = "Mirar la pantalla de la sala",
        ["dev_puesto"] = "Sentarme en el puesto de desarrollo", ["milagros"] = "Hablar con Milagros", ["visitas"] = "Mirar el libro de visitas", ["inventario"] = "Revisar pedidos e inventario", ["soc_consola"] = "Usar la consola del SOC", ["servidor_linux"] = "Conectarme al servidor Linux",
    };

    public static readonly Dictionary<string, string> Nombres = new()
    {
        ["carla"] = "Carla", ["diego"] = "Diego", ["rosa"] = "Rosa", ["luis"] = "Luis", ["ana"] = "Ana",
        ["patricia"] = "Patricia", ["marco"] = "Marco", ["julio"] = "Julio",
        ["valeria"] = "Valeria", ["andres"] = "Andrés", ["elena"] = "Elena", ["milagros"] = "Milagros",
    };

    public static Conversacion? Interactuar(string k, Estado e, IReadOnlyList<Caso> casos)
    {
        var c = e.Pendiente(casos);
        var s = c is null ? null : e.Est(c.Id);
        var n = e.Jugador?.Nombre ?? "";
        switch (k)
        {
            case "carla":
                if (c is null)
                    return new() { Lineas = { new("carla", $"¡{n}, terminaste todo el primer bloque! Estoy muy orgullosa. Pronto te llegarán casos nuevos."), new("carla", "Mientras tanto, puedes repasar cualquier caso desde tu computadora.") } };
                if (!s!.Ticket)
                    return new()
                    {
                        Lineas =
                        {
                            new("carla", c.Id == 1 ? $"¡Hola, {n}! Qué bueno tenerte en el equipo. Te tengo tu primer ticket." : $"{n}, llegó un ticket nuevo. Se llama \"{c.Titulo}\"."),
                            new("carla", c.Ticket),
                            new("carla", "En tu computadora, Dato, el asistente, te va a explicar todo lo que necesitas. ¡Ve cuando quieras!"),
                        },
                        AlTerminar = Conversacion.Accion.EntregarTicket, CasoId = c.Id
                    };
                return new() { Lineas = { new("carla", $"¿Cómo vas con \"{c.Titulo}\"? Sin apuro: equivocarse es parte de aprender.") } };
            case "diego":
                if (c is null) return new() { Lineas = { new("diego", "¡Lo hiciste muy bien! Cuando lleguen casos nuevos, aquí estaré para explicarte.") } };
                if (!s!.Ticket) return new() { Lineas = { new("diego", $"¡Hola, {n}! Creo que Carla te está buscando. Habla con ella primero y luego vienes.") } };
                return new() { Lineas = { new("diego", $"¿Ya tienes \"{c.Titulo}\"? En tu computadora te espera Dato, el asistente. Te va a explicar paso a paso todo lo que necesitas."), new("diego", "Y si te trabas, no pasa nada: a todos nos pasó al principio.") } };
            case "pc":
                if (c is not null && !s!.Ticket) return Conversacion.Yo("Mejor hablo primero con Carla para saber qué tengo que hacer.");
                return new() { AlTerminar = Conversacion.Accion.AbrirComputadora, CasoId = c?.Id ?? e.Actual };
            case "cafe": return Conversacion.Yo("Un café y sigo con energía. Los datos no se analizan solos.");
            case "pizarra":
                var hechos = casos.Count(x => e.Est(x.Id).Hecho);
                return Conversacion.Yo($"La pizarra dice: \"Casos del primer bloque: {hechos} de {casos.Count} resueltos\". {(hechos == casos.Count ? "¡Están todos!" : "Vamos por el siguiente.")}");
            case "rosa": return Conversacion.Yo("Rosa está concentrada armando un reporte de ventas. Mejor no la interrumpo.");
            case "luis": return Conversacion.Yo("Luis tiene puestos los audífonos. Está en una reunión por videollamada.");
            case "ana": return Conversacion.Yo("\"¡Hola! Si necesitas algo de Excel, me avisas\", me dice Ana con una sonrisa.");
            case "agua": return Conversacion.Yo("Un vaso de agua del bidón. Hay que hidratarse.");
            case "servidor": return Conversacion.Yo("El rack está con todas sus luces en verde. Se escucha el ventilador y el aire acondicionado del cuarto.");
            case "router": return Conversacion.Yo("El router tiene sus cuatro luces en verde. Hay internet.");
            case "patricia": return new() { Lineas = { new("patricia", $"Hola, {n}. Soy Patricia, jefa de soporte técnico. Aquí atendemos todo lo que falla: computadoras, impresoras y la red."), new("patricia", "Cuando tengas un rato libre, date una vuelta. Siempre hay algo que arreglar.") } };
            case "marco": return new() { Lineas = { new("marco", "¡Hola! Soy Marco, técnico de soporte. Antes de cambiar una pieza, primero hay que reproducir la falla. Si no, uno adivina."), new("marco", "Y siempre la pulsera antiestática en el banco, ¿ya?") } };
            case "julio": return new() { Lineas = { new("julio", $"Hola, {n}. Julio, de redes. Desde este rack sale el internet de todo el piso."), new("julio", "Cuando algo no conecta, empieza por lo físico: cable, luces del puerto. Después la configuración.") } };
            case "banco_pc": return Conversacion.Yo("El banco de pruebas: una computadora abierta, multímetro, destornilladores y la alfombra antiestática.");
            case "impresora_soporte": case "impresora_datos": return Conversacion.Yo("La impresora tiene la luz verde encendida. Está lista para imprimir.");
            case "rack_red": return Conversacion.Yo("El rack de red: patch panel, switch central y el router de borde. Todas las luces de los puertos parpadean en verde.");
            case "modem_isp": return Conversacion.Yo("El equipo del proveedor de internet. Llega la fibra y sale un cable hacia nuestro router. No se toca sin avisar a Julio.");
            case "almacen": return Conversacion.Yo("Estantes con repuestos rotulados: memorias RAM, discos, fuentes, tóner, cables de red y un par de switches.");
            case "tablero": return Conversacion.Yo("El tablero de tickets de soporte. Ahí se ve qué está pendiente y qué se resolvió hoy.");
            case "en_obras": return Conversacion.Yo("\"En remodelación\". Pronto abrirán esta parte del piso.");
            case "valeria": return new() { Lineas = { new("valeria", $"¡Hola, {n}! Soy Valeria, líder de desarrollo. Aquí hacemos el portal de clientes y los programas internos."), new("valeria", "Cuando un sistema falla, no basta con reiniciarlo: hay que leer el error, reproducirlo y corregir el código. Pronto te paso casos.") } };
            case "andres": return new() { Lineas = { new("andres", $"Hola, {n}. Andrés, analista del SOC, el centro de operaciones de seguridad."), new("andres", "Vigilamos correos sospechosos, inicios de sesión raros y el firewall. La regla de oro: ante la duda, no hagas clic y avísanos.") } };
            case "elena": return new() { Lineas = { new("elena", $"Buenos días, {n}. Soy Elena Rojas, gerente general de Andes Data."), new("elena", "Me han contado de tu trabajo. Aquí medimos todo con datos: tickets resueltos, tiempos y satisfacción de cada área. Sigue así.") } };
            case "sprint": return Conversacion.Yo("El tablero del sprint 14: tarjetas en «por hacer», «en curso», «en revisión» y «hecho». El portal de clientes sale pronto.");
            case "soc_muro": return Conversacion.Yo("El muro del SOC: un mapa con intentos de ataque bloqueados, alertas abiertas y el tráfico de la red en tiempo real.");
            case "firewall": return Conversacion.Yo("El firewall del piso: todo el tráfico de internet pasa por aquí y se filtra con reglas.");
            case "indicadores": return Conversacion.Yo("Los indicadores de la empresa: tickets por área, tiempos de respuesta y satisfacción.");
            case "reunion": return Conversacion.Yo("La pantalla de la sala de reuniones, con la agenda del día.");
            case "milagros": return new() { Lineas = { new("milagros", $"¡Hola, {n}! Soy Milagros, de recepción. Aquí registramos a las visitas y recibimos los paquetes."), new("milagros", "Si soporte pide repuestos, llegan al almacén de equipos, al otro lado del pasillo.") } };
            case "visitas": return Conversacion.Yo("El libro de visitas: nombre, empresa, hora de entrada y a quién vienen a ver. Cada visita lleva credencial.");
            case "inventario": return Conversacion.Yo("La tablet del almacén: lista de equipos nuevos y de los pedidos que están por llegar.");
            case "servidor_linux": return Conversacion.Yo("El servidor srv-archivos01: guarda las carpetas compartidas, la intranet y la base de datos de reportes. Corre Linux.");
            case "dev_puesto": return Conversacion.Yo("Un puesto libre de Desarrollo, con dos monitores y el editor de código abierto.");
            case "soc_consola": return Conversacion.Yo("La consola de turno del SOC: correo, cuentas, firewall y antivirus en una sola pantalla.");
        }
        return null;
    }

    /// <summary>Texto de "Lo que tengo que hacer ahora" (actualizarObjetivo del HTML).</summary>
    public static string Objetivo(Estado e, IReadOnlyList<Caso> casos, string? extra = null)
    {
        if (!string.IsNullOrEmpty(extra)) return extra;
        var c = e.Pendiente(casos);
        if (c is null) return "Terminé el primer bloque. Puedo repasar casos en mi computadora.";
        return !e.Est(c.Id).Ticket ? "Hablar con Carla para recibir mi próximo ticket" : $"Sentarme en mi computadora y resolver \"{c.Titulo}\"";
    }
}
