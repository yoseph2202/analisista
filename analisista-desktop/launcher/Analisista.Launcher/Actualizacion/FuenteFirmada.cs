using System.Text;
using Velopack;
using Velopack.Logging;
using Velopack.Sources;

namespace Analisista.Launcher.Actualizacion;

/// <summary>
/// Fuente de Velopack que solo acepta listas firmadas y comprueba el SHA-256 de cada paquete descargado.
/// Opcionalmente fija una versión (para volver a la anterior).
/// </summary>
public sealed class FuenteFirmada(IProveedor proveedor, System.Security.Cryptography.ECDsa? clave = null) : IUpdateSource
{
    /// <summary>Si se pone, la lista solo ofrece esa versión (volver atrás).</summary>
    public string? SoloVersion { get; set; }
    /// <summary>Avance de la descarga en bytes (la usa el launcher para velocidad y tiempo restante).</summary>
    public Action<long>? BytesDescargados { get; set; }
    public VelopackAssetFeed? UltimaLista { get; private set; }

    public async Task<VelopackAssetFeed> GetReleaseFeed(IVelopackLogger logger, string? appId, string channel, Guid? stagingId = null, VelopackAsset? latestLocalRelease = null)
    {
        var nombre = $"releases.{channel}.json";
        var datos = await proveedor.Leer(nombre, CancellationToken.None)
                    ?? throw new FileNotFoundException($"No hay versiones publicadas en el canal «{channel}».");
        var firma = await proveedor.Leer(nombre + ".sig", CancellationToken.None);
        if (firma is null || !Firma.Verificar(datos, firma, clave))
            throw new ActualizacionNoConfiableException("La lista de versiones no tiene una firma válida de Analisista. Por seguridad no se instalará nada.");
        var lista = VelopackAssetFeed.FromJson(Encoding.UTF8.GetString(datos));
        if (SoloVersion is not null)
            lista = new VelopackAssetFeed { Assets = lista.Assets.Where(a => a.Version.ToString() == SoloVersion && a.Type == VelopackAssetType.Full).ToArray() };
        UltimaLista = lista;
        return lista;
    }

    public async Task DownloadReleaseEntry(IVelopackLogger logger, VelopackAsset releaseEntry, string localFile, Action<int> progress, CancellationToken cancelToken)
    {
        var total = Math.Max(1, releaseEntry.Size);
        await proveedor.Descargar(releaseEntry.FileName, localFile, b =>
        {
            BytesDescargados?.Invoke(b);
            progress((int)Math.Min(100, b * 100 / total));
        }, cancelToken);
        var sha = Firma.Sha256(localFile);
        if (!string.Equals(sha, releaseEntry.SHA256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(localFile);
            throw new ActualizacionNoConfiableException($"El paquete {releaseEntry.FileName} llegó alterado o incompleto (SHA-256 distinto). Se descartó.");
        }
    }
}
