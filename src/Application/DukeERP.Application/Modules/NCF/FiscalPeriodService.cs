using System.Globalization;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.NCF;

/// <summary>Fila de un formato DGII (606/607/608) con las columnas de ncfdbfdet60x en minúsculas.</summary>
public sealed class FiscalRow : Dictionary<string, object?>
{
    public FiscalRow() : base(StringComparer.OrdinalIgnoreCase) { }
}

public sealed record FiscalCompany(string Rnc, string Name);

public sealed record StoredFiscalHeader(int Numreg, DateTime Fecreg, string Perenv, int Canreg, decimal Totreg, decimal Totitb, int Codusu);

public sealed record FiscalPeriodData(int Format, string Period, FiscalCompany Company, IReadOnlyList<FiscalRow> Rows,
    int Count, decimal TotalAmount, decimal TotalItbis, decimal TotalItbisRetained, decimal TotalIsrRetained,
    IReadOnlyList<StoredFiscalHeader> Stored, IReadOnlyList<string> Warnings);

public sealed record FiscalGenerationResult(int Numreg, string Process, int Count);

public sealed record CreditNoteRow(DateTime Date, string Number, string Invoice, string Customer, string Rnc, string Ncf,
    string ModifiedNcf, decimal Amount, decimal Itbis, decimal Total, int Kind);

public sealed record CreditNotesReport(DateOnly From, DateOnly To, IReadOnlyList<CreditNoteRow> Rows,
    decimal TotalAmount, decimal TotalItbis, decimal Total);

