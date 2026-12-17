using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Analisista.Launcher.Actualizacion;

/// <summary>De dónde salen los archivos de las versiones (lista firmada y paquetes).</summary>
public interface IProveedor
{
    string Descripcion { get; }
    /// <summary>Lee un archivo pequeño (la lista o su firma). Null si no existe.</summary>
    Task<byte[]?> Leer(string nombre, CancellationToken ct);
    /// <summary>Descarga un paquete a disco informando el avance en bytes.</summary>
    Task Descargar(string nombre, string destino, Action<long> bytes, CancellationToken ct);
}

/// <summary>Una carpeta (pruebas, o actualizar a mano desde un archivo descargado).</summary>
public sealed class ProveedorCarpeta(string carpeta) : IProveedor
{
    public string Descripcion => carpeta;

    public async Task<byte[]?> Leer(string nombre, CancellationToken ct)
    {
        var p = Path.Combine(carpeta, nombre);
        return File.Exists(p) ? await File.ReadAllBytesAsync(p, ct) : null;
    }

    public async Task Descargar(string nombre, string destino, Action<long> bytes, CancellationToken ct)
    {
        await using var o = File.OpenRead(Path.Combine(carpeta, nombre));
        await using var d = File.Create(destino);
        var buf = new byte[1 << 20];
        long total = 0;
        int n;
        while ((n = await o.ReadAsync(buf, ct)) > 0)
        {
            await d.WriteAsync(buf.AsMemory(0, n), ct);
            total += n;
            bytes(total);
        }
    }
}

/// <summary>
/// GitHub Releases por la API REST. Cada versión publicada es un release con sus paquetes; la lista del canal
/// se toma del release más nuevo que la tenga, y cada paquete se busca en todos los releases (así se puede
/// volver a una versión anterior). Si el repositorio es privado hace falta un token de SOLO LECTURA que pone
/// el usuario (nunca viene dentro del juego).
/// </summary>
public sealed class ProveedorGithub : IProveedor
{
    readonly string _repo;   // "dueño/nombre"
    readonly HttpClient _http;
    readonly bool _tieneToken;
    Dictionary<string, (long id, long size)>? _assets;

    public ProveedorGithub(string repo, string? token, HttpMessageHandler? handler = null)
    {
        _repo = repo;
        _http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromMinutes(30) };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Analisista-Launcher", "1"));
        _http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        _tieneToken = !string.IsNullOrWhiteSpace(token);
        if (_tieneToken) _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
    }

    public string Descripcion => "github.com/" + _repo;

    async Task<Dictionary<string, (long id, long size)>> Assets(CancellationToken ct)
    {
        if (_assets is not null) return _assets;
        var r = await _http.GetAsync($"https://api.github.com/repos/{_repo}/releases?per_page=50", ct);
        if (r.StatusCode == HttpStatusCode.Unauthorized)
            throw new AccesoDenegadoException("GitHub no aceptó el token (puede estar mal copiado o vencido). Crea uno nuevo y pégalo en Ajustes.");
        if (r.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
            throw new AccesoDenegadoException(_tieneToken
                ? "El token no tiene acceso a este repositorio. Al crearlo, elige el repositorio «analisista» y el permiso Contents: Read-only."
                : "GitHub no deja ver las versiones. Si el repositorio es privado, pega tu token de lectura en Ajustes.");
        r.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct));
        var d = new Dictionary<string, (long, long)>();
        // del más nuevo al más viejo: el primero que aparece gana
        foreach (var rel in doc.RootElement.EnumerateArray().OrderByDescending(x => x.GetProperty("created_at").GetDateTime()))
        {
            if (rel.GetProperty("draft").GetBoolean()) continue;
            foreach (var a in rel.GetProperty("assets").EnumerateArray())
                d.TryAdd(a.GetProperty("name").GetString()!, (a.GetProperty("id").GetInt64(), a.GetProperty("size").GetInt64()));
        }
        return _assets = d;
    }

    async Task<HttpResponseMessage> Pedir(string nombre, CancellationToken ct)
    {
        var a = await Assets(ct);
        if (!a.TryGetValue(nombre, out var x)) throw new FileNotFoundException(nombre);
        var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{_repo}/releases/assets/{x.id}");
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
        var r = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        r.EnsureSuccessStatusCode();
        return r;
    }

    public async Task<byte[]?> Leer(string nombre, CancellationToken ct)
    {
        if (!(await Assets(ct)).ContainsKey(nombre)) return null;
        using var r = await Pedir(nombre, ct);
        return await r.Content.ReadAsByteArrayAsync(ct);
    }

    public async Task Descargar(string nombre, string destino, Action<long> bytes, CancellationToken ct)
    {
        using var r = await Pedir(nombre, ct);
        await using var o = await r.Content.ReadAsStreamAsync(ct);
        await using var d = File.Create(destino);
        var buf = new byte[1 << 16];
        long total = 0;
        int n;
        while ((n = await o.ReadAsync(buf, ct)) > 0)
        {
            await d.WriteAsync(buf.AsMemory(0, n), ct);
            total += n;
            bytes(total);
        }
    }
}

public sealed class AccesoDenegadoException(string m) : Exception(m);
