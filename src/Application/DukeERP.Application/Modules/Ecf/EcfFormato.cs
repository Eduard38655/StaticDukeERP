using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DukeERP.Application.Modules.Ecf;

/// <summary>Formatos de texto, fechas e importes que produce el legacy en sus XML e-CF.</summary>
public static partial class EcfFormato
{
    private static readonly CultureInfo Invariante = CultureInfo.InvariantCulture;

    /// <summary>Fechas del XML: dd-MM-yyyy [C].</summary>
    public static string Fecha(DateTime fecha) => fecha.ToString("dd-MM-yyyy", Invariante);

    /// <summary>
    /// FechaHoraFirma: dd-MM-yyyy HH:mm:ss. Diferencia deliberada: xFirmaRd.dll usa "hh" (12 horas, sin AM/PM),
    /// de modo que una firma a las 15:00 quedaba como 03:00; aquí se usa 24 horas como exige la DGII.
    /// </summary>
    public static string FechaHora(DateTime fecha) => fecha.ToString("dd-MM-yyyy HH:mm:ss", Invariante);

    /// <summary>Importes con dos decimales y punto [C: 5130.00].</summary>
    public static string Monto(decimal monto) => decimal.Round(monto, 2, MidpointRounding.AwayFromZero).ToString("0.00", Invariante);

    /// <summary>Importe con cuatro decimales en la URL del timbre [C: MontoTotal=5130.0000].</summary>
    public static string MontoTimbre(decimal monto) => decimal.Round(monto, 2, MidpointRounding.AwayFromZero).ToString("0.0000", Invariante);

    /// <summary>Tasa ITBIS como entero [C: ITBIS1 = 18].</summary>
    public static string Tasa(decimal tasa) => decimal.Round(tasa, 0).ToString("0", Invariante);

    public static decimal Redondear(decimal monto) => decimal.Round(monto, 2, MidpointRounding.AwayFromZero);

    /// <summary>Códigos internos rellenos con ceros [C: CodigoVendedor 00005, CodigoInternoComprador 00025, CodigoItem 003224].</summary>
    public static string Codigo(string? valor, int ancho)
    {
        var texto = (valor ?? "").Trim();
        return texto.Length > 0 && texto.All(char.IsAsciiDigit) ? texto.PadLeft(ancho, '0') : texto;
    }

    /// <summary>RNC/cédula sin guiones ni espacios; null si no queda un RNC (9) o cédula (11) válido.</summary>
    public static string? Rnc(string? valor)
    {
        var digitos = new string((valor ?? "").Where(char.IsAsciiDigit).ToArray());
        return digitos.Length is 9 or 11 ? digitos : null;
    }

    /// <summary>
    /// Depuración de textos [C sobre 6 429 NombreItem y 7 938 RazonSocialComprador legacy]: Ñ→N y vocales acentuadas
    /// sin tilde; solo se conservan letras y dígitos ASCII, espacio, punto, coma y barra. Se quitan guiones,
    /// paréntesis, #, +, $, %, *, llaves y corchetes. Los espacios internos se conservan; se recortan los extremos.
    /// </summary>
    public static string Texto(string? valor, int maximo)
    {
        if (string.IsNullOrWhiteSpace(valor)) return "";
        // El legacy corta el texto original al máximo ANTES de depurarlo [C 4 nombres de devoluciones].
        var original = valor.TrimStart();
        var normalizado = (original.Length > maximo ? original[..maximo] : original).Normalize(NormalizationForm.FormD);
        var salida = new StringBuilder(normalizado.Length);
        foreach (var caracter in normalizado)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) == UnicodeCategory.NonSpacingMark) continue;
            if ((char.IsAsciiLetterOrDigit(caracter)) || caracter is ' ' or '.' or ',' or '/') salida.Append(caracter);
        }

        var texto = salida.ToString().Trim();
        return texto.Length > maximo ? texto[..maximo].TrimEnd() : texto;
    }

    /// <summary>Correo: se conserva tal cual si tiene forma válida; si no, se omite.</summary>
    public static string? Correo(string? valor)
    {
        var texto = valor?.Trim();
        return !string.IsNullOrEmpty(texto) && texto.Length <= 80 && CorreoRegex().IsMatch(texto) ? texto : null;
    }

    /// <summary>Teléfono emisor: formato ###-###-#### exigido por la DGII; otros formatos se omiten.</summary>
    public static string? Telefono(string? valor)
    {
        var texto = valor?.Trim();
        if (string.IsNullOrEmpty(texto)) return null;
        if (TelefonoRegex().IsMatch(texto)) return texto;
        var digitos = new string(texto.Where(char.IsAsciiDigit).ToArray());
        return digitos.Length == 10 ? $"{digitos[..3]}-{digitos[3..6]}-{digitos[6..]}" : null;
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex CorreoRegex();

    [GeneratedRegex(@"^\d{3}-\d{3}-\d{4}$", RegexOptions.CultureInvariant)]
    internal static partial Regex TelefonoRegex();
}
