using System.Security.Cryptography;
using System.Text;
using Analisista.Launcher;
using Analisista.Launcher.Actualizacion;
using Xunit;

namespace Analisista.Launcher.Tests;

public class FirmaPruebas
{
    [Fact]
    public void AceptaFirmaValidaYRechazaAlterada()
    {
        using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var datos = Encoding.UTF8.GetBytes("{\"Assets\":[]}");
        var firma = k.SignData(datos, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        Assert.True(Firma.Verificar(datos, firma, k));
        datos[2] ^= 1;
        Assert.False(Firma.Verificar(datos, firma, k));
        Assert.False(Firma.Verificar(datos, Array.Empty<byte>(), k));
    }

    [Fact]
    public void LaClavePublicaIncluidaSeCarga() => Assert.NotNull(Firma.ClavePublica);

    [Fact]
    public async Task FuenteRechazaListaSinFirmaOFirmadaPorOtro()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        File.WriteAllText(Path.Combine(dir, "releases.estable.json"), "{\"Assets\":[]}");
        var fuente = new FuenteFirmada(new ProveedorCarpeta(dir));
        await Assert.ThrowsAsync<ActualizacionNoConfiableException>(() => fuente.GetReleaseFeed(null!, "Analisista", "estable"));
        using var otro = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        File.WriteAllBytes(Path.Combine(dir, "releases.estable.json.sig"), otro.SignData(File.ReadAllBytes(Path.Combine(dir, "releases.estable.json")), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));
        await Assert.ThrowsAsync<ActualizacionNoConfiableException>(() => fuente.GetReleaseFeed(null!, "Analisista", "estable"));
        // con la clave correcta (la de la prueba) sí se acepta
        var ok = new FuenteFirmada(new ProveedorCarpeta(dir), otro);
        var lista = await ok.GetReleaseFeed(null!, "Analisista", "estable");
        Assert.Empty(lista.Assets);
    }

    [Fact]
    public async Task PaqueteAlteradoSeDescarta()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        File.WriteAllText(Path.Combine(dir, "a.nupkg"), "contenido");
        var fuente = new FuenteFirmada(new ProveedorCarpeta(dir));
        var destino = Path.Combine(dir, "bajado.nupkg");
        var asset = new Velopack.VelopackAsset { FileName = "a.nupkg", SHA256 = new string('0', 64), Size = 9 };
        await Assert.ThrowsAsync<ActualizacionNoConfiableException>(() => fuente.DownloadReleaseEntry(null!, asset, destino, _ => { }, CancellationToken.None));
        Assert.False(File.Exists(destino));
    }
}

public class FormatoPruebas
{
    [Fact]
    public void TextosClaros()
    {
        Assert.Equal("85.0 MB", Formato.Tamano(85 * 1048576));
        Assert.Equal("1.5 MB/s", Formato.Velocidad(1.5 * 1048576));
        Assert.Equal("8 s", Formato.Tiempo(TimeSpan.FromSeconds(8)));
        Assert.Equal("2 min 05 s", Formato.Tiempo(TimeSpan.FromSeconds(125)));
        Assert.Equal("calculando…", Formato.Tiempo(null));
        var a = new Avance(40 * 1048576L, 80 * 1048576L, 4 * 1048576);
        Assert.Equal("50 %  ·  40.0 MB de 80.0 MB  ·  4.0 MB/s  ·  quedan 10 s", Formato.Avance(a));
    }
}

/// <summary>Servicio falso para probar el launcher sin internet ni instalación.</summary>
public sealed class ServicioFalso : IServicioActualizacion
{
    public bool Instalado { get; set; } = true;
    public string VersionActual { get; set; } = "0.6.0";
    public string Canal => "estable";
    public Func<Task<Novedad?>> AlBuscar = () => Task.FromResult<Novedad?>(null);
    public bool Aplicado, JugarDespues;
    public Task<Novedad?> Buscar(CancellationToken ct) => AlBuscar();
    public async Task Descargar(IProgress<Avance> avance, CancellationToken ct)
    {
        for (var i = 1; i <= 4; i++) { avance.Report(new Avance(i * 10_000_000L, 40_000_000L, 5_000_000)); await Task.Delay(5, ct); }
    }
    public void AplicarYReiniciar(bool jugarDespues) { Aplicado = true; JugarDespues = jugarDespues; }
    public Task<Novedad?> BuscarVersionAnterior(string version, CancellationToken ct) => Task.FromResult<Novedad?>(new Novedad(version, 90_000_000, false, "", true));
}

