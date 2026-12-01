using System.Text.RegularExpressions;

namespace DukeERP.Application.Modules.Ecf;

/// <summary>URL del timbre (código QR) con el formato que guardó el legacy en gendbfencf_respuesta.url [C].</summary>
public static class EcfTimbre
{
    public static string Url(EcfDocumentoFuente fuente, string ambiente, string codigoSeguridad, DateTime fechaHoraFirma,
        string urlBase = "https://ecf.dgii.gov.do", string urlBaseResumen = "https://fc.dgii.gov.do")
    {
        ArgumentNullException.ThrowIfNull(fuente);
        var rncEmisor = EcfFormato.Rnc(fuente.Emisor.Rnc) ?? fuente.Emisor.Rnc.Trim();
        var codigo = Uri.EscapeDataString(codigoSeguridad);
        var ruta = string.IsNullOrWhiteSpace(ambiente) ? "testecf" : ambiente.Trim();
        if (fuente.UsaResumen)
        {
            // [C] https://fc.dgii.gov.do/ecf/ConsultaTimbreFC?RncEmisor=..&ENCF=..&MontoTotal=695.0000&CodigoSeguridad=..
            return $"{urlBaseResumen.TrimEnd('/')}/{ruta}/ConsultaTimbreFC?RncEmisor={rncEmisor}&ENCF={fuente.Ncf.Trim()}" +
                $"&MontoTotal={EcfFormato.MontoTimbre(fuente.MontoTotal)}&CodigoSeguridad={codigo}";
        }

        // [C] .../ConsultaTimbre?RncEmisor=&RncComprador=&ENCF=&FechaEmision=&MontoTotal=&FechaFirma=dd-MM-yyyy%20HH:mm:ss&CodigoSeguridad=
        var rncComprador = EcfFormato.Rnc(fuente.Comprador?.Rnc) ?? "";
        return $"{urlBase.TrimEnd('/')}/{ruta}/ConsultaTimbre?RncEmisor={rncEmisor}&RncComprador={rncComprador}&ENCF={fuente.Ncf.Trim()}" +
            $"&FechaEmision={EcfFormato.Fecha(fuente.FechaEmision)}&MontoTotal={EcfFormato.MontoTimbre(fuente.MontoTotal)}" +
            $"&FechaFirma={EcfFormato.FechaHora(fechaHoraFirma).Replace(" ", "%20", StringComparison.Ordinal)}&CodigoSeguridad={codigo}";
    }
}

/// <summary>
/// Oculta tokens DGII que el legacy dejó en gendbfencf_respuesta: el campo mensaje incluye «Token: eyJ…» y, en los
/// RFCE, trackid guarda el JWT de sesión. Ninguna consulta debe exponerlos (SPEC 13).
/// </summary>
public static partial class EcfRedaccion
{
    public const string Oculto = "[token oculto]";

    public static string? Texto(string? valor) =>
        valor is null ? null : JwtRegex().Replace(TokenLineaRegex().Replace(valor, "Token: " + Oculto), Oculto);

    /// <summary>Un trackId que en realidad es un JWT se oculta por completo.</summary>
    public static string TrackId(string? valor)
    {
        var texto = valor?.Trim() ?? "";
        return JwtRegex().IsMatch(texto) ? Oculto : texto;
    }

    [GeneratedRegex(@"eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+(\.[A-Za-z0-9_\-]*)?", RegexOptions.CultureInvariant)]
    private static partial Regex JwtRegex();

    [GeneratedRegex(@"Token:\s*\S+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex TokenLineaRegex();
}
