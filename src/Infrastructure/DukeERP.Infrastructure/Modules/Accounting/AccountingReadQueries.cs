using System.Data;
using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Infrastructure.Modules.Accounting;

public sealed class AccountingReadQueries(ISqlConnectionFactory connectionFactory) : IAccountingReadQueries
{
    private const string HeaderSql = """
        SELECT RTRIM(h.numreg) AS Number,h.fecreg AS Date,RTRIM(h.refreg) AS Reference,
            RTRIM(h.codtip) AS Type,h.conreg AS Concept,h.totdeb AS Debits,h.totcre AS Credits,
            h.nulo AS RawCancellationStatus,h.estreg AS RawPostingStatus,
            COUNT(*) OVER(PARTITION BY h.numreg) AS IdentityCount
        FROM dbo.condbfregistros h
        """;

    private const string DetailHeaderSql = """
        SELECT TOP (2) RTRIM(h.numreg) AS Number,h.fecreg AS Date,RTRIM(h.refreg) AS Reference,
            RTRIM(h.codtip) AS Type,h.conreg AS Concept,h.totdeb AS Debits,h.totcre AS Credits,
            h.nulo AS RawCancellationStatus,h.estreg AS RawPostingStatus,
            h.conreg2 AS Concept2,h.conreg3 AS Concept3,RTRIM(h.ncfreg) AS Ncf,h.codusu AS UserId,
            h.fecha_registro AS CreatedAt,h.feccan AS CancelledAt,h.usucan AS CancelledBy,h.notcan AS CancellationReason,
            t.Description AS TypeDescription,COALESCE(t.Matches,0) AS TypeMatches
        FROM dbo.condbfregistros h
        LEFT JOIN (SELECT codtip,COUNT(*) AS Matches,CASE WHEN COUNT(*)=1 THEN MAX(destip) END AS Description
            FROM dbo.condbftipos GROUP BY codtip) t ON t.codtip=h.codtip
        WHERE h.numreg=@Number;
        """;

