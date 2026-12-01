using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Infrastructure.Modules.Accounting;

/// <summary>
/// 654 Diario general por páginas con lectura por conjuntos (cabeceras + líneas de la página en dos sentencias)
/// y totales globales del filtro calculados en SQL: IIf(Nulo=0, MonDeb/MonCre, 0) del FRX conrepdiario001.
/// </summary>
internal static class AccountingJournalPageQuery
{
    private const string PageSql = """
        WITH headers AS (
            SELECT RTRIM(h.numreg) AS Number, h.fecreg AS Date, RTRIM(h.refreg) AS Reference, RTRIM(h.codtip) AS Type,
                h.conreg AS Concept, h.totdeb AS Debits, h.totcre AS Credits, h.nulo AS RawCancellationStatus,
                h.estreg AS RawPostingStatus, h.conreg2 AS Concept2, h.conreg3 AS Concept3, RTRIM(h.ncfreg) AS Ncf,
                h.codusu AS UserId, h.fecha_registro AS CreatedAt, h.feccan AS CancelledAt, h.usucan AS CancelledBy,
                h.notcan AS CancellationReason, COUNT(*) OVER(PARTITION BY h.numreg) AS IdentityCount
            FROM dbo.condbfregistros h
            WHERE h.fecreg >= @From AND h.fecreg < @ToExclusive
        ), filtered AS (
            SELECT * FROM headers
            WHERE (@Number IS NULL OR Number LIKE @Number ESCAPE '^')
              AND (@Reference IS NULL OR Reference LIKE @Reference ESCAPE '^')
              AND (@Type IS NULL OR Type = @Type)
              AND (@Status = 'all' OR (@Status = 'active' AND RawCancellationStatus = 0)
                   OR (@Status = 'cancelled' AND RawCancellationStatus = 1))
        ), page AS (
            SELECT * FROM filtered ORDER BY Date, Number
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
        )
        SELECT page.*, t.Description AS TypeDescription, COALESCE(t.Matches, 0) AS TypeMatches, totals.TotalItems,
            totals.Ambiguous, sums.TotalDebits, sums.TotalCredits
        FROM (SELECT COUNT(*) AS TotalItems, SUM(CASE WHEN IdentityCount > 1 THEN 1 ELSE 0 END) AS Ambiguous FROM filtered) totals
        CROSS JOIN (
            SELECT COALESCE(SUM(d.mondeb), 0) AS TotalDebits, COALESCE(SUM(d.moncre), 0) AS TotalCredits
            FROM dbo.condbfdetregistros d
            WHERE d.numreg IN (SELECT f.Number FROM filtered f WHERE f.RawCancellationStatus = 0)
        ) sums
        LEFT JOIN page ON 1 = 1
        LEFT JOIN (SELECT codtip, COUNT(*) AS Matches, CASE WHEN COUNT(*) = 1 THEN MAX(destip) END AS Description
            FROM dbo.condbftipos GROUP BY codtip) t ON t.codtip = page.Type
        ORDER BY page.Date, page.Number;
        """;

    private const string LinesSql = """
        SELECT RTRIM(d.numreg) AS Number, d.idregistro AS Id, d.orden AS [Order], RTRIM(d.codcue) AS AccountCode,
            c.Description AS AccountDescription, d.mondeb AS Debit, d.moncre AS Credit, COALESCE(c.Matches, 0) AS AccountMatches
        FROM dbo.condbfdetregistros d
        LEFT JOIN (SELECT codcue, COUNT(*) AS Matches, CASE WHEN COUNT(*) = 1 THEN MAX(descue) END AS Description
            FROM dbo.condbfcatalogo GROUP BY codcue) c ON c.codcue = d.codcue
        WHERE d.numreg IN @Numbers
        ORDER BY d.numreg, d.orden, d.idregistro;
        """;