public class LanzadorPruebas
{
    static Ajustes Aj() { Environment.SetEnvironmentVariable("ANALISISTA_DATOS", Directory.CreateTempSubdirectory().FullName); return new Ajustes(); }

    [Fact]
    public async Task AlDia()
    {
        var l = new Lanzador(Aj(), new ServicioFalso());
        await l.Buscar();
        Assert.Equal(Lanzador.Fase.AlDia, l.Ahora);
        Assert.Equal("JUGAR", l.TextoBoton);
        Assert.True(l.BotonActivo);
    }

    [Fact]
    public async Task SinConexionSePuedeJugar()
    {
        var l = new Lanzador(Aj(), new ServicioFalso { AlBuscar = () => throw new HttpRequestException("sin red") });
        await l.Buscar();
        Assert.Equal(Lanzador.Fase.SinConexion, l.Ahora);
        Assert.Equal("JUGAR SIN CONEXIÓN", l.TextoBoton);
        Assert.True(l.BotonActivo);
    }

    [Fact]
    public async Task ListaNoConfiableNoInstalaNada()
    {
        var s = new ServicioFalso { AlBuscar = () => throw new ActualizacionNoConfiableException("firma inválida") };
        var l = new Lanzador(Aj(), s);
        await l.Buscar();
        Assert.Equal(Lanzador.Fase.Error, l.Ahora);
        Assert.Contains("firma", l.Detalle);
        Assert.Equal("JUGAR", l.TextoBoton);
        await l.Principal();
        Assert.False(s.Aplicado);
    }

    [Fact]
    public async Task UnBotonActualizaYJuega()
    {
        var s = new ServicioFalso { AlBuscar = () => Task.FromResult<Novedad?>(new Novedad("0.7.0", 12_000_000, true, "- Nuevo caso\n- Mejor luz", false)) };
        var l = new Lanzador(Aj(), s);
        await l.Buscar();
        Assert.Equal("ACTUALIZAR Y JUGAR", l.TextoBoton);
        Assert.Contains("Solo los cambios", l.Detalle);
        Assert.Contains("Nuevo caso", l.Notas);
        await l.Principal();
        Assert.True(s.Aplicado);
        Assert.True(s.JugarDespues);
        Assert.Equal(1, l.Progreso, 3);
    }

    [Fact]
    public async Task VersionPortatilNoBusca()
    {
        var l = new Lanzador(Aj(), new ServicioFalso { Instalado = false, AlBuscar = () => throw new Exception("no debería buscar") });
        await l.Buscar();
        Assert.Equal(Lanzador.Fase.Portatil, l.Ahora);
    }

    [Fact]
    public async Task VolverALaAnterior()
    {
        var aj = Aj();
        aj.VersionAnterior = "0.5.0";
        var s = new ServicioFalso();
        var l = new Lanzador(aj, s);
        await l.Buscar();
        Assert.True(l.PuedeVolverAtras);
        await l.PrepararVolverAtras();
        Assert.Equal("VOLVER Y JUGAR", l.TextoBoton);
        await l.Principal();
        Assert.True(s.Aplicado);
    }

    [Fact]
    public void AjustesGuardanElTokenYElCanal()
    {
        var aj = Aj();
        aj.Canal = "experimental";
        aj.Token = "github_pat_ejemplo";
        aj.Guardar();
        var b = Ajustes.Cargar();
        Assert.Equal("experimental", b.Canal);
        Assert.Equal("github_pat_ejemplo", b.Token);
        Assert.DoesNotContain("github_pat_ejemplo", File.ReadAllText(Path.Combine(Ajustes.Carpeta, "launcher.json")).Replace("\\u", "") is var t && OperatingSystem.IsWindows() ? t : "");
    }
}
