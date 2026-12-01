using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Infrastructure.Modules.Accounting;

public sealed class AccountingFileQueries(ISqlConnectionFactory connectionFactory) : IAccountingFileQueries
{
    public async Task<Result<IReadOnlyList<AccountingAccountConfiguration>>> GetAccountConfigurationsAsync(
        bool includeInactive, CancellationToken cancellationToken = default)
    {
        // Aggregate masters before joining: missing or repeated codes must never lose or multiply configurations.
        const string sql = """
            WITH accounts AS (
                SELECT codcue,COUNT(*) AS Matches,
                    CASE WHEN COUNT(*)=1 THEN MAX(descue) END AS Description
                FROM dbo.condbfcatalogo GROUP BY codcue
            )
            SELECT c.codtip AS Code,c.destip AS Description,RTRIM(c.cueinv) AS InventoryAccountCode,
                RTRIM(c.cuecos) AS CostAccountCode,c.nulo AS RawStatus,
                i.Description AS InventoryAccountDescription,k.Description AS CostAccountDescription,
                COALESCE(i.Matches,0) AS InventoryMatches,COALESCE(k.Matches,0) AS CostMatches
            FROM dbo.invdbfconfiguracioncuentas c
            LEFT JOIN accounts i ON i.codcue=c.cueinv
            LEFT JOIN accounts k ON k.codcue=c.cuecos
            WHERE @IncludeInactive=1 OR c.nulo=0
            ORDER BY c.codtip;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync(new CommandDefinition(sql, new { IncludeInactive = includeInactive },
            commandTimeout: 15, cancellationToken: cancellationToken));
        var items = new List<AccountingAccountConfiguration>();
        foreach (IDictionary<string, object> row in rows)
        {
            var inventoryCode = Text(row, "InventoryAccountCode")!;
            var costCode = Text(row, "CostAccountCode")!;
            var warnings = new List<string>();
            if (inventoryCode.Length > 0 && Number(row, "InventoryMatches") != 1)
                warnings.Add("La cuenta de inventario está ausente o repetida en el catálogo.");
            if (costCode.Length > 0 && Number(row, "CostMatches") != 1)
                warnings.Add("La cuenta de costo está ausente o repetida en el catálogo.");
            items.Add(new(Number(row, "Code"), Text(row, "Description")!, inventoryCode, costCode,
                Number(row, "RawStatus"), Text(row, "InventoryAccountDescription"),
                Text(row, "CostAccountDescription"), warnings));
        }
        return Result<IReadOnlyList<AccountingAccountConfiguration>>.Success(items);
    }

    private static int Number(IDictionary<string, object> row, string key) =>
        Convert.ToInt32(row[key], CultureInfo.InvariantCulture);

    private static string? Text(IDictionary<string, object> row, string key) => row[key] is null or DBNull
        ? null : Convert.ToString(row[key], CultureInfo.InvariantCulture)?.TrimEnd();
}
