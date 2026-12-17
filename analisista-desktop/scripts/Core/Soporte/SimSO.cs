using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Analisista.Core.Soporte;

/// <summary>
/// Simula el sistema operativo de la PC de un empleado, atendida por asistencia remota: espacio en disco,
/// programas de inicio, actualizaciones (y su servicio), perfil de usuario, controlador de video, programas
/// que no responden, distribución del teclado y permisos de la cuenta. Es un sistema genérico (sin marca).
/// </summary>
public sealed class SimSO : ISimulador
{
    public string Tipo => "so";

    /// <summary>Programas que arrancan con el sistema: clave, nombre, ¿hace falta?</summary>
    public static readonly (string clave, string nombre, bool necesario)[] Inicio =
    {
        ("antivirus", "Antivirus de la empresa", true),
        ("sincro", "Sincronización de archivos de la empresa", true),
        ("cupones", "Ofertas y cupones Plus", false),
        ("barra", "Barra de búsqueda gratis", false),
        ("juego", "Lanzador de juegos", false),
        ("musica", "Reproductor de música (ayudante)", false),
    };

    public void Preparar(EstadoEquipo e) { }

    public static double Libre(EstadoEquipo e) => double.Parse(e["so.libre"] == "" ? "0" : e["so.libre"], CultureInfo.InvariantCulture);
    public static int Basura(EstadoEquipo e) => Inicio.Count(p => !p.necesario && e.Es("ini." + p.clave, "si"));
    public static int Arranque(EstadoEquipo e) => 35 + Basura(e) * 70 + (Libre(e) < 2 ? 60 : 0);   // segundos