    public static async Task<Result<AccountingJournalReportPage>> ExecuteAsync(ISqlConnectionFactory factory,
        AccountingHistoryFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } error) return Result<AccountingJournalReportPage>.Failure(error);
        await using var connection = await factory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync(new CommandDefinition(PageSql, new
        {
            From = filter.From.ToDateTime(TimeOnly.MinValue),
            ToExclusive = filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue),
            Number = LedgerSql.Search(filter.Number), Reference = LedgerSql.Search(filter.Reference),
            Type = string.IsNullOrWhiteSpace(filter.Type) ? null : filter.Type.Trim(), filter.Status,
            Offset = (filter.Page - 1) * filter.PageSize, filter.PageSize
        }, commandTimeout: 60, cancellationToken: cancellationToken))).Cast<IDictionary<string, object>>().ToArray();
        if (rows.Length > 0 && LedgerSql.Int(rows[0], "Ambiguous") > 0)
        {
            return Result<AccountingJournalReportPage>.Failure(Error.Conflict("Accounting.AmbiguousIdentity",
                "Hay números de asiento repetidos en el rango. No se puede emitir el diario sin ambigüedad."));
        }

        var headers = rows.Where(row => row["Number"] is not null and not DBNull).ToArray();
        var numbers = headers.Select(row => LedgerSql.Text(row, "Number")!).ToArray();
        var lines = numbers.Length == 0
            ? []
            : (await connection.QueryAsync(new CommandDefinition(LinesSql, new { Numbers = numbers },
                commandTimeout: 60, cancellationToken: cancellationToken))).Cast<IDictionary<string, object>>().ToArray();
        var byNumber = lines.GroupBy(row => LedgerSql.Text(row, "Number")!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);

        var documents = headers.Select(row => Document(row, byNumber.GetValueOrDefault(LedgerSql.Text(row, "Number")!) ?? [])).ToArray();
        var total = rows.Length == 0 ? 0 : LedgerSql.Int(rows[0], "TotalItems");
        return Result<AccountingJournalReportPage>.Success(new(DateTime.UtcNow, filter.From, filter.To, documents,
            filter.Page, filter.PageSize, total, total == 0 ? 0 : (int)Math.Ceiling(total / (double)filter.PageSize),
            rows.Length == 0 ? 0 : LedgerSql.Dec(rows[0], "TotalDebits"), rows.Length == 0 ? 0 : LedgerSql.Dec(rows[0], "TotalCredits")));
    }

    private static AccountingJournalDetail Document(IDictionary<string, object> row, IReadOnlyList<IDictionary<string, object>> lineRows)
    {
        var header = new AccountingJournalHeader(LedgerSql.Text(row, "Number")!, LedgerSql.Date(row, "Date"),
            LedgerSql.Text(row, "Reference") ?? "", LedgerSql.Text(row, "Type") ?? "", LedgerSql.Text(row, "Concept") ?? "",
            LedgerSql.Dec(row, "Debits"), LedgerSql.Dec(row, "Credits"), LedgerSql.Int(row, "RawCancellationStatus"),
            LedgerSql.Int(row, "RawPostingStatus"));
        var lines = lineRows.Select(line => new AccountingJournalLine(LedgerSql.Int(line, "Id"), LedgerSql.Int(line, "Order"),
            LedgerSql.Text(line, "AccountCode") ?? "", LedgerSql.Text(line, "AccountDescription"),
            LedgerSql.Dec(line, "Debit"), LedgerSql.Dec(line, "Credit"))).ToArray();
        var debits = lines.Sum(line => line.Debit);
        var credits = lines.Sum(line => line.Credit);
        var warnings = new List<string>();
        if (debits != header.Debits || credits != header.Credits)
            warnings.Add("Los totales guardados no coinciden con la suma de las líneas. Se muestran ambos valores sin modificarlos.");
        if (LedgerSql.Int(row, "TypeMatches") != 1) warnings.Add("El tipo de asiento no tiene una descripción inequívoca.");
        if (lineRows.Any(line => LedgerSql.Int(line, "AccountMatches") != 1))
            warnings.Add("Algunas cuentas están ausentes o repetidas en el catálogo; se conservan sus líneas.");
        if (lines.Length == 0) warnings.Add("El asiento no tiene líneas guardadas.");
        return new AccountingJournalDetail(header, LedgerSql.Text(row, "Concept2"), LedgerSql.Text(row, "Concept3"),
            LedgerSql.Text(row, "Ncf") ?? "", LedgerSql.Int(row, "UserId"),
            row["CreatedAt"] is null or DBNull ? null : LedgerSql.Date(row, "CreatedAt"),
            LedgerSql.Date(row, "CancelledAt"), LedgerSql.Int(row, "CancelledBy"), LedgerSql.Text(row, "CancellationReason") ?? "",
            LedgerSql.Text(row, "TypeDescription"), lines, debits, credits, warnings);
    }
}

internal static class LedgerSql
{
    public static string? Text(IDictionary<string, object> row, string key) =>
        row[key] is null or DBNull ? null : Convert.ToString(row[key], CultureInfo.InvariantCulture)?.TrimEnd();
    public static int Int(IDictionary<string, object> row, string key) =>
        row[key] is null or DBNull ? 0 : Convert.ToInt32(row[key], CultureInfo.InvariantCulture);
    public static decimal Dec(IDictionary<string, object> row, string key) =>
        row[key] is null or DBNull ? 0m : Convert.ToDecimal(row[key], CultureInfo.InvariantCulture);
    public static DateTime Date(IDictionary<string, object> row, string key) =>
        row[key] is null or DBNull ? default : Convert.ToDateTime(row[key], CultureInfo.InvariantCulture);
    public static string? Search(string? value) => string.IsNullOrWhiteSpace(value) ? null :
        "%" + value.Trim().Replace("^", "^^", StringComparison.Ordinal).Replace("%", "^%", StringComparison.Ordinal)
            .Replace("_", "^_", StringComparison.Ordinal).Replace("[", "^[", StringComparison.Ordinal) + "%";
}
