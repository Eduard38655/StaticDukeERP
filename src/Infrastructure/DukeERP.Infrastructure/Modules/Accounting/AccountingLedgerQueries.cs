using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Infrastructure.Modules.Accounting;

/// <summary>
/// Reportes 652 (balanza), 653/655 (mayor / actividad de cuentas) y 654 paginado.
/// Movimientos = detalle de asientos con nulo=0 y estreg=0 (mismo filtro que view_con_detalle_registros2).
/// </summary>
public sealed class AccountingLedgerQueries(ISqlConnectionFactory connectionFactory) : IAccountingLedgerQueries
{
    internal const int MaximumMovements = 20_000;

    public Task<Result<AccountingJournalReportPage>> GetJournalPageAsync(AccountingHistoryFilter filter, CancellationToken cancellationToken = default) =>
        AccountingJournalPageQuery.ExecuteAsync(connectionFactory, filter, cancellationToken);

    public async Task<Result<TrialBalanceReport>> GetTrialBalanceAsync(AccountingLedgerFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } error) return Result<TrialBalanceReport>.Failure(error);
        // Las cuentas control acumulan los movimientos de todas sus descendientes (cadena cuecon).
        const string sql = """
            WITH mov AS (
                SELECT d.codcue,
                    SUM(CASE WHEN h.fecreg < @From THEN d.mondeb ELSE 0 END) AS debant,
                    SUM(CASE WHEN h.fecreg < @From THEN d.moncre ELSE 0 END) AS creant,
                    SUM(CASE WHEN h.fecreg >= @From THEN d.mondeb ELSE 0 END) AS debmes,
                    SUM(CASE WHEN h.fecreg >= @From THEN d.moncre ELSE 0 END) AS cremes
                FROM dbo.condbfdetregistros d
                JOIN dbo.condbfregistros h ON h.numreg = d.numreg
                WHERE h.nulo = 0 AND h.estreg = 0 AND h.fecreg < @ToExclusive
                GROUP BY d.codcue
            ), anc AS (
                SELECT c.codcue AS leaf, c.codcue AS ancestor, c.cuecon AS parent, 0 AS depth FROM dbo.condbfcatalogo c
                UNION ALL
                SELECT a.leaf, p.codcue, p.cuecon, a.depth + 1 FROM anc a JOIN dbo.condbfcatalogo p ON p.codcue = a.parent
                WHERE RTRIM(a.parent) <> '' AND a.depth < 30
            )
            SELECT RTRIM(c.codcue) AS Code, c.descue AS Description, RTRIM(c.cuecon) AS ParentCode, c.nivcue AS Level,
                c.tipcue AS Type, c.natcue AS Nature, c.grucue AS [Group],
                COALESCE(SUM(m.debant), 0) AS DebAnt, COALESCE(SUM(m.creant), 0) AS CreAnt,
                COALESCE(SUM(m.debmes), 0) AS DebMes, COALESCE(SUM(m.cremes), 0) AS CreMes,
                (SELECT COUNT(*) FROM dbo.condbfcatalogo x WHERE x.codcue = c.codcue) AS Matches
            FROM dbo.condbfcatalogo c
            LEFT JOIN anc a ON a.ancestor = c.codcue
            LEFT JOIN mov m ON m.codcue = a.leaf
            WHERE (@AccountFrom IS NULL OR c.codcue >= @AccountFrom) AND (@AccountTo IS NULL OR c.codcue <= @AccountTo OR LEFT(c.codcue, LEN(@AccountTo)) = @AccountTo)
              AND (@Level IS NULL OR c.nivcue <= @Level)
            GROUP BY c.codcue, c.descue, c.cuecon, c.nivcue, c.tipcue, c.natcue, c.grucue, c.nulo
            ORDER BY c.codcue
            OPTION (MAXRECURSION 40);
            SELECT COUNT(*) FROM dbo.condbfdetregistros d JOIN dbo.condbfregistros h ON h.numreg = d.numreg
            WHERE h.nulo = 0 AND h.estreg = 0 AND h.fecreg < @ToExclusive
              AND NOT EXISTS (SELECT 1 FROM dbo.condbfcatalogo c WHERE c.codcue = d.codcue);
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, Parameters(filter), commandTimeout: 90,
            cancellationToken: cancellationToken));
        var rows = (await grid.ReadAsync()).Cast<IDictionary<string, object>>().ToArray();
        var unknown = await grid.ReadSingleAsync<int>();
        if (rows.Any(row => LedgerSql.Int(row, "Matches") > 1))
            return Result<TrialBalanceReport>.Failure(Error.Conflict("Accounting.AmbiguousIdentity", "Hay cuentas repetidas en el catálogo."));
        var items = rows.Select(row =>
        {
            var nature = LedgerSql.Dec(row, "Nature");
            var debAnt = LedgerSql.Dec(row, "DebAnt");
            var creAnt = LedgerSql.Dec(row, "CreAnt");
            var debMes = LedgerSql.Dec(row, "DebMes");
            var creMes = LedgerSql.Dec(row, "CreMes");
            // FRX: Bal. Anterior = iif(natcue=1, debant-creant, creant-debant); el balance sigue la misma naturaleza (inferido).
            var previous = nature == 1 ? debAnt - creAnt : creAnt - debAnt;
            var balance = nature == 1 ? previous + debMes - creMes : previous + creMes - debMes;
            return new TrialBalanceRow(LedgerSql.Text(row, "Code")!, LedgerSql.Text(row, "Description") ?? "", LedgerSql.Text(row, "ParentCode") ?? "",
                LedgerSql.Int(row, "Level"), LedgerSql.Dec(row, "Type"), nature, LedgerSql.Dec(row, "Group"), previous, debMes, creMes, balance);
        }).Where(row => filter.IncludeZero || row.PreviousBalance != 0 || row.Debits != 0 || row.Credits != 0 || row.Balance != 0).ToArray();
        var warnings = new List<string>();
        if (unknown > 0) warnings.Add($"{unknown} renglones usan cuentas que no existen en el catálogo y no se reflejan en la balanza.");
        return Result<TrialBalanceReport>.Success(new TrialBalanceReport(DateTime.UtcNow, filter.From, filter.To, items,
            items.Where(row => row.Type == 2).Sum(row => row.Debits), items.Where(row => row.Type == 2).Sum(row => row.Credits), warnings));
    }

    public async Task<Result<GeneralLedgerReport>> GetGeneralLedgerAsync(AccountingLedgerFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } error) return Result<GeneralLedgerReport>.Failure(error);
        const string sql = """
            SELECT COUNT(*) FROM dbo.condbfdetregistros d JOIN dbo.condbfregistros h ON h.numreg = d.numreg
            WHERE h.nulo = 0 AND h.estreg = 0 AND h.fecreg >= @From AND h.fecreg < @ToExclusive
              AND (@AccountFrom IS NULL OR d.codcue >= @AccountFrom) AND (@AccountTo IS NULL OR d.codcue <= @AccountTo OR LEFT(d.codcue, LEN(@AccountTo)) = @AccountTo);
            WITH cuentas AS (
                SELECT d.codcue,
                    SUM(CASE WHEN h.fecreg < @From THEN d.mondeb ELSE 0 END) AS DebAnt,
                    SUM(CASE WHEN h.fecreg < @From THEN d.moncre ELSE 0 END) AS CreAnt,
                    SUM(CASE WHEN h.fecreg >= @From THEN 1 ELSE 0 END) AS Movimientos
                FROM dbo.condbfdetregistros d JOIN dbo.condbfregistros h ON h.numreg = d.numreg
                WHERE h.nulo = 0 AND h.estreg = 0 AND h.fecreg < @ToExclusive
                  AND (@AccountFrom IS NULL OR d.codcue >= @AccountFrom) AND (@AccountTo IS NULL OR d.codcue <= @AccountTo OR LEFT(d.codcue, LEN(@AccountTo)) = @AccountTo)
                GROUP BY d.codcue
            )
            SELECT RTRIM(k.codcue) AS Code, c.Description, c.Nature, c.Matches, k.DebAnt, k.CreAnt, k.Movimientos
            FROM cuentas k
            LEFT JOIN (SELECT codcue, COUNT(*) AS Matches, MAX(descue) AS Description, MAX(natcue) AS Nature
                FROM dbo.condbfcatalogo GROUP BY codcue) c ON c.codcue = k.codcue
            WHERE k.Movimientos > 0 OR k.DebAnt <> k.CreAnt OR @IncludeZero = 1
            ORDER BY k.codcue;
            SELECT RTRIM(d.codcue) AS Code, h.fecreg AS Date, RTRIM(h.numreg) AS Number, RTRIM(h.codtip) AS Type,
                RTRIM(h.refreg) AS Reference, RTRIM(h.ncfreg) AS Ncf, h.conreg AS Concept, d.mondeb AS Debit, d.moncre AS Credit
            FROM dbo.condbfdetregistros d JOIN dbo.condbfregistros h ON h.numreg = d.numreg
            WHERE @Summary = 0 AND h.nulo = 0 AND h.estreg = 0 AND h.fecreg >= @From AND h.fecreg < @ToExclusive
              AND (@AccountFrom IS NULL OR d.codcue >= @AccountFrom) AND (@AccountTo IS NULL OR d.codcue <= @AccountTo OR LEFT(d.codcue, LEN(@AccountTo)) = @AccountTo)
            ORDER BY d.codcue, h.fecreg, h.numreg, d.orden, d.idregistro;
            SELECT RTRIM(d.codcue) AS Code, SUM(d.mondeb) AS Debit, SUM(d.moncre) AS Credit
            FROM dbo.condbfdetregistros d JOIN dbo.condbfregistros h ON h.numreg = d.numreg
            WHERE h.nulo = 0 AND h.estreg = 0 AND h.fecreg >= @From AND h.fecreg < @ToExclusive
              AND (@AccountFrom IS NULL OR d.codcue >= @AccountFrom) AND (@AccountTo IS NULL OR d.codcue <= @AccountTo OR LEFT(d.codcue, LEN(@AccountTo)) = @AccountTo)
            GROUP BY d.codcue;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var parameters = Parameters(filter);
        parameters.Add("Summary", filter.Summary ? 1 : 0);
        parameters.Add("IncludeZero", filter.IncludeZero ? 1 : 0);
        // Primero se cuenta para no leer un volumen excesivo de movimientos.
        var count = await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql[..sql.IndexOf(';', StringComparison.Ordinal)] + ";",
            parameters, commandTimeout: 90, cancellationToken: cancellationToken));
        if (!filter.Summary && count > MaximumMovements)
            return Result<GeneralLedgerReport>.Failure(Error.Validation("Accounting.ReportTooLarge",
                $"El rango tiene {count} movimientos (máximo {MaximumMovements} en detalle). Reduzca fechas o cuentas, o use la versión resumida."));
        await using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql[(sql.IndexOf(';', StringComparison.Ordinal) + 1)..],
            parameters, commandTimeout: 90, cancellationToken: cancellationToken));
        var accounts = (await grid.ReadAsync()).Cast<IDictionary<string, object>>().ToArray();
        var movements = (await grid.ReadAsync()).Cast<IDictionary<string, object>>()
            .GroupBy(row => LedgerSql.Text(row, "Code")!, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        var totals = (await grid.ReadAsync()).Cast<IDictionary<string, object>>()
            .ToDictionary(row => LedgerSql.Text(row, "Code")!, row => (Debit: LedgerSql.Dec(row, "Debit"), Credit: LedgerSql.Dec(row, "Credit")), StringComparer.Ordinal);
        var warnings = new List<string>();
        if (accounts.Any(row => LedgerSql.Int(row, "Matches") != 1))
            warnings.Add("Algunas cuentas con movimientos no existen o están repetidas en el catálogo; se tratan como deudoras.");
        var result = accounts.Select(row => BuildAccount(row, movements.GetValueOrDefault(LedgerSql.Text(row, "Code")!) ?? [],
            totals.GetValueOrDefault(LedgerSql.Text(row, "Code")!), filter.Summary)).ToArray();
        return Result<GeneralLedgerReport>.Success(new GeneralLedgerReport(DateTime.UtcNow, filter.From, filter.To, result,
            result.Sum(account => account.Debits), result.Sum(account => account.Credits), filter.Summary, warnings));
    }

    /// <summary>
    /// conrepactividad001/002: Acumulado = BalAnt + Σ iif(NatCue=1, MonDeb-MonCre, MonCre-MonDeb).
    /// conrepactividad003 (resumida): BalAnt + Σ(MonDeb-MonCre), sin naturaleza.
    /// </summary>
    internal static LedgerAccount BuildAccount(IDictionary<string, object> row, IReadOnlyList<IDictionary<string, object>> movementRows,
        (decimal Debit, decimal Credit) totals, bool summary)
    {
        var nature = LedgerSql.Int(row, "Matches") == 1 ? LedgerSql.Dec(row, "Nature") : 1m;
        var debAnt = LedgerSql.Dec(row, "DebAnt");
        var creAnt = LedgerSql.Dec(row, "CreAnt");
        var signed = !summary && nature == 2;
        var running = signed ? creAnt - debAnt : debAnt - creAnt;
        var previous = running;
        var movements = new List<LedgerMovement>(movementRows.Count);
        foreach (var movement in movementRows)
        {
            var debit = LedgerSql.Dec(movement, "Debit");
            var credit = LedgerSql.Dec(movement, "Credit");
            running += signed ? credit - debit : debit - credit;
            movements.Add(new LedgerMovement(LedgerSql.Date(movement, "Date"), LedgerSql.Text(movement, "Number") ?? "",
                LedgerSql.Text(movement, "Type") ?? "", LedgerSql.Text(movement, "Reference") ?? "", LedgerSql.Text(movement, "Ncf") ?? "",
                LedgerSql.Text(movement, "Concept") ?? "", debit, credit, running));
        }

        var final = signed ? previous + totals.Credit - totals.Debit : previous + totals.Debit - totals.Credit;
        return new LedgerAccount(LedgerSql.Text(row, "Code")!, LedgerSql.Text(row, "Description") ?? "", nature, previous, movements,
            totals.Debit, totals.Credit, final);
    }

    private static DynamicParameters Parameters(AccountingLedgerFilter filter)
    {
        var parameters = new DynamicParameters();
        parameters.Add("From", filter.From.ToDateTime(TimeOnly.MinValue));
        parameters.Add("ToExclusive", filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue));
        parameters.Add("AccountFrom", string.IsNullOrWhiteSpace(filter.AccountFrom) ? null : filter.AccountFrom.Trim());
        parameters.Add("AccountTo", string.IsNullOrWhiteSpace(filter.AccountTo) ? null : filter.AccountTo.Trim());
        parameters.Add("Level", filter.Level);
        return parameters;
    }
}