public interface IFiscalPeriodStore
{
    Task<FiscalCompany> GetCompanyAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FiscalRow>> ReadSourceAsync(int format, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StoredFiscalHeader>> GetStoredHeadersAsync(int format, string period, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FiscalRow>> ReadStoredAsync(int format, int numreg, CancellationToken cancellationToken = default);

    /// <summary>Bloquea, relee las cabeceras del período, aplica <paramref name="decide"/> y ejecuta pa_ncf_60x.</summary>
    Task<Result<int>> SaveAsync(int format, string period, FiscalCompany company, IReadOnlyList<FiscalRow> rows, int user,
        Func<IReadOnlyList<StoredFiscalHeader>, Result<int>> decide, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CreditNoteRow>> GetCreditNotesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
}

public interface IFiscalPeriodService
{
    Task<Result<FiscalPeriodData>> PreviewAsync(int format, string period, CancellationToken cancellationToken = default);
    Task<Result<FiscalGenerationResult>> GenerateAsync(int format, string period, int user, CancellationToken cancellationToken = default);
    Task<Result<FiscalPeriodData>> GetStoredAsync(int format, string period, CancellationToken cancellationToken = default);
    Task<Result<string>> ExportTxtAsync(int format, string period, CancellationToken cancellationToken = default);
    Task<Result<CreditNotesReport>> GetCreditNotesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
}

public sealed class FiscalPeriodService(IFiscalPeriodStore store) : IFiscalPeriodService
{
    public static bool IsFormat(int format) => format is 606 or 607 or 608;

    /// <summary>Período DGII AAAAMM (acepta AAAA-MM).</summary>
    public static (DateOnly From, DateOnly To)? ParsePeriod(string? period, out string normalized)
    {
        normalized = period?.Trim().Replace("-", "", StringComparison.Ordinal) ?? "";
        if (normalized.Length != 6 || !normalized.All(char.IsAsciiDigit)) return null;
        var year = int.Parse(normalized[..4], CultureInfo.InvariantCulture);
        var month = int.Parse(normalized[4..], CultureInfo.InvariantCulture);
        if (year < 2000 || month is < 1 or > 12) return null;
        var from = new DateOnly(year, month, 1);
        return (from, from.AddMonths(1).AddDays(-1));
    }

    public async Task<Result<FiscalPeriodData>> PreviewAsync(int format, string period, CancellationToken cancellationToken = default)
    {
        if (Validate(format, period, out var normalized) is not { } range) return Result<FiscalPeriodData>.Failure(InvalidInput());
        var company = await store.GetCompanyAsync(cancellationToken);
        var rows = await store.ReadSourceAsync(format, range.From, range.To, cancellationToken);
        var stored = await store.GetStoredHeadersAsync(format, normalized, cancellationToken);
        return Result<FiscalPeriodData>.Success(Build(format, normalized, company, rows, stored));
    }

    public async Task<Result<FiscalGenerationResult>> GenerateAsync(int format, string period, int user, CancellationToken cancellationToken = default)
    {
        if (user <= 0) return Result<FiscalGenerationResult>.Failure(Error.Unauthorized("Fiscal.ActorRequired", "No se pudo identificar al usuario."));
        if (Validate(format, period, out var normalized) is not { } range) return Result<FiscalGenerationResult>.Failure(InvalidInput());
        var company = await store.GetCompanyAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(company.Rnc))
            return Result<FiscalGenerationResult>.Failure(Error.Validation("Fiscal.CompanyRnc", "La empresa no tiene RNC configurado."));
        var rows = await store.ReadSourceAsync(format, range.From, range.To, cancellationToken);
        if (rows.Count == 0)
            return Result<FiscalGenerationResult>.Failure(Error.Validation("Fiscal.EmptyPeriod", "No hay comprobantes para el período."));
        var process = "INSERTAR";
        var saved = await store.SaveAsync(format, normalized, company, rows, user, stored =>
        {
            var decision = DecideProcess(format, stored);
            if (decision.IsSuccess) process = decision.Value == 0 ? "INSERTAR" : "MODIFICAR";
            return decision;
        }, cancellationToken);
        return saved.IsSuccess
            ? Result<FiscalGenerationResult>.Success(new FiscalGenerationResult(saved.Value, process, rows.Count))
            : Result<FiscalGenerationResult>.Failure(saved.Error);
    }

    /// <summary>
    /// Devuelve 0 para INSERTAR o el numreg a MODIFICAR. pa_ncf_607/608 no tienen control por período
    /// (crearían cabeceras duplicadas): si ya existe una se modifica esa. pa_ncf_608 MODIFICAR borra
    /// ncfdbfdet607 en lugar de ncfdbfdet608 (defecto heredado): regenerar un 608 existente se bloquea para no
    /// destruir el detalle 607 de otro período.
    /// </summary>
    public static Result<int> DecideProcess(int format, IReadOnlyList<StoredFiscalHeader> stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        if (stored.Count == 0) return Result<int>.Success(0);
        if (stored.Count > 1)
            return Result<int>.Failure(Error.Conflict("Fiscal.DuplicatePeriod", "El período tiene más de una cabecera guardada. Revise los datos antes de regenerar."));
        if (format == 608)
            return Result<int>.Failure(Error.Conflict("Fiscal.Regenerate608Blocked",
                "El 608 de este período ya fue generado. Regenerarlo con el procedimiento actual borraría detalle del 607; la regeneración queda bloqueada."));
        return Result<int>.Success(stored[0].Numreg);
    }

    public async Task<Result<FiscalPeriodData>> GetStoredAsync(int format, string period, CancellationToken cancellationToken = default)
    {
        if (Validate(format, period, out var normalized) is null) return Result<FiscalPeriodData>.Failure(InvalidInput());
        var stored = await store.GetStoredHeadersAsync(format, normalized, cancellationToken);
        if (stored.Count == 0) return Result<FiscalPeriodData>.Failure(Error.NotFound("Fiscal.NotGenerated", "El período no ha sido generado."));
        if (stored.Count > 1) return Result<FiscalPeriodData>.Failure(Error.Conflict("Fiscal.DuplicatePeriod", "El período tiene más de una cabecera guardada."));
        var company = await store.GetCompanyAsync(cancellationToken);
        var rows = await store.ReadStoredAsync(format, stored[0].Numreg, cancellationToken);
        return Result<FiscalPeriodData>.Success(Build(format, normalized, company, rows, stored));
    }

    public async Task<Result<string>> ExportTxtAsync(int format, string period, CancellationToken cancellationToken = default)
    {
        var data = await GetStoredAsync(format, period, cancellationToken);
        return data.IsSuccess
            ? Result<string>.Success(DgiiTxtBuilder.Build(format, data.Value!.Company.Rnc, data.Value.Period, data.Value.Rows))
            : Result<string>.Failure(data.Error);
    }

    public async Task<Result<CreditNotesReport>> GetCreditNotesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        if (from > to || from.Year < 1753 || to.DayNumber - from.DayNumber > 3660)
            return Result<CreditNotesReport>.Failure(Error.Validation("Fiscal.InvalidFilter", "Revise el rango de fechas (máximo 10 años)."));
        var rows = await store.GetCreditNotesAsync(from, to, cancellationToken);
        return Result<CreditNotesReport>.Success(new CreditNotesReport(from, to, rows, rows.Sum(row => row.Amount),
            rows.Sum(row => row.Itbis), rows.Sum(row => row.Total)));
    }

    private static (DateOnly From, DateOnly To)? Validate(int format, string period, out string normalized)
    {
        normalized = "";
        return IsFormat(format) ? ParsePeriod(period, out normalized) : null;
    }

    private static FiscalPeriodData Build(int format, string period, FiscalCompany company, IReadOnlyList<FiscalRow> rows,
        IReadOnlyList<StoredFiscalHeader> stored)
    {
        var warnings = new List<string>();
        if (format == 608 && rows.Any(row => Int(row, "codtip") is < 1 or > 10))
            warnings.Add("Hay anulaciones con código fuera del catálogo DGII (1 a 10). Corrija el motivo antes de enviar el 608.");
        if (format == 606 && rows.Any(row => Date(row, "fecpag") is null))
            warnings.Add("Hay compras sin fecha de pago registrada; se reportan como forma de pago a crédito.");
        if (rows.Any(row => string.IsNullOrWhiteSpace(Text(row, format == 606 ? "rncsup" : "rnccli")) && format != 608))
            warnings.Add("Hay comprobantes sin RNC o cédula.");
        if (stored.Count > 1) warnings.Add("El período tiene más de una cabecera guardada.");
        return new FiscalPeriodData(format, period, company, rows, rows.Count, rows.Sum(row => Dec(row, "monfac")), rows.Sum(row => Dec(row, "monitb")),
            rows.Sum(row => Dec(row, format == 606 ? "itbret" : "itbis_retenido")), rows.Sum(row => Dec(row, format == 606 ? "isrret" : "retencion_renta")),
            stored, warnings);
    }

    private static Error InvalidInput() => Error.Validation("Fiscal.InvalidPeriod", "Indique un formato (606, 607 o 608) y un período AAAAMM válido.");

    internal static decimal Dec(FiscalRow row, string key) =>
        row.TryGetValue(key, out var value) && value is not null and not DBNull ? Convert.ToDecimal(value, CultureInfo.InvariantCulture) : 0m;
    internal static int Int(FiscalRow row, string key) =>
        row.TryGetValue(key, out var value) && value is not null and not DBNull ? Convert.ToInt32(value, CultureInfo.InvariantCulture) : 0;
    internal static string Text(FiscalRow row, string key) =>
        row.TryGetValue(key, out var value) && value is not null and not DBNull ? Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim() ?? "" : "";
    /// <summary>Fecha o null (1900-01-01 = vacío en las tablas NOT NULL).</summary>
    internal static DateTime? Date(FiscalRow row, string key) =>
        row.TryGetValue(key, out var value) && value is DateTime date && date.Year > 1900 ? date : null;
}

/// <summary>
/// Archivo TXT de envío DGII (Norma 07-2018, formatos 606/607/608): encabezado «60X|RNC|AAAAMM|cantidad» y una línea por
/// comprobante con campos separados por «|». Fechas AAAAMMDD; importes con punto decimal y 2 decimales; los importes
/// opcionales en cero y las fechas vacías se dejan en blanco. Formato tomado de la norma pública (inferido: el legacy no
/// conserva plantilla ni fuente del exportador).
/// </summary>
public static class DgiiTxtBuilder
{
    public static string Build(int format, string rnc, string period, IReadOnlyList<FiscalRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var lines = new List<string> { string.Join('|', format.ToString(CultureInfo.InvariantCulture), Clean(rnc), period, rows.Count.ToString(CultureInfo.InvariantCulture)) };
        foreach (var row in rows.OrderBy(row => FiscalPeriodService.Int(row, "ordreg")))
        {
            lines.Add(format switch
            {
                606 => string.Join('|',
                    Clean(T(row, "rncsup")), IdType(row, "tipfac"), FiscalPeriodService.Int(row, "tipobs").ToString("00", CultureInfo.InvariantCulture),
                    T(row, "ncfreg"), T(row, "commod"), D(row, "fecfac"), D(row, "fecpag"),
                    M(row, "montoser", true), M(row, "montobie", true), M(row, "monfac", true), M(row, "monitb", true),
                    M(row, "itbret"), M(row, "monitbpro"), M(row, "monitbcos"), M(row, "monitbade"), M(row, "monitbcom"),
                    FiscalPeriodService.Int(row, "codtipret") is var tipo and > 0 ? tipo.ToString(CultureInfo.InvariantCulture) : "",
                    M(row, "isrret"), M(row, "monisrper"), M(row, "monimpsel"), M(row, "monotros"), M(row, "monpro"),
                    FiscalPeriodService.Int(row, "forpag").ToString("00", CultureInfo.InvariantCulture)),
                607 => string.Join('|',
                    Clean(T(row, "rnccli")), IdType(row, "tipreg"), T(row, "ncfreg"), T(row, "ncfmod"),
                    (T(row, "tipo_ingreso") is { Length: > 0 } ingreso ? ingreso : "01").PadLeft(2, '0'),
                    D(row, "fecfac"), D(row, "fecha_retencion"), M(row, "monfac", true), M(row, "monitb", true),
                    M(row, "itbis_retenido"), M(row, "itbis_percibido"), M(row, "retencion_renta"), M(row, "isr_percibido"),
                    M(row, "selectivo_consumo"), M(row, "otros_impuestos_tasa"), M(row, "propina_ley"),
                    M(row, "venta_efectivo"), M(row, "venta_cheque"), M(row, "venta_tarjeta"), M(row, "venta_credito"),
                    M(row, "venta_bonos"), M(row, "venta_permuta"), M(row, "venta_otras_formas")),
                608 => string.Join('|', T(row, "ncfreg"), D(row, "fecfac"),
                    FiscalPeriodService.Int(row, "codtip").ToString("00", CultureInfo.InvariantCulture)),
                _ => throw new ArgumentOutOfRangeException(nameof(format))
            });
        }

        return string.Join("\r\n", lines) + "\r\n";
    }

    private static string T(FiscalRow row, string key) => FiscalPeriodService.Text(row, key).Replace("|", "", StringComparison.Ordinal);
    private static string Clean(string value) => value.Replace("-", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal).Trim();
    private static string IdType(FiscalRow row, string key) => FiscalPeriodService.Int(row, key) is var type and (1 or 2) ? type.ToString(CultureInfo.InvariantCulture) : "";
    private static string D(FiscalRow row, string key) => FiscalPeriodService.Date(row, key)?.ToString("yyyyMMdd", CultureInfo.InvariantCulture) ?? "";

    private static string M(FiscalRow row, string key, bool required = false)
    {
        var value = FiscalPeriodService.Dec(row, key);
        return value == 0 && !required ? "" : value.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
