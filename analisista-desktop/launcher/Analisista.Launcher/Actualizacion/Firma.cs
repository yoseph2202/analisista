using System.Reflection;
using System.Security.Cryptography;

namespace Analisista.Launcher.Actualizacion;

/// <summary>
/// Autenticidad de las actualizaciones sin certificados de pago: la lista de versiones
/// (releases.{canal}.json) se firma en GitHub Actions con una clave privada ECDSA P-256 que solo vive
/// como secreto del repositorio. El launcher trae la clave pública y rechaza cualquier lista sin firma
/// válida. La lista contiene el SHA-256 de cada paquete, así que un paquete alterado también se rechaza.
/// </summary>
public static class Firma
{
    static ECDsa? _clave;

    /// <summary>Clave pública incluida en el launcher (Recursos/clave-publica.pem).</summary>
    public static ECDsa ClavePublica
    {
        get
        {
            if (_clave is not null) return _clave;
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Analisista.Launcher.clave-publica.pem")
                          ?? throw new InvalidOperationException("Falta la clave pública del launcher.");
            using var r = new StreamReader(s);
            _clave = DesdePem(r.ReadToEnd());
            return _clave;
        }
    }

    public static ECDsa DesdePem(string pem)
    {
        var k = ECDsa.Create();
        k.ImportFromPem(pem);
        return k;
    }

    /// <summary>Firma DER (formato de openssl dgst -sha256 -sign) o en bruto (64 bytes).</summary>
    public static bool Verificar(byte[] datos, byte[] firma, ECDsa? clave = null)
    {
        clave ??= ClavePublica;
        if (firma.Length == 0) return false;
        try
        {
            var formato = firma.Length == 64 ? DSASignatureFormat.IeeeP1363FixedFieldConcatenation : DSASignatureFormat.Rfc3279DerSequence;
            return clave.VerifyData(datos, firma, HashAlgorithmName.SHA256, formato);
        }
        catch (CryptographicException) { return false; }
    }

    public static string Sha256(string archivo)
    {
        using var f = File.OpenRead(archivo);
        return Convert.ToHexString(SHA256.HashData(f));
    }
}

public sealed class ActualizacionNoConfiableException(string mensaje) : Exception(mensaje);
