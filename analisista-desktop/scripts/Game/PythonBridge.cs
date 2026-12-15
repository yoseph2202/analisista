using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Analisista.Core;
using Godot;

namespace Analisista.Game;

public sealed class ResultadoPython
{
    public enum Fin { Listo, ErrorInterno, TiempoAgotado, SinPython, Cancelado }
    public Fin Estado { get; init; }
    public List<JsonElement> Salidas { get; init; } = new();
    public ErrorPython? Error { get; init; }
    public Dictionary<string, JsonElement> Vars { get; init; } = new();
    public string Mensaje { get; init; } = "";
}

/// <summary>
/// Puente con el proceso de Python (python_worker/worker.py). Python corre APARTE del juego:
/// si el código del jugador se cuelga, se mata ese proceso y se abre otro; la oficina nunca se congela.
/// Protocolo: una línea JSON por mensaje, versión 1 (ver docs/arquitectura.md).
/// </summary>
public partial class PythonBridge : Node
{
    public enum EstadoPy { Apagado, Iniciando, Listo, Ejecutando, NoDisponible }
    public EstadoPy Estado { get; private set; } = EstadoPy.Apagado;
    public string Versiones { get; private set; } = "";
    public string Detalle { get; private set; } = "";
    public string? Ejecutable { get; private set; }
    /// <summary>True si se está usando el Python que viene con el juego (no uno instalado en el equipo).</summary>
    public bool EsIncluido { get; private set; }
    /// <summary>Con --solo-python-incluido (o ANALISISTA_SOLO_PYTHON_INCLUIDO=1) no se busca Python en el equipo.</summary>
    public static bool SoloIncluido =>
        OS.GetCmdlineUserArgs().Contains("--solo-python-incluido") || OS.GetCmdlineArgs().Contains("--solo-python-incluido")
        || System.Environment.GetEnvironmentVariable("ANALISISTA_SOLO_PYTHON_INCLUIDO") == "1";
    public double LimiteSegundos { get; set; } = 15;

    [Signal] public delegate void EstadoCambioEventHandler();

    const int Protocolo = 1;
    System.Diagnostics.Process? _p;
    readonly ConcurrentQueue<(System.Diagnostics.Process proc, string linea)> _lineas = new();
    readonly Dictionary<int, TaskCompletionSource<JsonElement?>> _pendientes = new();
    int _id;
    string _carpeta = "";
    Task? _arranque;

    public override void _Ready() => PrepararArchivos();

    /// <summary>Copia worker.py y los CSV a user://runtime, porque Python no puede leer dentro del .pck.</summary>
    void PrepararArchivos()
    {
        _carpeta = ProjectSettings.GlobalizePath("user://runtime");
        // temporales que dejó un Python matado en una partida anterior
        BorrarCarpeta(Path.Combine(_carpeta, "tmp"));
        Directory.CreateDirectory(Path.Combine(_carpeta, "datos"));
        File.WriteAllText(Path.Combine(_carpeta, "worker.py"), Juego.LeerTexto("res://python_worker/worker.py"), new UTF8Encoding(false));
        foreach (var (nombre, txt) in Juego.I.Csv)
            File.WriteAllText(Path.Combine(_carpeta, "datos", nombre), txt, new UTF8Encoding(false));
    }

    public string CarpetaDatos => Path.Combine(_carpeta, "datos");

    /// <summary>Busca un Python con pandas: primero el que viene con el juego, luego el del sistema.</summary>
    static IEnumerable<(string exe, string[] args, bool incluido)> Candidatos()
    {
        var dirExe = Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".";
        var dirProyecto = ProjectSettings.GlobalizePath("res://");
        // 1) el Python que viene con el juego (carpeta python junto al .exe)
        foreach (var raiz in new[] { Path.Combine(dirExe, "python"), Path.Combine(dirProyecto, "build", "python_runtime", "python") })
            yield return (Path.Combine(raiz, OS.GetName() == "Windows" ? "python.exe" : Path.Combine("bin", "python3")), Array.Empty<string>(), true);
        if (SoloIncluido) yield break;
        // 2) para desarrollar: uno elegido a mano o el del equipo
        var env = System.Environment.GetEnvironmentVariable("ANALISISTA_PYTHON");
        if (!string.IsNullOrWhiteSpace(env)) yield return (env, Array.Empty<string>(), false);
        if (OS.GetName() == "Windows") yield return ("py", new[] { "-3" }, false);
        yield return ("python3", Array.Empty<string>(), false);
        yield return ("python", Array.Empty<string>(), false);
    }

    /// <summary>Arranca Python en segundo plano. Se puede llamar muchas veces.</summary>
    public Task Iniciar()
    {
        if (Estado is EstadoPy.Listo or EstadoPy.Ejecutando) return Task.CompletedTask;
        if (_arranque is { IsCompleted: false }) return _arranque;
        return _arranque = IniciarAsync();
    }

