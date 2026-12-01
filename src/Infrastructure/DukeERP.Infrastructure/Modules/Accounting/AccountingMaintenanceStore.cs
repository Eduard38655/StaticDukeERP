using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Accounting;

/// <summary>
/// Escrituras directas (no hay SP de mantenimiento) sobre condbfcatalogo, condbftipos y condbfperiodos,
/// siempre en transacción con sp_getapplock y releyendo el estado antes de la guarda de Application.
/// </summary>
public sealed class AccountingMaintenanceStore(ISqlConnectionFactory connectionFactory) : IAccountingMaintenanceStore
{
    private const string CatalogLock = "DukeERP:condbfcatalogo:write";
    private const string TypesLock = "DukeERP:condbftipos:write";
    private const string PeriodsLock = "DukeERP:condbfperiodos:write";

    private const string AccountStateSql = """
        SELECT RTRIM(c.codcue) AS Code, RTRIM(c.cuecon) AS ParentCode, CAST(c.tipcue AS int) AS Type, c.nivcue AS Level,
            CAST(c.nulo AS int) AS Status, COUNT(*) OVER () AS Matches,
            (SELECT COUNT(*) FROM dbo.condbfcatalogo h WHERE h.cuecon = c.codcue AND h.nulo = 0) AS ActiveChildren,
            (SELECT COUNT(*) FROM dbo.condbfcatalogo h WHERE h.cuecon = c.codcue) AS AllChildren
        FROM dbo.condbfcatalogo c WHERE c.codcue = @Code;
        """;

    // ---------------- 600 ----------------

    public Task<Result> CreateAccountAsync(AccountWriteCommand command, Func<AccountState?, AccountState?, Result> guard,
        CancellationToken cancellationToken = default) =>
        InTransactionAsync(CatalogLock, async (connection, transaction) =>
        {
            var existing = await AccountAsync(connection, transaction, command.Code, cancellationToken);
            var parent = command.ParentCode.Length == 0 ? null : await AccountAsync(connection, transaction, command.ParentCode, cancellationToken);
            var allowed = guard(existing, parent);
            if (allowed.IsFailure) return allowed;
            var (level, group) = AccountingMaintenanceService.Derive(command, parent);
            const string sql = """
                INSERT INTO dbo.condbfcatalogo (codcue, descue, tipcue, cuecon, natcue, grucue, feccue, nulo, nivcue, debini, creini)
                VALUES (@Code, @Description, @Type, @ParentCode, @Nature, @Group, CAST(GETDATE() AS date), 0, @Level, @InitialDebits, @InitialCredits);
                """;
            await connection.ExecuteAsync(new CommandDefinition(sql, new
            {
                command.Code, command.Description, command.Type, command.ParentCode, command.Nature, Group = group, Level = level,
                command.InitialDebits, command.InitialCredits
            }, transaction, cancellationToken: cancellationToken));
            return Result.Success();
        }, cancellationToken);

    public Task<Result> UpdateAccountAsync(AccountWriteCommand command, Func<AccountState?, AccountState?, Result> guard,
        CancellationToken cancellationToken = default) =>
        InTransactionAsync(CatalogLock, async (connection, transaction) =>
        {
            var existing = await AccountAsync(connection, transaction, command.Code, cancellationToken);
            var parent = command.ParentCode.Length == 0 ? null : await AccountAsync(connection, transaction, command.ParentCode, cancellationToken);
            if (parent is not null && await IsDescendantAsync(connection, transaction, command.Code, command.ParentCode, cancellationToken))
                return Result.Failure(Error.Validation("Accounting.InvalidAccount", "La cuenta control no puede ser una subcuenta de esta cuenta."));
            var allowed = guard(existing, parent);
            if (allowed.IsFailure) return allowed;
            var (level, _) = AccountingMaintenanceService.Derive(command, parent);
            const string sql = """
                UPDATE dbo.condbfcatalogo
                SET descue = @Description, tipcue = @Type, cuecon = @ParentCode, natcue = @Nature, nivcue = @Level,
                    debini = @InitialDebits, creini = @InitialCredits
                WHERE codcue = @Code AND nulo = 0;
                """;
            var affected = await connection.ExecuteAsync(new CommandDefinition(sql, new
            {
                command.Code, command.Description, command.Type, command.ParentCode, command.Nature, Level = level,
                command.InitialDebits, command.InitialCredits
            }, transaction, cancellationToken: cancellationToken));
            return affected == 1 ? Result.Success() : Changed();
        }, cancellationToken);

