using System.Diagnostics;
using Velopack;
using Velopack.Locators;

namespace Analisista.Launcher.Actualizacion;

public sealed record Novedad(string Version, long BytesADescargar, bool EsDelta, string Notas, bool EsVolverAtras);

/// <summary>Avance de una descarga, listo para mostrar.</summary>
public sealed record Avance(long Bytes, long Total, double BytesPorSegundo)
{
    public double Fraccion => Total <= 0 ? 0 : Math.Clamp((double)Bytes / Total, 0, 1);
    public TimeSpan? Restante => BytesPorSegundo < 1 ? null : TimeSpan.FromSeconds((Total - Bytes) / BytesPorSegundo);
}

public interface IServicioActualizacion
{
    bool Instalado { get; }
    string VersionActual { get; }
    string Canal { get; }
    Task<Novedad?> Buscar(CancellationToken ct);
    Task Descargar(IProgress<Avance> avance, CancellationToken ct);
    /// <summary>Cierra el launcher, aplica la actualización y vuelve a abrirlo (con --jugar si se pide).</summary>
    void AplicarYReiniciar(bool jugarDespues);
    Task<Novedad?> BuscarVersionAnterior(string version, CancellationToken ct);
}

/// <summary>Actualizaciones con Velopack: deltas cuando se puede, paquete completo si no.</summary>
public sealed class ServicioVelopack : IServicioActualizacion
{
    readonly Ajustes _aj;
    readonly IProveedor? _proveedorFijo;
    // se arma en cada búsqueda: así toma al instante el token o la carpeta recién guardados en Ajustes
    IProveedor Proveedor => _proveedorFijo ?? (_aj.CarpetaLocal is { Length: > 0 } c ? new ProveedorCarpeta(c) : new ProveedorGithub(_aj.Repo, _aj.Token));
    readonly IVelopackLocator? _locator;
    UpdateManager? _um;
    UpdateInfo? _info;
    FuenteFirmada? _fuente;

    public ServicioVelopack(Ajustes aj, IProveedor? proveedor = null, IVelopackLocator? locator = null)
    {
        _aj = aj;
        _locator = locator;
        _proveedorFijo = proveedor;
    }

    public static string CanalVelopack(string canal) => canal == "experimental" ? "experimental" : "estable";

    UpdateManager Crear(string? soloVersion)
    {
        _fuente = new FuenteFirmada(Proveedor) { SoloVersion = soloVersion };
        var op = new UpdateOptions
        {
            ExplicitChannel = CanalVelopack(_aj.Canal),
            // permite volver de experimental a estable y volver a la versión anterior
            AllowVersionDowngrade = true,
        };
        return new UpdateManager(_fuente, op, _locator);
    }

    UpdateManager Um => _um ??= Crear(null);
    public bool Instalado => Um.IsInstalled;
    public string VersionActual => Um.CurrentVersion?.ToString() ?? VersionDelLauncher;
    public string Canal => CanalVelopack(_aj.Canal);
    public static string VersionDelLauncher => typeof(ServicioVelopack).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public async Task<Novedad?> Buscar(CancellationToken ct)
    {
        _um = Crear(null);
        var nov = Describir(await _um.CheckForUpdatesAsync());
        // Si el jugador volvió atrás desde una versión que le falló, no se la volvemos a ofrecer.
        // Una versión más nueva (la corrección) sí se ofrece.
        if (nov is not null && nov.Version == _aj.VersionDescartada) { _info = null; return null; }
        return nov;
    }

    public async Task<Novedad?> BuscarVersionAnterior(string version, CancellationToken ct)
    {
        _um = Crear(version);
        return Describir(await _um.CheckForUpdatesAsync());
    }

    Novedad? Describir(UpdateInfo? info)
    {
        _info = info;
        if (info is null) return null;
        var delta = info.DeltasToTarget is { Length: > 0 } d && info.BaseRelease is not null;
        var bytes = delta ? info.DeltasToTarget.Sum(x => x.Size) : info.TargetFullRelease.Size;
        return new Novedad(info.TargetFullRelease.Version.ToString(), bytes, delta, info.TargetFullRelease.NotesMarkdown ?? "", info.IsDowngrade);
    }

    public async Task Descargar(IProgress<Avance> avance, CancellationToken ct)
    {
        if (_info is null || _um is null || _fuente is null) throw new InvalidOperationException("Primero hay que buscar la actualización.");
        var delta = _info.DeltasToTarget is { Length: > 0 } && _info.BaseRelease is not null;
        var total = delta ? _info.DeltasToTarget.Sum(x => x.Size) : _info.TargetFullRelease.Size;
        var reloj = Stopwatch.StartNew();
        long acumulado = 0, ultimoArchivo = 0, previo = 0;
        double velocidad = 0, tPrevio = 0;
        _fuente.BytesDescargados = b =>
        {
            if (b < ultimoArchivo) acumulado += ultimoArchivo;   // empezó otro archivo (varios deltas)
            ultimoArchivo = b;
            var ahora = acumulado + b;
            var t = reloj.Elapsed.TotalSeconds;
            if (t - tPrevio >= 0.25)
            {
                var inst = (ahora - previo) / (t - tPrevio);
                velocidad = velocidad <= 0 ? inst : velocidad * 0.7 + inst * 0.3;   // suavizada
                previo = ahora; tPrevio = t;
                // si un delta falla, Velopack baja el paquete completo: el total crece
                if (ahora > total) total = Math.Max(ahora, acumulado + _info.TargetFullRelease.Size);
                avance.Report(new Avance(Math.Min(ahora, total), total, velocidad));
            }
        };
        await _um.DownloadUpdatesAsync(_info, _ => { }, ct);
        total = Math.Max(total, acumulado + ultimoArchivo);
        avance.Report(new Avance(total, total, velocidad));
    }

    void Recordar()
    {
        _aj.VersionDescartada = _info!.IsDowngrade ? VersionActual : null;
        _aj.VersionAnterior = VersionActual;
        _aj.Guardar();
    }

    public void AplicarYReiniciar(bool jugarDespues)
    {
        if (_info is null || _um is null) return;
        Recordar();
        _um.ApplyUpdatesAndRestart(_info.TargetFullRelease, jugarDespues ? new[] { "--jugar" } : Array.Empty<string>());
    }

    /// <summary>Para la prueba automática: aplica en silencio y sin reabrir.</summary>
    public void AplicarAlSalir()
    {
        if (_info is null || _um is null) return;
        Recordar();
        _um.WaitExitThenApplyUpdates(_info.TargetFullRelease, true, false, Array.Empty<string>());
    }
}
