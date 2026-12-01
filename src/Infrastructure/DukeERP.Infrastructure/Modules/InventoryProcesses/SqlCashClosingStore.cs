using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.InventoryProcesses;

namespace DukeERP.Infrastructure.Modules.InventoryProcesses;

/// <summary>Lecturas previas al cuadre (101) y al cierre de facturación (105); replica los filtros SELECT de pa_inv_cuadre_caja.</summary>
public sealed class SqlCashClosingStore(ISqlConnectionFactory connectionFactory) : ICashClosingStore
{
    private const int TimeoutSeconds = 30;

    public async Task<CashSystemTotals> GetSystemTotalsAsync(DateOnly date, int branchId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleAsync<CashSystemTotals>(new CommandDefinition("""
            SELECT CONVERT(decimal(18,2), ISNULL(SUM(totefe), 0)) AS Cash, CONVERT(decimal(18,2), ISNULL(SUM(totche), 0)) AS Checks,
                CONVERT(decimal(18,2), ISNULL(SUM(tottra), 0)) AS Transfers, CONVERT(decimal(18,2), ISNULL(SUM(totvou), 0)) AS Credits,
                CONVERT(decimal(18,2), ISNULL(SUM(tottar), 0)) AS Cards, CONVERT(decimal(18,2), ISNULL(SUM(totven), 0)) AS Sales,
                ISNULL(SUM(documents), 0) AS PendingDocuments
            FROM (
                SELECT SUM(totefe) totefe, SUM(totche) totche, SUM(tottra) tottra, SUM(totvou) totvou, SUM(tottar) tottar, SUM(totfac) totven, COUNT(*) documents
                FROM duke.dbo.invdbfventas WHERE fecfac <= @Date AND sucursal = @Branch AND faccer = 0 AND tipfac = 0 AND nulo = 0
                UNION ALL
                SELECT SUM(totefe), SUM(totche), SUM(tottra), SUM(totvou), SUM(tottar), SUM(totfac), COUNT(*)
                FROM duke2.dbo.invdbfventas WHERE fecfac <= @Date AND sucursal = @Branch AND faccer = 0 AND tipfac = 0 AND nulo = 0
                UNION ALL
                SELECT SUM(totefe), SUM(totche), SUM(tottra), 0, SUM(tottar), SUM(totreg), COUNT(*)
                FROM duke.dbo.cxcdbfingresos WHERE fecreg <= @Date AND faccer = 0 AND sucursal = @Branch AND codcli = 0 AND nulo = 0
                UNION ALL
                SELECT SUM(totefe), SUM(totche), SUM(tottra), 0, SUM(tottar), SUM(totreg), COUNT(*)
                FROM duke2.dbo.cxcdbfingresos WHERE fecreg <= @Date AND faccer = 0 AND sucursal = @Branch AND codcli = 0 AND nulo = 0
            ) t;
            """, new { Date = date.ToDateTime(TimeOnly.MinValue), Branch = branchId }, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<BillingCloseSource>> GetPendingSourcesAsync(DateOnly date, int branchId, CancellationToken cancellationToken = default)
    {
        // Mismos predicados que los UPDATE faccer del procedimiento (que no filtran tipfac ni nulo en ventas).
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<BillingCloseSource>(new CommandDefinition("""
            SELECT 'duke · ventas' AS Source, COUNT(*) AS Documents, ISNULL(SUM(CASE WHEN nulo <> 0 THEN 1 ELSE 0 END), 0) AS Canceled,
                CONVERT(decimal(18,2), ISNULL(SUM(CASE WHEN nulo = 0 THEN totfac ELSE 0 END), 0)) AS Total
            FROM duke.dbo.invdbfventas WHERE fecfac <= @Date AND sucursal = @Branch AND faccer = 0
            UNION ALL
            SELECT 'duke2 · ventas', COUNT(*), ISNULL(SUM(CASE WHEN nulo <> 0 THEN 1 ELSE 0 END), 0),
                CONVERT(decimal(18,2), ISNULL(SUM(CASE WHEN nulo = 0 THEN totfac ELSE 0 END), 0))
            FROM duke2.dbo.invdbfventas WHERE fecfac <= @Date AND sucursal = @Branch AND faccer = 0
            UNION ALL
            SELECT 'duke · otros ingresos', COUNT(*), ISNULL(SUM(CASE WHEN nulo <> 0 THEN 1 ELSE 0 END), 0),
                CONVERT(decimal(18,2), ISNULL(SUM(CASE WHEN nulo = 0 THEN totreg ELSE 0 END), 0))
            FROM duke.dbo.cxcdbfingresos WHERE fecreg <= @Date AND sucursal = @Branch AND faccer = 0
            UNION ALL
            SELECT 'duke2 · otros ingresos', COUNT(*), ISNULL(SUM(CASE WHEN nulo <> 0 THEN 1 ELSE 0 END), 0),
                CONVERT(decimal(18,2), ISNULL(SUM(CASE WHEN nulo = 0 THEN totreg ELSE 0 END), 0))
            FROM duke2.dbo.cxcdbfingresos WHERE fecreg <= @Date AND sucursal = @Branch AND codcli = 0 AND faccer = 0;
            """, new { Date = date.ToDateTime(TimeOnly.MinValue), Branch = branchId }, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken))).AsList();
    }
}