    async Task IniciarAsync()
    {
        CambiarEstado(EstadoPy.Iniciando, "Preparando Python…");
        foreach (var (exe, args, incluido) in Candidatos())
        {
            if (Path.IsPathRooted(exe) && !File.Exists(exe)) continue;
            if (!Lanzar(exe, args)) continue;
            var hola = await Pedir(new Dictionary<string, object?> { ["tipo"] = "hola" }, 90);
            if (hola is { } h && h.TryGetProperty("pandas", out var pv))
            {
                Ejecutable = exe;
                EsIncluido = incluido;
                Versiones = $"Python {h.GetProperty("python").GetString()} · pandas {pv.GetString()}" + (incluido ? "" : " (del equipo)");
                CambiarEstado(EstadoPy.Listo, Versiones);
                return;
            }
            Matar();
        }
        CambiarEstado(EstadoPy.NoDisponible, SoloIncluido
            ? "No encontré el Python que viene con el juego (carpeta python junto a Analisista.exe). Vuelve a descomprimir o instalar el juego."
            : "No encontré Python con pandas. La versión instalable del juego lo trae incluido; para desarrollar, instala Python 3 con pandas y matplotlib.");
    }

    bool Lanzar(string exe, string[] extra)
    {
        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = _carpeta,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (var a in extra) psi.ArgumentList.Add(a);
            psi.ArgumentList.Add("-I");   // aislado: ignora PYTHONPATH y paquetes del usuario
            psi.ArgumentList.Add("-X");   // -I también ignora PYTHONUTF8: el modo UTF-8 se pide así
            psi.ArgumentList.Add("utf8");
            psi.ArgumentList.Add("-u");
            psi.ArgumentList.Add(Path.Combine(_carpeta, "worker.py"));
            psi.Environment["PYTHONIOENCODING"] = "utf-8";
            psi.Environment["PYTHONUTF8"] = "1";
            psi.Environment["MPLBACKEND"] = "Agg";
            // cada proceso tiene su carpeta temporal; si se mata, el juego la borra
            _tmp = Path.Combine(_carpeta, "tmp", $"w{++_numProceso}");
            psi.Environment["ANALISISTA_TMP"] = _tmp;
            psi.Environment["ANALISISTA_PADRE"] = OS.GetProcessId().ToString();
            psi.Environment["ANALISISTA_PROTEGER"] = CarpetaDatos;
            psi.Environment["MPLCONFIGDIR"] = Path.Combine(_carpeta, "mpl");
            psi.Environment.Remove("PYTHONHOME");
            psi.Environment.Remove("PYTHONPATH");
            var p = new System.Diagnostics.Process { StartInfo = psi, EnableRaisingEvents = true };
            if (!p.Start()) return false;
            p.StandardInput.AutoFlush = true;
            _p = p;
            var lector = p.StandardOutput;
            Task.Run(() =>
            {
                try { string? l; while ((l = lector.ReadLine()) != null) _lineas.Enqueue((p, l)); }
                catch (Exception) { /* proceso terminado */ }
                _lineas.Enqueue((p, "\u0000fin"));
            });
            Task.Run(async () => { try { await p.StandardError.ReadToEndAsync(); } catch (Exception) { } });
            return true;
        }
        catch (Exception) { return false; }
    }

    public override void _Process(double delta)
    {
        while (_lineas.TryDequeue(out var item))
        {
            var (proc, l) = item;
            if (proc != _p) continue;   // líneas de un proceso viejo que ya se cerró
            if (l == "\u0000fin")
            {
                // Python se cerró: todo lo pendiente falla y la próxima ejecución abre otro
                FallarPendientes();
                _p = null;
                if (Estado != EstadoPy.NoDisponible && Estado != EstadoPy.Iniciando) CambiarEstado(EstadoPy.Apagado, "Python se reinicia en la próxima ejecución");
                continue;
            }
            try
            {
                var doc = JsonDocument.Parse(l).RootElement.Clone();
                if (doc.TryGetProperty("id", out var idv) && idv.ValueKind == JsonValueKind.Number && _pendientes.Remove(idv.GetInt32(), out var tcs))
                    tcs.TrySetResult(doc);
            }
            catch (JsonException) { GD.PushWarning("Python mandó una línea que no es JSON: " + l[..Math.Min(80, l.Length)]); }
        }
    }

    async Task<JsonElement?> Pedir(Dictionary<string, object?> msg, double limite)
    {
        if (_p is null) return null;
        var id = ++_id;
        msg["v"] = Protocolo;
        msg["id"] = id;
        var tcs = new TaskCompletionSource<JsonElement?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendientes[id] = tcs;
        try { await _p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(msg)); }
        catch (Exception) { _pendientes.Remove(id); return null; }
        var gana = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(limite)));
        if (gana != tcs.Task)
        {
            _pendientes.Remove(id);
            throw new TimeoutException();
        }
        return await tcs.Task;
    }

    /// <summary>Ejecuta el código del jugador. Nunca lanza excepciones: todo problema vuelve explicado.</summary>
    public async Task<ResultadoPython> Ejecutar(string codigo)
    {
        await Iniciar();
        if (Estado == EstadoPy.NoDisponible) return new ResultadoPython { Estado = ResultadoPython.Fin.SinPython, Mensaje = Detalle };
        if (_p is null) { CambiarEstado(EstadoPy.Apagado, ""); await Iniciar(); }
        if (_p is null) return new ResultadoPython { Estado = ResultadoPython.Fin.SinPython, Mensaje = Detalle };
        CambiarEstado(EstadoPy.Ejecutando, "Ejecutando…");
        _cancelado = false;
        try
        {
            var r = await Pedir(new Dictionary<string, object?> { ["tipo"] = "ejecutar", ["codigo"] = codigo, ["datos"] = CarpetaDatos }, LimiteSegundos);
            if (r is not { } x)
            {
                if (_cancelado) return new ResultadoPython { Estado = ResultadoPython.Fin.Cancelado, Mensaje = "Detuviste tu código. Puedes corregirlo y volver a pulsar Ejecutar." };
                CambiarEstado(EstadoPy.Apagado, "Python se reinicia");
                return new ResultadoPython { Estado = ResultadoPython.Fin.ErrorInterno, Mensaje = "Python se cerró mientras corría tu código. Ya lo reinicio: vuelve a pulsar Ejecutar." };
            }
            CambiarEstado(EstadoPy.Listo, Versiones);
            if (x.GetProperty("estado").GetString() != "done")
                return new ResultadoPython { Estado = ResultadoPython.Fin.ErrorInterno, Mensaje = x.TryGetProperty("mensaje", out var m) ? m.GetString() ?? "" : "" };
            ErrorPython? err = null;
            if (x.GetProperty("error") is { ValueKind: JsonValueKind.Object } e)
                err = new ErrorPython(e.GetProperty("tipo").GetString() ?? "Error",
                    e.GetProperty("linea").ValueKind == JsonValueKind.Number ? e.GetProperty("linea").GetInt32() : null,
                    e.GetProperty("mensaje").GetString() ?? "", e.TryGetProperty("texto", out var tx) ? tx.GetString() ?? "" : "");
            return new ResultadoPython
            {
                Estado = ResultadoPython.Fin.Listo,
                Salidas = x.GetProperty("salidas").EnumerateArray().ToList(),
                Error = err,
                Vars = x.GetProperty("vars").EnumerateObject().ToDictionary(p => p.Name, p => p.Value),
            };
        }
        catch (TimeoutException)
        {
            Matar();
            CambiarEstado(EstadoPy.Apagado, "Python se reinicia");
            _ = Iniciar();
            return new ResultadoPython
            {
                Estado = ResultadoPython.Fin.TiempoAgotado,
                Mensaje = $"Tu código tardó más de {LimiteSegundos:0} segundos y lo detuve. Suele pasar con un bucle que nunca termina (por ejemplo, while True). Revisa el código y vuelve a intentar."
            };
        }
    }

    /// <summary>Detiene lo que esté corriendo (botón Detener).</summary>
    public void Cancelar()
    {
        if (Estado != EstadoPy.Ejecutando) return;
        _cancelado = true;
        Matar();
        FallarPendientes();
        CambiarEstado(EstadoPy.Apagado, "Detenido");
        _ = Iniciar();
    }

    void FallarPendientes()
    {
        var lista = _pendientes.Values.ToList();
        _pendientes.Clear();
        foreach (var t in lista) t.TrySetResult(null);
    }

    bool _cancelado;

    int _numProceso;
    string? _tmp;

    void Matar()
    {
        var p = _p;
        var tmp = _tmp;
        _p = null;
        if (p is null) return;
        try { p.Kill(true); } catch (Exception) { }
        // en Windows los archivos se liberan cuando el proceso termina del todo
        Task.Run(async () =>
        {
            try { p.WaitForExit(5000); } catch (Exception) { }
            for (var i = 0; i < 5 && tmp is not null && Directory.Exists(tmp); i++)
            {
                BorrarCarpeta(tmp);
                await Task.Delay(400);
            }
            p.Dispose();
        });
    }

    static void BorrarCarpeta(string d)
    {
        try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch (Exception) { /* se intenta otra vez luego */ }
    }

    void CambiarEstado(EstadoPy e, string detalle)
    {
        Estado = e;
        Detalle = detalle;
        EmitSignal(SignalName.EstadoCambio);
    }

    public override void _ExitTree()
    {
        var p = _p;
        try { p?.StandardInput.WriteLine("{\"v\":1,\"id\":0,\"tipo\":\"adios\"}"); p?.WaitForExit(1500); } catch (Exception) { }
        Matar();
        BorrarCarpeta(Path.Combine(_carpeta, "tmp"));
    }
}
