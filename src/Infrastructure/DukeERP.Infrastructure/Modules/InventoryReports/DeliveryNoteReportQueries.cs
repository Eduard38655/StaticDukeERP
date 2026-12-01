using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.InventoryReports;

namespace DukeERP.Infrastructure.Modules.InventoryReports;

/// <summary>
/// INVREPCONDUCES001-004 (sólo SELECT): dbo.invdbfconduces/invdbfdetconduces de la empresa (duke2 no tiene estas tablas);
/// productos y unidades de Duke_Comun. pa_inv_conduces no guarda numfac en la cabecera: la factura se toma de numfac o,
/// si está vacío, de refcon, y su fecha de dbo.invdbfventas.
/// </summary>
public sealed class DeliveryNoteReportQueries(ISqlConnectionFactory connectionFactory) : IDeliveryNoteReportQueries
{
    public async Task<IReadOnlyList<DeliveryNoteReportRow>> GetDeliveryNotesAsync(InventoryReportFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        const string sql = """
            SELECT TOP (@Limit) RTRIM(c.numcon) AS Number, c.feccon AS Date, RTRIM(ISNULL(c.horcon, '')) AS Time,
                RTRIM(ISNULL(c.refcon, '')) AS Reference, RTRIM(ISNULL(c.numfac, '')) AS InvoiceNumber, v.fecfac AS InvoiceDate,
                CAST(ISNULL(c.codcli, 0) AS int) AS CustomerId, RTRIM(ISNULL(c.nomcli, '')) AS CustomerName,
                RTRIM(ISNULL(c.entpor, '')) AS DeliveredBy, CAST(ISNULL(c.nulo, 0) AS int) AS RawStatus,
                CAST(ISNULL(d.numord, 0) AS int) AS Position, CAST(ISNULL(d.codpro, 0) AS int) AS ProductId,
                COALESCE(NULLIF(RTRIM(d.despro), ''), RTRIM(p.despro), '') AS ProductName,
                COALESCE(RTRIM(u.abruni), '') AS Unit,
                CAST(ISNULL(d.canven, 0) AS decimal(18, 2)) AS Invoiced, CAST(ISNULL(d.canpro, 0) AS decimal(18, 2)) AS Quantity,
                CAST(ISNULL(d.canent, 0) AS decimal(18, 2)) AS Delivered
            FROM dbo.invdbfconduces c
            LEFT JOIN dbo.invdbfdetconduces d ON d.numcon = c.numcon
            LEFT JOIN Duke_Comun.dbo.InvdbfProductos p ON p.codpro = d.codpro
            LEFT JOIN Duke_Comun.dbo.invdbfunidades u ON u.coduni = d.coduni
            OUTER APPLY (SELECT TOP (1) x.fecfac FROM dbo.invdbfventas x
                WHERE x.numfac = COALESCE(NULLIF(RTRIM(c.numfac), ''), RTRIM(c.refcon))) v
            WHERE c.feccon >= @From AND c.feccon < @To
                AND (@CustomerId IS NULL OR c.codcli = @CustomerId)
                AND (@ProductId IS NULL OR d.codpro = @ProductId)
                AND (@Status = 'all' OR (@Status = 'active' AND c.nulo = 0) OR (@Status = 'cancelled' AND c.nulo <> 0))
            ORDER BY c.feccon, c.numcon, d.numord
            OPTION (RECOMPILE);
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<DeliveryNoteReportRow>(new CommandDefinition(sql, new
        {
            Limit = limit, From = filter.RangeStart(), To = filter.RangeEnd(), filter.CustomerId, filter.ProductId, filter.Status,
        }, commandTimeout: 90, cancellationToken: cancellationToken))).AsList();
    }
}