    public Task<Result> CancelAccountAsync(string code, Func<AccountState?, Result> guard, CancellationToken cancellationToken = default) =>
        InTransactionAsync(CatalogLock, async (connection, transaction) =>
        {
            var allowed = guard(await AccountAsync(connection, transaction, code, cancellationToken));
            if (allowed.IsFailure) return allowed;
            var affected = await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.condbfcatalogo SET nulo = 1 WHERE codcue = @Code AND nulo = 0;", new { Code = code }, transaction,
                cancellationToken: cancellationToken));
            return affected == 1 ? Result.Success() : Changed();
        }, cancellationToken);

    /// <summary>«Actualizar nivel»: nivcue = profundidad en la cadena cuecon (raíz = 1). Las cuentas en ciclos o con padre ausente no se tocan.</summary>
    public async Task<Result<AccountLevelUpdateResult>> UpdateLevelsAsync(CancellationToken cancellationToken = default)
    {
        AccountLevelUpdateResult? outcome = null;
        var result = await InTransactionAsync(CatalogLock, async (connection, transaction) =>
        {
            const string sql = """
                WITH arbol AS (
                    SELECT c.codcue, 1 AS nivel FROM dbo.condbfcatalogo c WHERE RTRIM(c.cuecon) = ''
                    UNION ALL
                    SELECT h.codcue, a.nivel + 1 FROM dbo.condbfcatalogo h JOIN arbol a ON h.cuecon = a.codcue
                    WHERE a.nivel < 30 AND RTRIM(h.cuecon) <> ''
                ), niveles AS (SELECT codcue, MIN(nivel) AS nivel FROM arbol GROUP BY codcue)
                SELECT
                    (SELECT COUNT(*) FROM dbo.condbfcatalogo c JOIN niveles n ON n.codcue = c.codcue WHERE c.nivcue <> n.nivel) AS Pending,
                    (SELECT COUNT(*) FROM dbo.condbfcatalogo c WHERE NOT EXISTS (SELECT 1 FROM niveles n WHERE n.codcue = c.codcue)) AS Unreachable
                OPTION (MAXRECURSION 40);
                """;
            var counts = await connection.QuerySingleAsync(new CommandDefinition(sql, transaction: transaction, cancellationToken: cancellationToken));
            const string update = """
                WITH arbol AS (
                    SELECT c.codcue, 1 AS nivel FROM dbo.condbfcatalogo c WHERE RTRIM(c.cuecon) = ''
                    UNION ALL
                    SELECT h.codcue, a.nivel + 1 FROM dbo.condbfcatalogo h JOIN arbol a ON h.cuecon = a.codcue
                    WHERE a.nivel < 30 AND RTRIM(h.cuecon) <> ''
                ), niveles AS (SELECT codcue, MIN(nivel) AS nivel FROM arbol GROUP BY codcue)
                UPDATE c SET nivcue = n.nivel FROM dbo.condbfcatalogo c JOIN niveles n ON n.codcue = c.codcue WHERE c.nivcue <> n.nivel
                OPTION (MAXRECURSION 40);
                """;
            var updated = await connection.ExecuteAsync(new CommandDefinition(update, transaction: transaction, cancellationToken: cancellationToken));
            outcome = new AccountLevelUpdateResult(updated, Convert.ToInt32(((IDictionary<string, object>)counts)["Unreachable"], CultureInfo.InvariantCulture));
            return Result.Success();
        }, cancellationToken);
        return result.IsSuccess ? Result<AccountLevelUpdateResult>.Success(outcome!) : Result<AccountLevelUpdateResult>.Failure(result.Error);
    }

    // ---------------- 601 ----------------

    public Task<Result> CreateEntryTypeAsync(EntryTypeWriteCommand command, Func<EntryTypeState?, Result> guard, CancellationToken cancellationToken = default) =>
        InTransactionAsync(TypesLock, async (connection, transaction) =>
        {
            var allowed = guard(await EntryTypeAsync(connection, transaction, command.Code, cancellationToken));
            if (allowed.IsFailure) return allowed;
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO dbo.condbftipos (codtip, destip, nulo, ultsec, ver, numord) VALUES (@Code, @Description, 0, 0, @Ver, @DisplayOrder);",
                new { command.Code, command.Description, Ver = command.AllowEdit ? 1 : 0, command.DisplayOrder }, transaction,
                cancellationToken: cancellationToken));
            return Result.Success();
        }, cancellationToken);

    public Task<Result> UpdateEntryTypeAsync(EntryTypeWriteCommand command, Func<EntryTypeState?, Result> guard, CancellationToken cancellationToken = default) =>
        InTransactionAsync(TypesLock, async (connection, transaction) =>
        {
            var allowed = guard(await EntryTypeAsync(connection, transaction, command.Code, cancellationToken));
            if (allowed.IsFailure) return allowed;
            // ultsec (secuencia) nunca se edita desde el mantenimiento.
            var affected = await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.condbftipos SET destip = @Description, ver = @Ver, numord = @DisplayOrder WHERE codtip = @Code AND nulo = 0;",
                new { command.Code, command.Description, Ver = command.AllowEdit ? 1 : 0, command.DisplayOrder }, transaction,
                cancellationToken: cancellationToken));
            return affected == 1 ? Result.Success() : Changed();
        }, cancellationToken);

    public Task<Result> CancelEntryTypeAsync(string code, Func<EntryTypeState?, Result> guard, CancellationToken cancellationToken = default) =>
        InTransactionAsync(TypesLock, async (connection, transaction) =>
        {
            var allowed = guard(await EntryTypeAsync(connection, transaction, code, cancellationToken));
            if (allowed.IsFailure) return allowed;
            var affected = await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.condbftipos SET nulo = 1 WHERE codtip = @Code AND nulo = 0;", new { Code = code }, transaction,
                cancellationToken: cancellationToken));
            return affected == 1 ? Result.Success() : Changed();
        }, cancellationToken);

    // ---------------- 602 / 629 ----------------

    public async Task<IReadOnlyList<PeriodMonth>> GetPeriodMonthsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await MonthsAsync(connection, null, null, cancellationToken);
    }

    public Task<Result> GeneratePeriodAsync(IReadOnlyList<PeriodMonth> months, Func<PeriodSetState, Result> guard, CancellationToken cancellationToken = default) =>
        InTransactionAsync(PeriodsLock, async (connection, transaction) =>
        {
            var number = months[0].Number;
            var overlapping = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM dbo.condbfperiodos WHERE fecini <= @Fin AND fecfin >= @Inicio;",
                new { Inicio = months[0].StartDate, Fin = months[^1].EndDate }, transaction, cancellationToken: cancellationToken));
            var state = new PeriodSetState(number, await MonthsAsync(connection, transaction, number, cancellationToken), 0, overlapping, 0);
            var allowed = guard(state);
            if (allowed.IsFailure) return allowed;
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO dbo.condbfperiodos (numper, Ordper, desper, fecini, fecfin, estper) VALUES (@Number, @Order, @Description, @StartDate, @EndDate, 0);",
                months.Select(month => new { month.Number, month.Order, month.Description, month.StartDate, month.EndDate }), transaction,
                cancellationToken: cancellationToken));
            return Result.Success();
        }, cancellationToken);

    public Task<Result> DeletePeriodAsync(int number, Func<PeriodSetState, Result> guard, CancellationToken cancellationToken = default) =>
        InTransactionAsync(PeriodsLock, async (connection, transaction) =>
        {
            var state = await PeriodStateAsync(connection, transaction, number, cancellationToken);
            var allowed = guard(state);
            if (allowed.IsFailure) return allowed;
            var affected = await connection.ExecuteAsync(new CommandDefinition(
                "DELETE FROM dbo.condbfperiodos WHERE numper = @Number AND estper = 0;", new { Number = number }, transaction,
                cancellationToken: cancellationToken));
            return affected == state.Months.Count ? Result.Success() : Changed();
        }, cancellationToken);

    public Task<Result> SetMonthStatusAsync(int number, int order, int status, Func<PeriodSetState, Result> guard, CancellationToken cancellationToken = default) =>
        InTransactionAsync(PeriodsLock, async (connection, transaction) =>
        {
            var allowed = guard(await PeriodStateAsync(connection, transaction, number, cancellationToken));
            if (allowed.IsFailure) return allowed;
            var affected = await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.condbfperiodos SET estper = @Status WHERE numper = @Number AND Ordper = @Order AND estper = @Previous;",
                new { Number = number, Order = order, Status = status, Previous = status == 1 ? 0 : 1 }, transaction,
                cancellationToken: cancellationToken));
            return affected == 1 ? Result.Success() : Changed();
        }, cancellationToken);

    // ---------------- 630 / 632 / 633 ----------------

    /// <summary>
    /// 630 Asientos de cierre: reproduce, solo en lectura, el cálculo de pa_con_cierre_periodo_fiscal (saldos de cuentas
    /// grucue&gt;3 de asientos nulo=0 con fecreg &lt;= EOMONTH(fecfin del último mes), sin filtro de fecha inicial ni estreg —
    /// defecto heredado documentado) y la línea de la cuenta 200 de invdbfcuentas.
    /// </summary>
    public async Task<Result<ClosingPreview>> GetClosingPreviewAsync(int period, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql = """
            DECLARE @Inicio datetime = (SELECT TOP 1 fecini FROM dbo.condbfperiodos WHERE numper = @Period ORDER BY Ordper);
            DECLARE @Fin datetime = (SELECT TOP 1 fecfin FROM dbo.condbfperiodos WHERE numper = @Period ORDER BY Ordper DESC);
            DECLARE @Cuenta varchar(50) = (SELECT TOP 1 RTRIM(codcue) FROM dbo.invdbfcuentas WHERE numero = 200);
            SELECT @Inicio AS StartDate, @Fin AS EndDate, ISNULL(@Cuenta, '') AS ClosingAccount,
                (SELECT COUNT(*) FROM dbo.condbfperiodos WHERE numper = @Period AND estper = 0 AND Ordper <> 12) AS OpenMonths,
                (SELECT COUNT(*) FROM dbo.condbfcierre_fiscal WHERE idperiodo = @Period AND nulo = 0) AS Closes;
            SELECT RTRIM(det.codcue) AS AccountCode, MAX(cat.descue) AS Description, MAX(cat.grucue) AS [Group],
                CASE WHEN SUM(det.mondeb) - SUM(det.moncre) > 0 THEN 0 ELSE ABS(SUM(det.mondeb) - SUM(det.moncre)) END AS Debit,
                CASE WHEN SUM(det.mondeb) - SUM(det.moncre) > 0 THEN SUM(det.mondeb) - SUM(det.moncre) ELSE 0 END AS Credit
            FROM dbo.condbfregistros reg
            JOIN dbo.condbfdetregistros det ON reg.numreg = det.numreg
            JOIN dbo.condbfcatalogo cat ON det.codcue = cat.codcue
            WHERE reg.nulo = 0 AND cat.grucue > 3 AND reg.fecreg <= EOMONTH(@Fin) AND @Fin IS NOT NULL
            GROUP BY det.codcue
            ORDER BY det.codcue;
            """;
        await using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { Period = period },
            commandTimeout: 60, cancellationToken: cancellationToken));
        var head = (IDictionary<string, object>)await grid.ReadSingleAsync();
        var lines = (await grid.ReadAsync()).Cast<IDictionary<string, object>>().Select(row => new ClosingPreviewLine(
            LedgerSql.Text(row, "AccountCode") ?? "", LedgerSql.Text(row, "Description") ?? "", LedgerSql.Dec(row, "Group"),
            LedgerSql.Dec(row, "Debit"), LedgerSql.Dec(row, "Credit"))).Where(line => line.Debit + line.Credit > 0).ToList();
        var debits = lines.Sum(line => line.Debit);
        var credits = lines.Sum(line => line.Credit);
        var difference = credits - debits;
        var account = LedgerSql.Text(head, "ClosingAccount") ?? "";
        if (difference != 0)
            lines.Add(new ClosingPreviewLine(account, "CUENTA DE CIERRE (GANANCIAS Y/O PÉRDIDAS)", 0,
                difference > 0 ? difference : 0, difference < 0 ? -difference : 0));
        var blockers = new List<string>();
        var start = head["StartDate"] is null or DBNull ? (DateTime?)null : LedgerSql.Date(head, "StartDate");
        if (start is null) blockers.Add("El período no existe.");
        if (string.IsNullOrWhiteSpace(account)) blockers.Add("Configure la cuenta de ganancias y/o pérdidas (concepto 200) en la configuración de cuentas.");
        if (LedgerSql.Int(head, "OpenMonths") > 0) blockers.Add("Debe cerrar los primeros 11 meses del período.");
        if (LedgerSql.Int(head, "Closes") > 0) blockers.Add("El período ya tiene un cierre fiscal activo.");
        if (difference == 0) blockers.Add("Las cuentas nominales no tienen diferencia pendiente de cerrar (el procedimiento lo rechaza).");
        return Result<ClosingPreview>.Success(new ClosingPreview(period, start,
            head["EndDate"] is null or DBNull ? null : LedgerSql.Date(head, "EndDate"), account, lines,
            lines.Sum(line => line.Debit), lines.Sum(line => line.Credit), difference, LedgerSql.Int(head, "OpenMonths"),
            LedgerSql.Int(head, "Closes") > 0, blockers));
    }

    public async Task<OpeningBalancePreview> GetOpeningBalanceAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql = """
            SELECT RTRIM(codcue) AS AccountCode, descue AS Description, debini AS Debit, creini AS Credit
            FROM dbo.condbfcatalogo WHERE nulo = 0 AND (debini <> 0 OR creini <> 0) ORDER BY codcue;
            SELECT COUNT(*) FROM dbo.condbfregistros WHERE codtip = @Type AND nulo = 0;
            """;
        await using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql,
            new { Type = AccountingMaintenanceService.OpeningBalanceType }, cancellationToken: cancellationToken));
        var lines = (await grid.ReadAsync()).Cast<IDictionary<string, object>>().Select(row => new OpeningBalanceLine(
            LedgerSql.Text(row, "AccountCode") ?? "", LedgerSql.Text(row, "Description") ?? "",
            LedgerSql.Dec(row, "Debit"), LedgerSql.Dec(row, "Credit"))).ToArray();
        var existing = await grid.ReadSingleAsync<int>();
        return new OpeningBalancePreview(lines, lines.Sum(line => line.Debit), lines.Sum(line => line.Credit), existing);
    }

    /// <summary>633: documentos activos sin enlace contable (codtra vacío) agrupados por clase y día, como los asientos «PASE DE ... DEL DIA».</summary>
    public async Task<IReadOnlyList<PendingPostingRow>> GetPendingPostingsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql = """
            SELECT 'VE' AS Source, 'Ventas' AS Description, CAST(fecfac AS date) AS Date, COUNT(*) AS Documents, SUM(totfac) AS Amount
            FROM dbo.invdbfventas WHERE nulo = 0 AND RTRIM(ISNULL(codtra, '')) = '' AND fecfac >= @From AND fecfac < @ToExclusive
            GROUP BY CAST(fecfac AS date)
            UNION ALL
            SELECT 'CP', 'Compras', CAST(fecfac AS date), COUNT(*), SUM(totfac)
            FROM dbo.invdbfcompras WHERE nulo = 0 AND RTRIM(ISNULL(codtra, '')) = '' AND fecfac >= @From AND fecfac < @ToExclusive
            GROUP BY CAST(fecfac AS date)
            UNION ALL
            SELECT 'IG', 'Cobros', CAST(feccob AS date), COUNT(*), SUM(totcob)
            FROM dbo.cxcdbfcobros WHERE nulo = 0 AND RTRIM(ISNULL(codtra, '')) = '' AND feccob >= @From AND feccob < @ToExclusive
            GROUP BY CAST(feccob AS date)
            UNION ALL
            SELECT 'DV', 'Devoluciones de ventas', CAST(fecdev AS date), COUNT(*), SUM(totdev)
            FROM dbo.invdbfdevventas WHERE nulo = 0 AND RTRIM(ISNULL(codtra, '')) = '' AND fecdev >= @From AND fecdev < @ToExclusive
            GROUP BY CAST(fecdev AS date)
            ORDER BY Date, Source;
            """;
        var rows = await connection.QueryAsync(new CommandDefinition(sql, new
        {
            From = from.ToDateTime(TimeOnly.MinValue), ToExclusive = to.AddDays(1).ToDateTime(TimeOnly.MinValue)
        }, commandTimeout: 60, cancellationToken: cancellationToken));
        return rows.Cast<IDictionary<string, object>>().Select(row => new PendingPostingRow(LedgerSql.Text(row, "Source") ?? "",
            LedgerSql.Text(row, "Description") ?? "", LedgerSql.Date(row, "Date"), LedgerSql.Int(row, "Documents"),
            LedgerSql.Dec(row, "Amount"))).ToArray();
    }

    // ---------------- helpers ----------------

    private async Task<Result> InTransactionAsync(string resource, Func<DbConnection, DbTransaction, Task<Result>> work, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await SqlApplicationLock.AcquireAsync(connection, transaction, resource, cancellationToken);
        var result = await work(connection, transaction);
        if (result.IsSuccess) await transaction.CommitAsync(cancellationToken);
        else await transaction.RollbackAsync(cancellationToken);
        return result;
    }

    private static async Task<AccountState?> AccountAsync(DbConnection connection, DbTransaction transaction, string code, CancellationToken cancellationToken)
    {
        var rows = (await connection.QueryAsync<AccountState>(new CommandDefinition(AccountStateSql, new { Code = code }, transaction,
            cancellationToken: cancellationToken))).ToArray();
        return rows.Length == 0 ? null : rows[0];
    }

    private static async Task<bool> IsDescendantAsync(DbConnection connection, DbTransaction transaction, string code, string candidate,
        CancellationToken cancellationToken)
    {
        const string sql = """
            WITH descendientes AS (
                SELECT codcue, 1 AS profundidad FROM dbo.condbfcatalogo WHERE cuecon = @Code
                UNION ALL
                SELECT c.codcue, d.profundidad + 1 FROM dbo.condbfcatalogo c JOIN descendientes d ON c.cuecon = d.codcue WHERE d.profundidad < 30
            )
            SELECT COUNT(*) FROM descendientes WHERE codcue = @Candidate OPTION (MAXRECURSION 40);
            """;
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { Code = code, Candidate = candidate }, transaction,
            cancellationToken: cancellationToken)) > 0;
    }

    private static async Task<EntryTypeState?> EntryTypeAsync(DbConnection connection, DbTransaction transaction, string code, CancellationToken cancellationToken)
    {
        var rows = (await connection.QueryAsync<EntryTypeState>(new CommandDefinition(
            "SELECT RTRIM(codtip) AS Code, CAST(nulo AS int) AS Status, COUNT(*) OVER () AS Matches FROM dbo.condbftipos WHERE codtip = @Code;",
            new { Code = code }, transaction, cancellationToken: cancellationToken))).ToArray();
        return rows.Length == 0 ? null : rows[0];
    }

    private static async Task<IReadOnlyList<PeriodMonth>> MonthsAsync(DbConnection connection, DbTransaction? transaction, int? number, CancellationToken cancellationToken) =>
        (await connection.QueryAsync<PeriodMonth>(new CommandDefinition("""
            SELECT numper AS Number, Ordper AS [Order], RTRIM(desper) AS Description, fecini AS StartDate, fecfin AS EndDate, estper AS Status
            FROM dbo.condbfperiodos WHERE @Number IS NULL OR numper = @Number ORDER BY numper, Ordper;
            """, new { Number = number }, transaction, cancellationToken: cancellationToken))).ToArray();

    private static async Task<PeriodSetState> PeriodStateAsync(DbConnection connection, DbTransaction transaction, int number, CancellationToken cancellationToken)
    {
        var months = await MonthsAsync(connection, transaction, number, cancellationToken);
        const string sql = """
            SELECT
                (SELECT COUNT(*) FROM dbo.condbfcierre_fiscal WHERE idperiodo = @Number AND nulo = 0) AS Closes,
                (SELECT COUNT(*) FROM dbo.condbfregistros r
                 WHERE r.nulo = 0
                   AND EXISTS (SELECT 1 FROM dbo.condbfperiodos p WHERE p.numper = @Number AND r.fecreg BETWEEN p.fecini AND p.fecfin)
                   AND NOT EXISTS (SELECT 1 FROM dbo.condbfperiodos o WHERE o.numper <> @Number AND r.fecreg BETWEEN o.fecini AND o.fecfin)) AS Orphans;
            """;
        var row = (IDictionary<string, object>)await connection.QuerySingleAsync(new CommandDefinition(sql, new { Number = number }, transaction,
            cancellationToken: cancellationToken));
        return new PeriodSetState(number, months, LedgerSql.Int(row, "Closes"), 0, LedgerSql.Int(row, "Orphans"));
    }

    private static Result Changed() => Result.Failure(Error.Conflict("Accounting.ChangedDuringWrite",
        "El registro cambió mientras se guardaba. Vuelva a consultarlo."));
}
