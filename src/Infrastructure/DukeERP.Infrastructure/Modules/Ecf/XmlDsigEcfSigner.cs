using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Xml;
using System.Xml.Linq;
using DukeERP.Application.Modules.Ecf;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Infrastructure.Modules.Ecf;

/// <summary>
/// Ubicación del certificado .p12 de firma. Nunca se versiona: se define con User Secrets o variables de entorno
/// (<c>Ecf__Certificado__Ruta</c>, <c>Ecf__Certificado__Clave</c>). El legacy lo guardaba en invdbfconfiguracion
/// 95033/95036; esos valores no se leen.
/// </summary>
public sealed class EcfCertificadoOptions
{
    public const string Seccion = "Ecf:Certificado";

    public string? Ruta { get; set; }

    public string? Clave { get; set; }
}

/// <summary>
/// Firma XMLDSig enveloped con el mismo perfil que los XML aceptados por la DGII que guardó el legacy [C]:
/// C14N 2001-03-15, RSA-SHA256, Reference URI="" con transformaciones C14N + enveloped-signature, digest SHA-256 y
/// KeyInfo/X509Data con el certificado del firmante. xFirmaRd.FirmarXml agrega FechaHoraFirma antes de firmar [C].
/// </summary>
public sealed class XmlDsigEcfSigner : IEcfSigner, IDisposable
{
    private readonly Lazy<X509Certificate2?> certificado;

    public XmlDsigEcfSigner(EcfCertificadoOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        CertificadoConfigurado = !string.IsNullOrWhiteSpace(options.Ruta) && File.Exists(options.Ruta);
        certificado = new Lazy<X509Certificate2?>(() => CertificadoConfigurado
            ? X509CertificateLoader.LoadPkcs12FromFile(options.Ruta!, options.Clave, X509KeyStorageFlags.EphemeralKeySet)
            : null);
    }

    private XmlDsigEcfSigner(X509Certificate2 certificadoEnMemoria)
    {
        CertificadoConfigurado = true;
        certificado = new Lazy<X509Certificate2?>(() => certificadoEnMemoria);
    }

    /// <summary>Solo pruebas y arnés de QA: firmante con un certificado autofirmado generado en memoria.</summary>
    public static XmlDsigEcfSigner EnMemoria(X509Certificate2 certificadoEnMemoria) => new(certificadoEnMemoria);

    public bool CertificadoConfigurado { get; }

    public Result<EcfFirma> Firmar(XDocument documento, bool agregarFechaHoraFirma, DateTime fechaHoraFirma)
    {
        ArgumentNullException.ThrowIfNull(documento);
        if (certificado.Value is not { } cert)
            return Result<EcfFirma>.Failure(Error.Conflict("Ecf.CertificadoNoConfigurado", "No hay certificado de firma configurado."));
        try
        {
            return Result<EcfFirma>.Success(Firmar(documento, cert, agregarFechaHoraFirma, fechaHoraFirma));
        }
        catch (CryptographicException)
        {
            return Result<EcfFirma>.Failure(Error.Failure("Ecf.FirmaFallida", "No se pudo firmar el XML con el certificado configurado."));
        }
    }

    internal static EcfFirma Firmar(XDocument documento, X509Certificate2 cert, bool agregarFechaHoraFirma, DateTime fechaHoraFirma)
    {
        var raiz = new XElement(documento.Root!);
        if (agregarFechaHoraFirma)
        {
            raiz.Element("FechaHoraFirma")?.Remove();
            raiz.Add(new XElement("FechaHoraFirma", EcfFormato.FechaHora(fechaHoraFirma)));
        }

        var xml = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
        using (var lector = XmlReader.Create(new StringReader(raiz.ToString(SaveOptions.DisableFormatting)),
                   new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
        {
            xml.Load(lector);
        }

        using var rsa = cert.GetRSAPrivateKey() ?? throw new CryptographicException("El certificado no tiene clave privada RSA.");
        var firmado = new SignedXml(xml) { SigningKey = rsa };
        firmado.SignedInfo!.CanonicalizationMethod = SignedXml.XmlDsigC14NTransformUrl;
        firmado.SignedInfo.SignatureMethod = SignedXml.XmlDsigRSASHA256Url;
        var referencia = new Reference { Uri = "", DigestMethod = SignedXml.XmlDsigSHA256Url };
        referencia.AddTransform(new XmlDsigC14NTransform());
        referencia.AddTransform(new XmlDsigEnvelopedSignatureTransform());
        firmado.AddReference(referencia);
        var keyInfo = new KeyInfo();
        keyInfo.AddClause(new KeyInfoX509Data(cert));
        firmado.KeyInfo = keyInfo;
        firmado.ComputeSignature();
        xml.DocumentElement!.AppendChild(xml.ImportNode(firmado.GetXml(), true));
        return new EcfFirma(xml.OuterXml, Convert.ToBase64String(firmado.SignatureValue!));
    }

    /// <summary>Verifica la firma con la clave pública del certificado incluido en KeyInfo (uso en pruebas y arnés).</summary>
    public static bool Verificar(string xmlFirmado, X509Certificate2? certificadoEsperado = null)
    {
        var xml = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
        using (var lector = XmlReader.Create(new StringReader(xmlFirmado), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
        {
            xml.Load(lector);
        }

        var nodos = xml.GetElementsByTagName("Signature", SignedXml.XmlDsigNamespaceUrl);
        if (nodos.Count != 1) return false;
        var firmado = new SignedXml(xml);
        firmado.LoadXml((XmlElement)nodos[0]!);
        if (certificadoEsperado is not null) return firmado.CheckSignature(certificadoEsperado, verifySignatureOnly: true);
        var incluido = firmado.KeyInfo.OfType<KeyInfoX509Data>().SelectMany(d => d.Certificates?.OfType<X509Certificate2>() ?? []).FirstOrDefault();
        return incluido is not null && firmado.CheckSignature(incluido, verifySignatureOnly: true);
    }

    public void Dispose()
    {
        if (certificado.IsValueCreated) certificado.Value?.Dispose();
    }
}
