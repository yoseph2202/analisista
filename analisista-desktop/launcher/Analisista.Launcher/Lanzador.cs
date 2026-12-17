using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Runtime.CompilerServices;
using Analisista.Launcher.Actualizacion;

namespace Analisista.Launcher;

/// <summary>Estado y acciones del launcher (sin interfaz: se prueba solo).</summary>
public sealed class Lanzador : INotifyPropertyChanged
{
    public enum Fase { Buscando, AlDia, HayActualizacion, Descargando, Aplicando, SinConexion, Portatil, Error, Jugando }

    readonly Ajustes _aj;
    readonly IServicioActualizacion _act;
    readonly Func<Process>? _abrirJuego;
    CancellationTokenSource? _cts;
    Novedad? _novedad;

    public Lanzador(Ajustes aj, IServicioActualizacion act, Func<Process>? abrirJuego = null)
    {
        _aj = aj; _act = act; _abrirJuego = abrirJuego;
        VersionInstalada = act.VersionActual;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    void Set<T>(ref T campo, T valor, [CallerMemberName] string? n = null)
    {
        if (EqualityComparer<T>.Default.Equals(campo, valor)) return;
        campo = valor;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }

    Fase _fase = Fase.Buscando;
    string _estado = "Buscando actualizaciones…", _detalle = "", _notas = "", _boton = "JUGAR", _versionInstalada = "", _aviso = "";
    double _progreso;
    bool _botonActivo = true, _verProgreso, _puedeVolver;

    public Fase Ahora { get => _fase; private set => Set(ref _fase, value); }
    public string Estado { get => _estado; private set => Set(ref _estado, value); }
    public string Detalle { get => _detalle; private set => Set(ref _detalle, value); }
    public string Notas { get => _notas; private set => Set(ref _notas, value); }
    public string TextoBoton { get => _boton; private set => Set(ref _boton, value); }
    public bool BotonActivo { get => _botonActivo; private set => Set(ref _botonActivo, value); }
    public double Progreso { get => _progreso; private set => Set(ref _progreso, value); }
    public bool VerProgreso { get => _verProgreso; private set => Set(ref _verProgreso, value); }
    public string VersionInstalada { get => _versionInstalada; private set => Set(ref _versionInstalada, value); }
    public string Aviso { get => _aviso; set => Set(ref _aviso, value); }
    public bool PuedeVolverAtras { get => _puedeVolver; private set => Set(ref _puedeVolver, value); }
    public string Canal => _aj.Canal == "experimental" ? "Experimental" : "Estable";
    public string? VersionAnterior => _aj.VersionAnterior;

    const string NotasSinNovedad = "Tienes la última versión. ¡A trabajar en la oficina de Andes Data!";

    public async Task Buscar()
    {
        _novedad = null;
        PuedeVolverAtras = _aj.VersionAnterior is { Length: > 0 } v && v != VersionInstalada;
        if (!_act.Instalado)
        {
            Ahora = Fase.Portatil; Estado = "Versión portátil"; Detalle = "Esta copia no se actualiza sola. Instálala con Analisista-Setup.exe para recibir novedades.";
            TextoBoton = "JUGAR"; BotonActivo = true; VerProgreso = false;
            return;
        }
        Ahora = Fase.Buscando; Estado = "Buscando actualizaciones…"; Detalle = ""; BotonActivo = false; VerProgreso = false; TextoBoton = "JUGAR";
        try
        {
            using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var buscar = _act.Buscar(limite.Token);
            var nov = await buscar.WaitAsync(limite.Token);
            Mostrar(nov);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or OperationCanceledException or TimeoutException or System.Net.Sockets.SocketException)
        {
            Ahora = Fase.SinConexion; Estado = "Sin conexión";
            Detalle = "No pude revisar si hay novedades. Puedes jugar igual con la versión instalada.";
            TextoBoton = "JUGAR SIN CONEXIÓN"; BotonActivo = true;
        }
        catch (FileNotFoundException)
        {
            Mostrar(null);
        }
        catch (Exception e)
        {
            Ahora = Fase.Error; Estado = "No se pudo buscar actualizaciones";
            Detalle = e is ActualizacionNoConfiableException or AccesoDenegadoException ? e.Message : "Ocurrió un problema: " + e.Message + " Puedes jugar igual con la versión instalada.";
            TextoBoton = "JUGAR"; BotonActivo = true;
        }
    }

    void Mostrar(Novedad? nov)
    {
        _novedad = nov;
        if (nov is null)
        {
            Ahora = Fase.AlDia; Estado = "Todo al día"; Detalle = $"Versión {VersionInstalada} · canal {Canal}";
            Notas = NotasSinNovedad; TextoBoton = "JUGAR"; BotonActivo = true;
            return;
        }
        Ahora = Fase.HayActualizacion;
        Estado = nov.EsVolverAtras ? $"Volver a la versión {nov.Version}" : $"Nueva versión {nov.Version}";
        Detalle = $"{(nov.EsDelta ? "Solo los cambios" : "Paquete completo")}: {Formato.Tamano(nov.BytesADescargar)} por descargar · tu progreso se conserva";
        Notas = string.IsNullOrWhiteSpace(nov.Notas) ? "Mejoras y correcciones." : nov.Notas.Trim();
        TextoBoton = nov.EsVolverAtras ? "VOLVER Y JUGAR" : "ACTUALIZAR Y JUGAR";
        BotonActivo = true;
    }

    /// <summary>El botón principal: actualiza (si hay) y juega.</summary>
    public async Task Principal()
    {
        if (!BotonActivo) return;
        if (_novedad is not null && Ahora == Fase.HayActualizacion) { await Actualizar(); return; }
        Jugar();
    }

    public async Task Actualizar()
    {
        BotonActivo = false; VerProgreso = true; Progreso = 0;
        Ahora = Fase.Descargando; Estado = "Descargando " + _novedad!.Version + "…"; Detalle = "Preparando…";
        _cts = new CancellationTokenSource();
        try
        {
            var p = new Progress<Avance>(a => { Progreso = a.Fraccion; Detalle = Formato.Avance(a); });
            await _act.Descargar(p, _cts.Token);
            Progreso = 1;
            Ahora = Fase.Aplicando; Estado = "Instalando la actualización…"; Detalle = "El launcher se cerrará un momento y el juego se abrirá solo.";
            await Task.Delay(400);
            _act.AplicarYReiniciar(jugarDespues: true);
        }
        catch (Exception e)
        {
            VerProgreso = false;
            Ahora = Fase.Error; Estado = "La actualización no se completó";
            Detalle = (e is ActualizacionNoConfiableException ? e.Message : "Se detuvo: " + e.Message) + " Tu versión instalada sigue intacta.";
            TextoBoton = "JUGAR"; BotonActivo = true; _novedad = null;
        }
    }

    public void Cancelar() => _cts?.Cancel();

    public async Task PrepararVolverAtras()
    {
        if (_aj.VersionAnterior is not { Length: > 0 } v) return;
        try { Mostrar(await _act.BuscarVersionAnterior(v, CancellationToken.None)); }
        catch (Exception e) { Ahora = Fase.Error; Estado = "No se pudo volver a la versión anterior"; Detalle = e.Message; }
    }

    /// <summary>Revisa la instalación y abre el juego. Si se cierra solo al arrancar, ofrece volver atrás.</summary>
    public async void Jugar()
    {
        var falta = Juego.Revisar();
        if (falta.Count > 0 && _abrirJuego is null)
        {
            Ahora = Fase.Error; Estado = "Falta parte del juego";
            Detalle = "No encuentro: " + string.Join(", ", falta) + ". Vuelve a instalar o busca actualizaciones.";
            return;
        }
        try
        {
            var p = (_abrirJuego ?? (() => Juego.Abrir()))();
            Ahora = Fase.Jugando; Estado = "¡A jugar!"; Detalle = "El juego se está abriendo…"; BotonActivo = false;
            var cerro = await Task.Run(() => p.WaitForExit(15_000));
            if (cerro && p.ExitCode != 0)
            {
                Ahora = Fase.Error; Estado = "El juego se cerró al abrir";
                Detalle = PuedeVolverAtras ? $"Puedes volver a la versión anterior ({_aj.VersionAnterior}) desde Ajustes." : $"Código {p.ExitCode}. Intenta de nuevo o busca actualizaciones.";
                BotonActivo = true; TextoBoton = "JUGAR";
                return;
            }
            _aj.UltimaVersionBuena = VersionInstalada;
            _aj.Guardar();
            JuegoEnMarcha?.Invoke();
        }
        catch (Exception e)
        {
            Ahora = Fase.Error; Estado = "No se pudo abrir el juego"; Detalle = e.Message; BotonActivo = true;
        }
    }

    /// <summary>El juego lleva 15 s abierto sin problemas: el launcher puede cerrarse.</summary>
    public event Action? JuegoEnMarcha;

    public void CambiarCanal(string canal)
    {
        _aj.Canal = canal == "experimental" ? "experimental" : "estable";
        _aj.Guardar();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Canal)));
    }
}
