using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Facturacion;

namespace DukeERP.Infrastructure.Modules.Facturacion;

/// <summary>
/// Cobros por vendedor para los reportes de comisiones (cxcdbfcobros + cxcdbfdetcobros; factura en cxcdbfregistros).
/// El vendedor es el del cobro (cxcdbfcobros.codven) [inferido: el FRX agrupa por codven del cursor de cobros].
/// </summary>
public sealed class CommissionQueries(ISqlConnectionFactory connectionFactory) : ICommissionQueries
{
    private const int CommandTimeout = 60;

    public async Task<(IReadOnlyList<CommissionCollectionRow> Rows, bool Truncated)> CollectionsAsync(DateOnly from, DateOnly to, int? sellerId,
        int limit, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<CommissionCollectionRow>(new CommandDefinition("""
            SELECT TOP (@Limit)
                CONVERT(int, c.codven) AS SellerId, LTRIM(RTRIM(ISNULL(e.nomemp, N''))) AS SellerName, LTRIM(RTRIM(c.numcob)) AS CollectionNumber,
                c.feccob AS CollectionDate, c.codcli AS CustomerId, LTRIM(RTRIM(ISNULL(k.nomcli, N''))) AS CustomerName,
                LTRIM(RTRIM(d.numreg)) AS InvoiceNumber, ISNULL(r.fecreg, d.fecreg) AS InvoiceDate, CONVERT(decimal(18,2), d.moncob) AS Amount,
                CONVERT(decimal(18,2), ISNULL(r.totreg, 0)) AS InvoiceTotal, CONVERT(decimal(18,2), ISNULL(r.totitb, 0)) AS InvoiceItbis
            FROM dbo.cxcdbfcobros AS c
            INNER JOIN dbo.cxcdbfdetcobros AS d ON d.numcob = c.numcob
            OUTER APPLY (SELECT TOP (1) x.fecreg, x.totreg, x.totitb FROM dbo.cxcdbfregistros AS x WHERE x.numreg = d.numreg AND x.nulo = 0) AS r
            LEFT JOIN dbo.nomdbfempleados AS e ON e.codemp = c.codven
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS k ON k.codcli = c.codcli
            WHERE c.nulo = 0 AND c.feccob >= @From AND c.feccob < DATEADD(day, 1, @To)
              AND (@SellerId IS NULL OR c.codven = @SellerId) AND d.moncob <> 0
            ORDER BY c.codven, c.feccob, c.numcob, d.numreg
            OPTION (RECOMPILE);
            """, new { Limit = limit + 1, From = from.ToDateTime(TimeOnly.MinValue), To = to.ToDateTime(TimeOnly.MinValue), SellerId = sellerId },
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken))).AsList();
        var truncated = rows.Count > limit;
        if (truncated) rows.RemoveAt(rows.Count - 1);
        return (rows, truncated);
    }

    /// <summary>Cheques devueltos (cxcdbfregistros tipreg = 5) del vendedor en el período: columna «Che.Dev» del FRX 004.</summary>
    public async Task<IReadOnlyDictionary<int, decimal>> ReturnedChecksAsync(DateOnly from, DateOnly to, int? sellerId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<(int SellerId, decimal Total)>(new CommandDefinition("""
            SELECT CONVERT(int, codven), CONVERT(decimal(18,2), SUM(totreg))
            FROM dbo.cxcdbfregistros
            WHERE tipreg = 5 AND nulo = 0 AND fecreg >= @From AND fecreg < DATEADD(day, 1, @To) AND (@SellerId IS NULL OR codven = @SellerId)
            GROUP BY codven;
            """, new { From = from.ToDateTime(TimeOnly.MinValue), To = to.ToDateTime(TimeOnly.MinValue), SellerId = sellerId },
            commandTimeout: CommandTimeout, cancellationToken: cancellationToken));
        return rows.ToDictionary(row => row.SellerId, row => row.Total);
    }
}