    public List<string> Problemas(EstadoEquipo e)
    {
        var r = new List<string>();
        var libre = Libre(e);
        if (libre < 5) r.Add($"El disco C: tiene solo {libre.ToString("0.#", CultureInfo.InvariantCulture)} GB libres: todo va lento y no se puede guardar.");
        if (Basura(e) > 0) r.Add($"{Basura(e)} programas innecesarios arrancan con el sistema: el inicio tarda {Arranque(e) / 60} min.");
        if (e.Es("ini.antivirus", "no")) r.Add("El antivirus ya no arranca con el sistema: la PC quedó desprotegida.");
        if (e.Es("ini.sincro", "no")) r.Add("La sincronización de archivos ya no arranca: los documentos no se respaldan.");
        if (e.Es("so.actualizacion", "pendiente")) r.Add("Hay una actualización instalada a medias que espera un reinicio.");
        if (e.Es("so.actualizacion", "atascada")) r.Add("Las actualizaciones están trabadas en 0 % (caché dañada).");
        if (!e.Es("so.svc.update", "iniciado")) r.Add("El servicio de actualizaciones está detenido: la PC no recibirá parches.");
        if (e.Es("so.perfil", "temporal") || e.Es("so.perfil", "reparado")) r.Add("La persona entró con un perfil temporal: no ve sus archivos ni su escritorio.");
        if (e.Es("so.video", "generico")) r.Add("La pantalla usa el controlador genérico: resolución baja y borrosa.");
        if (e.Es("so.app", "colgada")) r.Add("La hoja de cálculo no responde.");
        if (!e.Es("so.teclado", "es")) r.Add("El teclado está en inglés: la @ y la ñ no salen donde deberían.");
        if (e.Es("so.admin", "si")) r.Add("La cuenta de la persona tiene permisos de administrador (riesgo de seguridad).");
        if (e.Es("so.pdf", "no")) r.Add("Falta el lector de PDF que la persona necesita.");
        return r;
    }

    public string? Calcular(string nombre, EstadoEquipo e) => nombre switch
    {
        "so_libre" => Libre(e).ToString("0.#", CultureInfo.InvariantCulture),
        "so_basura" => Basura(e).ToString(CultureInfo.InvariantCulture),
        _ => null,
    };

    public bool Regla(string regla, string valor, EstadoEquipo e) => false;

    public string Especial(string especial, EstadoEquipo e, IReadOnlyDictionary<string, string> p)
    {
        var inv = CultureInfo.InvariantCulture;
        switch (especial)
        {
            case "limpiar":
            {
                var temp = double.Parse(e["so.temp"], inv);
                if (temp < 0.5) return "El liberador de espacio no encontró nada importante que borrar.";
                e["so.libre"] = (Libre(e) + temp - 0.3).ToString("0.#", inv);
                e["so.temp"] = "0.3";
                return $"Se borraron {(temp - 0.3).ToString("0.#", inv)} GB de archivos temporales, papelera y caché. Ahora hay {e["so.libre"]} GB libres en C:.";
            }
            case "reiniciar":
            {
                var notas = new List<string>();
                if (e.Es("so.actualizacion", "pendiente")) { e["so.actualizacion"] = "ok"; notas.Add("terminó de instalar la actualización"); }
                if (e.Es("so.perfil", "reparado")) { e["so.perfil"] = "ok"; notas.Add("la persona entró con su perfil de siempre"); }
                if (e.Es("so.app", "colgada")) { e["so.app"] = "ok"; notas.Add("la hoja de cálculo se cerró (se perdió lo no guardado)"); }
                if (e.Es("so.perfil", "temporal")) notas.Add("pero volvió a entrar con un perfil temporal");
                return $"La PC se reinició en {Arranque(e)} s" + (notas.Count > 0 ? ": " + string.Join("; ", notas) + "." : ".");
            }
            case "inicio":
            {
                var prog = Inicio.FirstOrDefault(x => x.clave == p.GetValueOrDefault("programa", ""));
                if (prog.clave is null) return "Ese programa no está en la lista de inicio.";
                var valor = p.GetValueOrDefault("valor", "no");
                e["ini." + prog.clave] = valor;
                return $"«{prog.nombre}» {(valor == "si" ? "arrancará" : "ya no arrancará")} con el sistema." + (!prog.necesario || valor == "si" ? "" : " Ojo: es un programa de la empresa que hace falta.");
            }
            case "finalizar":
                if (!e.Es("so.app", "colgada")) return "No hay programas que no respondan.";
                e["so.app"] = "ok";
                return "Finalizaste la hoja de cálculo. Al abrirla otra vez, ofreció recuperar el archivo autoguardado hace 2 minutos.";
            case "borrar_cache":
                if (e.Es("so.actualizacion", "atascada")) { e["so.actualizacion"] = "lista"; return "Se borró la carpeta de descargas de actualizaciones (caché dañada). Inicia de nuevo el servicio y busca actualizaciones."; }
                return "Se borró la caché de actualizaciones (no estaba dañada).";
            case "buscar_actualizaciones":
                if (!e.Es("so.svc.update", "iniciado")) return "No se pueden buscar actualizaciones: el servicio está detenido.";
                if (e.Es("so.actualizacion", "atascada")) return "Descargando actualizaciones… 0 %… 0 %… (sigue trabado en 0 %)";
                if (e.Es("so.actualizacion", "lista")) { e["so.actualizacion"] = "pendiente"; return "Se descargaron e instalaron las actualizaciones. Falta reiniciar para terminar."; }
                return e.Es("so.actualizacion", "pendiente") ? "Hay una actualización que espera un reinicio." : "El sistema está al día.";
            case "reparar_perfil":
                if (!e.Es("so.perfil", "temporal")) return "El perfil de la persona está bien.";
                e["so.perfil"] = "reparado";
                return "Restauraste la entrada del perfil en el registro (la que terminaba en .bak). Al iniciar sesión de nuevo debería cargar su perfil.";
        }
        return "";
    }

    /// <summary>Visor de eventos del sistema: lo que dejó anotado el propio sistema operativo (de lo más nuevo a lo más viejo).</summary>
    public static List<string> Eventos(EstadoEquipo e)
    {
        var inv = CultureInfo.InvariantCulture;
        var r = new List<string>();
        if (e.Es("so.app", "colgada")) r.Add("08:52  Error        Aplicación: «Hoja de cálculo» dejó de interactuar con el sistema (archivo ventas_2025.xlsx, 480 MB).");
        if (e.Es("so.perfil", "temporal")) r.Add("08:31  Error        Perfil de usuario: no se pudo cargar el perfil. Se inició sesión con un perfil TEMPORAL. (La entrada del registro terminada en .bak apunta a la carpeta correcta.)");
        if (Libre(e) < 5) r.Add($"08:30  Advertencia  Disco: el volumen C: tiene poco espacio ({Libre(e).ToString("0.#", inv)} GB libres). Temporales y papelera: {e["so.temp"]} GB.");
        if (Basura(e) > 0) r.Add($"08:30  Advertencia  Rendimiento del arranque: el inicio tardó {Arranque(e)} s. Programas de inicio que más demoran: " + string.Join(", ", Inicio.Where(p => !p.necesario && e.Es("ini." + p.clave, "si")).Select(p => p.nombre)) + ".");
        if (e.Es("so.actualizacion", "atascada")) r.Add("08:15  Error        Actualizaciones: error UPD-0002, un archivo de la caché de descargas está dañado. La descarga se reintenta y queda en 0 %.");
        if (e.Es("so.actualizacion", "pendiente")) r.Add("07:58  Información  Actualizaciones: la instalación se completará al reiniciar (pendiente desde hace 7 días).");
        if (!e.Es("so.svc.update", "iniciado")) r.Add("07:50  Advertencia  El servicio «Actualizaciones del sistema» está detenido.");
        if (e.Es("so.video", "generico")) r.Add("Ayer   Información  Pantalla: se instaló el «Controlador básico de pantalla» (reemplaza al del fabricante).");
        if (!e.Es("so.teclado", "es")) r.Add("Ayer   Información  Idioma de entrada cambiado a «Inglés (EE. UU.)» con el atajo Alt+Mayús.");
        if (e.Es("so.pdf", "no")) r.Add("Ayer   Advertencia  Instalador «lector_pdf_gratis.exe» bloqueado: requiere permisos de administrador.");
        if (e.Es("so.admin", "si")) r.Add("Ahora  Advertencia  Seguridad: la cuenta del empleado fue agregada al grupo Administradores.");
        r.Add("07:45  Información  El sistema se inició correctamente.");
        return r;
    }
}
