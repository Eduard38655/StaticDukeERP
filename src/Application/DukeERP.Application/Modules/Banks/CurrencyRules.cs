using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.Banks;

/// <summary>
/// Reglas de dbo.invdbfmonedas (desmon nvarchar(50), abrmon nchar(10), tasmon numeric(18,6), codigo_iso char(4)).
/// El legacy no tiene programa propio de monedas: se autoriza con 705 FECHA Y TASA, el proceso que mantiene la tasa
/// [inferido]. La moneda 1 (PESOS, RD$) es la moneda local de todos los documentos [confirmado por datos].
/// </summary>
public static class CurrencyRules
{
    public const int ProgramaFechaTasa = 705;
    public const int MonedaLocal = 1;
    private const decimal TasaMaxima = 999_999_999_999.999999m;

    public static Error? Validar(TypeCurrency currency, int? currencyId = null)
    {
        ArgumentNullException.ThrowIfNull(currency);
        var descripcion = currency.desmon?.Trim() ?? string.Empty;
        var abreviatura = currency.abrmon?.Trim() ?? string.Empty;
        if (descripcion.Length is 0 or > 50)
            return Error.Validation("Monedas.Descripcion", "La descripción es obligatoria y admite hasta 50 caracteres.");
        if (abreviatura.Length is 0 or > 10)
            return Error.Validation("Monedas.Abreviatura", "La abreviatura es obligatoria y admite hasta 10 caracteres.");
        if (currency.tasmon <= 0 || currency.tasmon > TasaMaxima || decimal.Round(currency.tasmon, 6) != currency.tasmon)
            return Error.Validation("Monedas.Tasa", "La tasa debe ser mayor que cero y tener como máximo seis decimales.");
        if (currency.codigoIso is < 1 or > 999)
            return Error.Validation("Monedas.CodigoIso", "El código ISO numérico debe estar entre 1 y 999.");
        if (currency.nulo is not (0 or 1))
            return Error.Validation("Monedas.Estado", "El estado debe ser 0 (activa) o 1 (inactiva).");
        if (currencyId == MonedaLocal && (currency.tasmon != 1 || currency.nulo != 0))
            return Error.Conflict("Monedas.MonedaLocal", "La moneda local debe permanecer activa y con tasa 1.");
        return null;
    }

    /// <summary>Copia normalizada (textos recortados) para persistir.</summary>
    public static TypeCurrency Normalizar(TypeCurrency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        return currency with { desmon = currency.desmon?.Trim(), abrmon = currency.abrmon?.Trim() ?? string.Empty };
    }
}
