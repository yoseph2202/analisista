using System;
using System.Collections.Generic;
using System.Linq;
using Analisista.Core;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Autoload "Juego": datos de los casos, partida guardada y servicios compartidos.
/// Guarda en user:// (en Windows: %APPDATA%\Analisista), nunca en la carpeta de instalación.
/// </summary>
public partial class Juego : Node
{
    public static Juego I { get; private set; } = null!;

    public List<Caso> Casos { get; private set; } = new();
    public Estado E { get; private set; } = new();
    public Dictionary<string, string> Csv { get; } = new();
    /// <summary>Fase 8: árbol de habilidades (data/habilidades.json).</summary>
    public CatalogoHabilidades Arbol { get; private set; } = new();
    public PythonBridge Python { get; private set; } = null!;
    public Graficos Graficos { get; private set; } = null!;

    [Signal] public delegate void MarcadorCambioEventHandler();

    /// <summary>Con --prueba se usa otra partida, que se borra al empezar, para no tocar la real.</summary>
    static readonly bool EsPrueba = OS.GetCmdlineUserArgs().Contains("--prueba");
    static readonly string RutaPartida = EsPrueba ? "user://prueba-partida.json" : "user://partida.json";

    public override void _EnterTree()
    {
        I = this;
        Entradas.Registrar();
        Casos = RepositorioCasos.Leer(LeerTexto("res://data/cases.json"));
        foreach (var c in Casos) Csv[c.Archivo] = LeerTexto("res://data/csv/" + c.Archivo);
        Arbol = CatalogoHabilidades.Leer(LeerTexto("res://data/habilidades.json"));
        if (EsPrueba && FileAccess.FileExists(RutaPartida)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(RutaPartida));
        Cargar();
        Graficos = new Graficos();
        if (!EsPrueba) Graficos.Cargar();
        Python = new PythonBridge { Name = "PythonBridge" };
        AddChild(Python);
    }

    public static string LeerTexto(string ruta)
    {
        using var f = FileAccess.Open(ruta, FileAccess.ModeFlags.Read) ?? throw new InvalidOperationException($"No pude abrir {ruta}: {FileAccess.GetOpenError()}");
        return f.GetAsText();
    }

    public Caso CasoActual => Casos.Find(c => c.Id == E.Actual) ?? Casos[0];
    public Caso? Pendiente => E.Pendiente(Casos);

    void Cargar()
    {
        if (!FileAccess.FileExists(RutaPartida)) return;
        try { E = Estado.DesdeJson(LeerTexto(RutaPartida)); }
        catch (Exception ex)
        {
            // Partida dañada: se guarda una copia y se empieza de cero, sin cerrar el juego
            GD.PushWarning($"No pude leer la partida: {ex.Message}");
            DirAccess.CopyAbsolute(ProjectSettings.GlobalizePath(RutaPartida), ProjectSettings.GlobalizePath("user://partida-danada.json"));
            E = new Estado();
        }
    }

    /// <summary>Guarda de forma atómica: escribe un archivo temporal y luego lo renombra.</summary>
    public void Guardar()
    {
        var tmp = RutaPartida + ".tmp";
        using (var f = FileAccess.Open(tmp, FileAccess.ModeFlags.Write))
        {
            if (f is null) { GD.PushWarning("No pude guardar la partida"); return; }
            f.StoreString(E.AJson());
        }
        var dir = DirAccess.Open("user://");
        dir?.Rename(tmp.Replace("user://", ""), RutaPartida.Replace("user://", ""));
        EmitSignal(SignalName.MarcadorCambio);
    }

    /// <summary>Importa progreso exportado del juego HTML o de otra partida nativa.</summary>
    public string? Importar(string rutaAbsoluta)
    {
        try
        {
            E = Estado.DesdeJson(System.IO.File.ReadAllText(rutaAbsoluta));
            Guardar();
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }

    public void EmpezarDeCero()
    {
        E = new Estado();
        Guardar();
    }

    public void DarBono(string clave, int puntos)
    {
        if (E.Bono(clave, puntos)) Guardar();
    }

    /// <summary>Nivel de una habilidad del árbol (0 = no la tiene).</summary>
    public int Hab(string id) => E.Nivel(id);
    /// <summary>Valor del nivel actual de una habilidad (por ejemplo 0.2 = 20 %).</summary>
    public double ValorHab(string id) => Habilidades.Valor(E, Arbol, id);
    public int PuntosHabilidad => Habilidades.Disponibles(E, Casos);

    public string NombreJugador => E.Jugador?.Nombre ?? "";
    public string Cargo => Puntaje.Cargos[Puntaje.CargoDe(E.Total())].Nombre;
}