    public async Task<Result<IReadOnlyList<AccountingCatalogAccount>>> GetCatalogAsync(
        string? search, bool includeInactive, CancellationToken cancellationToken = default)
    {
        if (search?.Length > 70) return Result<IReadOnlyList<AccountingCatalogAccount>>.Failure(
            Error.Validation("Accounting.InvalidFilter", "La búsqueda no puede superar 70 caracteres."));
        const string sql = """
            WITH catalog AS (
                SELECT RTRIM(codcue) AS Code,descue AS Description,RTRIM(cuecon) AS ParentCode,
                    tipcue AS Type,natcue AS Nature,grucue AS [Group],nivcue AS Level,
                    debini AS InitialDebits,creini AS InitialCredits,nulo AS RawStatus,feccue AS CreatedAt,
                    COUNT(*) OVER(PARTITION BY codcue) AS IdentityCount
                FROM dbo.condbfcatalogo
            )
            SELECT * FROM catalog WHERE (@IncludeInactive=1 OR RawStatus=0)
                AND (@Search IS NULL OR Code LIKE @Search ESCAPE '^' OR Description LIKE @Search ESCAPE '^')
            ORDER BY Code;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync(new CommandDefinition(sql,
            new { IncludeInactive = includeInactive, Search = SearchValue(search) }, commandTimeout: 15,
            cancellationToken: cancellationToken))).Select(AsRow).ToArray();
        if (rows.Any(row => Value<int>(row, "IdentityCount") != 1))
            return Result<IReadOnlyList<AccountingCatalogAccount>>.Failure(Ambiguous());
        return Result<IReadOnlyList<AccountingCatalogAccount>>.Success(rows.Select(row => new AccountingCatalogAccount(
            Text(row, "Code")!, Text(row, "Description")!, Text(row, "ParentCode")!,
            Value<decimal>(row, "Type"), Value<decimal>(row, "Nature"), Value<decimal>(row, "Group"),
            Value<int>(row, "Level"), Value<decimal>(row, "InitialDebits"), Value<decimal>(row, "InitialCredits"),
            Value<decimal>(row, "RawStatus"), Value<DateTime>(row, "CreatedAt"))).ToArray());
    }

    public async Task<Result<IReadOnlyList<AccountingEntryType>>> GetEntryTypesAsync(
        bool includeInactive, CancellationToken cancellationToken = default)
    {
        const string sql = """
            WITH types AS (
                SELECT RTRIM(codtip) AS Code,destip AS Description,nulo AS RawStatus,ultsec AS LastSequence,
                    ver AS Version,numord AS DisplayOrder,COUNT(*) OVER(PARTITION BY codtip) AS IdentityCount
                FROM dbo.condbftipos
            )
            SELECT * FROM types WHERE @IncludeInactive=1 OR RawStatus=0
            ORDER BY DisplayOrder,Code;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, new { IncludeInactive = includeInactive },
            commandTimeout: 15, cancellationToken: cancellationToken))).Select(AsRow).ToArray();
        if (rows.Any(row => Value<int>(row, "IdentityCount") != 1))
            return Result<IReadOnlyList<AccountingEntryType>>.Failure(Ambiguous());
        return Result<IReadOnlyList<AccountingEntryType>>.Success(rows.Select(row => new AccountingEntryType(
            Text(row, "Code")!, Text(row, "Description")!, Value<decimal>(row, "RawStatus"),
            Value<int>(row, "LastSequence"), Optional<int>(row, "Version"), Optional<int>(row, "DisplayOrder"))).ToArray());
    }

    public async Task<Result<PagedResult<AccountingJournalHeader>>> GetHistoryAsync(
        AccountingHistoryFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } error) return Result<PagedResult<AccountingJournalHeader>>.Failure(error);
        var sql = $"""
            WITH headers AS ({HeaderSql}), filtered AS (
                SELECT * FROM headers WHERE Date>=@From AND Date<@ToExclusive
                    AND (@Number IS NULL OR Number LIKE @Number ESCAPE '^')
                    AND (@Reference IS NULL OR Reference LIKE @Reference ESCAPE '^')
                    AND (@Type IS NULL OR Type=@Type)
                    AND (@Status='all' OR (@Status='active' AND RawCancellationStatus=0)
                        OR (@Status='cancelled' AND RawCancellationStatus=1))
            ), page AS (
                SELECT * FROM filtered ORDER BY Date DESC,Number
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
            )
            SELECT page.*,totals.TotalItems FROM (SELECT COUNT(*) AS TotalItems FROM filtered) totals
            LEFT JOIN page ON 1=1 ORDER BY page.Date DESC,page.Number;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, new
        {
            From = filter.From.ToDateTime(TimeOnly.MinValue),
            ToExclusive = filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue),
            Number = SearchValue(filter.Number), Reference = SearchValue(filter.Reference),
            Type = string.IsNullOrWhiteSpace(filter.Type) ? null : filter.Type.Trim(), filter.Status,
            Offset = (filter.Page - 1) * filter.PageSize, filter.PageSize
        }, commandTimeout: 15, cancellationToken: cancellationToken))).Select(AsRow).ToArray();
        var entries = rows.Where(row => Text(row, "Number") is not null).ToArray();
        if (entries.Any(row => Value<int>(row, "IdentityCount") != 1))
            return Result<PagedResult<AccountingJournalHeader>>.Failure(Ambiguous());
        var total = rows.Length == 0 ? 0 : Value<int>(rows[0], "TotalItems");
        return Result<PagedResult<AccountingJournalHeader>>.Success(Page(
            entries.Select(Header).ToArray(), filter.Page, filter.PageSize, total));
    }

    public async Task<Result<AccountingJournalDetail>> GetDetailAsync(string number, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(number) || number.Length > 10)
            return Result<AccountingJournalDetail>.Failure(Error.Validation("Accounting.InvalidNumber", "El número de asiento no es válido."));
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        // This short transaction only reads data. It prevents changes to the selected
        // header/detail range while reconstructing the saved document; no writer/SP is called.
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var parameters = new { Number = number.Trim() };
        var headers = (await connection.QueryAsync(new CommandDefinition(DetailHeaderSql, parameters, transaction,
            commandTimeout: 15, cancellationToken: cancellationToken))).Select(AsRow).ToArray();
        if (headers.Length == 0) return Result<AccountingJournalDetail>.Failure(
            Error.NotFound("Accounting.NotFound", "No se encontró el asiento."));
        if (headers.Length != 1) return Result<AccountingJournalDetail>.Failure(Ambiguous());
        const string linesSql = """
            SELECT d.idregistro AS Id,d.orden AS [Order],RTRIM(d.codcue) AS AccountCode,
                c.Description AS AccountDescription,d.mondeb AS Debit,d.moncre AS Credit,
                COALESCE(c.Matches,0) AS AccountMatches
            FROM dbo.condbfdetregistros d
            LEFT JOIN (SELECT codcue,COUNT(*) AS Matches,CASE WHEN COUNT(*)=1 THEN MAX(descue) END AS Description
                FROM dbo.condbfcatalogo GROUP BY codcue) c ON c.codcue=d.codcue
            WHERE d.numreg=@Number ORDER BY d.orden,d.idregistro;
            """;
        var lineRows = (await connection.QueryAsync(new CommandDefinition(linesSql, parameters, transaction,
            commandTimeout: 15, cancellationToken: cancellationToken))).Select(AsRow).ToArray();
        var header = headers[0];
        var lines = lineRows.Select(row => new AccountingJournalLine(Value<int>(row, "Id"), Value<int>(row, "Order"),
            Text(row, "AccountCode")!, Text(row, "AccountDescription"), Value<decimal>(row, "Debit"), Value<decimal>(row, "Credit"))).ToArray();
        var debits = lines.Sum(line => line.Debit);
        var credits = lines.Sum(line => line.Credit);
        var savedHeader = Header(header);
        var warnings = new List<string>();
        if (debits != savedHeader.Debits || credits != savedHeader.Credits)
            warnings.Add("Los totales guardados no coinciden con la suma de las líneas. Se muestran ambos valores sin modificarlos.");
        if (Value<int>(header, "TypeMatches") != 1)
            warnings.Add("El tipo de asiento no tiene una descripción inequívoca.");
        if (lineRows.Any(row => Value<int>(row, "AccountMatches") != 1))
            warnings.Add("Algunas cuentas están ausentes o repetidas en el catálogo; se conservan sus líneas.");
        if (lines.Length == 0) warnings.Add("El asiento no tiene líneas guardadas.");
        if (lines.GroupBy(line => line.Id).Any(group => group.Count() > 1)
            || lines.GroupBy(line => line.Order).Any(group => group.Count() > 1))
            warnings.Add("Hay identificadores u órdenes de línea repetidos; no se ha combinado ningún renglón.");
        if (savedHeader.RawCancellationStatus is not (0 or 1))
            warnings.Add("El documento conserva un estado de anulación no reconocido.");
        await transaction.CommitAsync(cancellationToken);
        return Result<AccountingJournalDetail>.Success(new(savedHeader, Text(header, "Concept2"), Text(header, "Concept3"),
            Text(header, "Ncf")!, Value<int>(header, "UserId"), Optional<DateTime>(header, "CreatedAt"),
            Value<DateTime>(header, "CancelledAt"), Value<int>(header, "CancelledBy"), Text(header, "CancellationReason")!,
            Text(header, "TypeDescription"), lines, debits, credits, warnings));
    }

    public async Task<Result<PagedResult<AccountingStoredClose>>> GetClosesAsync(
        AccountingCloseFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } error) return Result<PagedResult<AccountingStoredClose>>.Failure(error);
        const string sql = """
            WITH filtered AS (
                SELECT Idcierre AS Id,idperiodo AS Year,idusuario AS UserId,RTRIM(codtra) AS EntryNumber,
                    Fechainicio AS StartDate,Fechafin AS EndDate,Totaldebitos AS TotalDebits,Totalcreditos AS TotalCredits,
                    Saldofinal AS FinalBalance,RTRIM(Cuenta_cierre) AS ClosingAccount,Fecha_registro AS CreatedAt,
                    Observaciones,nulo AS RawStatus,feccan AS CancelledAt,usucan AS CancelledBy,notcan AS CancellationReason
                FROM dbo.condbfcierre_fiscal
                WHERE (@Year IS NULL OR idperiodo=@Year) AND (@IncludeCancelled=1 OR nulo=0)
            ), page AS (
                SELECT * FROM filtered ORDER BY CreatedAt DESC,Id DESC
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
            )
            SELECT page.*,totals.TotalItems FROM (SELECT COUNT(*) AS TotalItems FROM filtered) totals
            LEFT JOIN page ON 1=1 ORDER BY page.CreatedAt DESC,page.Id DESC;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, new
        {
            filter.Year, filter.IncludeCancelled, Offset = (filter.Page - 1) * filter.PageSize, filter.PageSize
        }, commandTimeout: 15, cancellationToken: cancellationToken))).Select(AsRow).ToArray();
        var items = rows.Where(row => Text(row, "Id") is not null).Select(row => new AccountingStoredClose(
            Value<int>(row, "Id"), Value<int>(row, "Year"), Value<int>(row, "UserId"), Text(row, "EntryNumber")!,
            Value<DateTime>(row, "StartDate"), Value<DateTime>(row, "EndDate"), Value<decimal>(row, "TotalDebits"),
            Value<decimal>(row, "TotalCredits"), Value<decimal>(row, "FinalBalance"), Text(row, "ClosingAccount")!,
            Value<DateTime>(row, "CreatedAt"), Text(row, "Observaciones")!, Value<int>(row, "RawStatus"),
            Value<DateTime>(row, "CancelledAt"), Value<int>(row, "CancelledBy"), Text(row, "CancellationReason")!)).ToArray();
        var total = rows.Length == 0 ? 0 : Value<int>(rows[0], "TotalItems");
        return Result<PagedResult<AccountingStoredClose>>.Success(Page(items, filter.Page, filter.PageSize, total));
    }

    private static PagedResult<T> Page<T>(IReadOnlyList<T> items, int page, int pageSize, int total) =>
        new(items, page, pageSize, total, total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize));
    private static AccountingJournalHeader Header(IDictionary<string, object> row) => new(
        Text(row, "Number")!, Value<DateTime>(row, "Date"), Text(row, "Reference")!, Text(row, "Type")!,
        Text(row, "Concept")!, Value<decimal>(row, "Debits"), Value<decimal>(row, "Credits"),
        Value<int>(row, "RawCancellationStatus"), Value<int>(row, "RawPostingStatus"));
    private static IDictionary<string, object> AsRow(object row) => (IDictionary<string, object>)row;
    private static T Value<T>(IDictionary<string, object> row, string key) =>
        (T)Convert.ChangeType(row[key], typeof(T), CultureInfo.InvariantCulture);
    private static T? Optional<T>(IDictionary<string, object> row, string key) where T : struct =>
        row[key] is null or DBNull ? null : Value<T>(row, key);
    private static string? Text(IDictionary<string, object> row, string key) =>
        row[key] is null or DBNull ? null : Convert.ToString(row[key], CultureInfo.InvariantCulture)?.TrimEnd();
    private static string? SearchValue(string? value) => string.IsNullOrWhiteSpace(value) ? null :
        "%" + value.Trim().Replace("^", "^^", StringComparison.Ordinal).Replace("%", "^%", StringComparison.Ordinal)
            .Replace("_", "^_", StringComparison.Ordinal).Replace("[", "^[", StringComparison.Ordinal) + "%";
    private static Error Ambiguous() => Error.Conflict("Accounting.AmbiguousIdentity",
        "Hay códigos o números repetidos. No se puede identificar el registro inequívocamente.");
}
