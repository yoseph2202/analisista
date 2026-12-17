using System.Text.Json;
using Analisista.Launcher.Actualizacion;

namespace Analisista.Launcher;

/// <summary>
/// Prueba automática sin ventana (GitHub Actions, Windows):
///   Analisista.exe --prueba-actualizacion --fuente=CARPETA [--descargar | --aplicar]
/// Busca en la carpeta (lista firmada), descarga (delta si puede), verifica y, con --aplicar, deja la
/// actualización lista para aplicarse al salir. Escribe un JSON con el resultado.
/// </summary>
public static class PruebaActualizacion
{
    public static async Task<int> Correr(string[] args)
    {
        string? Arg(string n) => args.FirstOrDefault(a => a.StartsWith(n + "="))?.Split('=', 2)[1];
        var aj = Ajustes.Cargar();
        if (Arg("--canal") is { } c) aj.Canal = c;
        var fuente = Arg("--fuente");
        var serv = new ServicioVelopack(aj, fuente is null ? null : new ProveedorCarpeta(fuente));
        var r = new Dictionary<string, object?> { ["instalado"] = serv.Instalado, ["version"] = serv.VersionActual, ["canal"] = serv.Canal, ["juego_completo"] = Juego.Revisar().Count == 0 };
        try
        {
            var nov = args.Contains("--volver") && aj.VersionAnterior is { } va ? await serv.BuscarVersionAnterior(va, CancellationToken.None) : await serv.Buscar(CancellationToken.None);
            r["nueva"] = nov?.Version; r["delta"] = nov?.EsDelta; r["bytes"] = nov?.BytesADescargar; r["notas"] = nov?.Notas;
            if (nov is not null && (args.Contains("--aplicar") || args.Contains("--descargar")))
            {
                Avance? ultimo = null;
                await serv.Descargar(new Inmediato(a => ultimo = a), CancellationToken.None);
                r["descargado"] = true;
                r["avance_final"] = ultimo is null ? null : Formato.Avance(ultimo);
                if (args.Contains("--aplicar")) { serv.AplicarAlSalir(); r["aplicando"] = true; }
            }
            r["ok"] = true;
        }
        catch (Exception e) { r["ok"] = false; r["error"] = e.GetType().Name + ": " + e.Message; }
        var json = JsonSerializer.Serialize(r, new JsonSerializerOptions { WriteIndented = true });
        Console.WriteLine(json);
        if (Arg("--salida") is { } s) File.WriteAllText(s, json);
        return r["ok"] is true ? 0 : 1;
    }
}

/// <summary>Progreso sin colas (Progress&lt;T&gt; reporta en otro hilo y puede llegar tarde).</summary>
sealed class Inmediato(Action<Avance> accion) : IProgress<Avance>
{
    public void Report(Avance value) => accion(value);
}
