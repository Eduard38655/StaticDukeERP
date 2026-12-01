using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.InventoryProcesses;

namespace DukeERP.Infrastructure.Modules.InventoryProcesses;

/// <summary>Conduces (36): duke.dbo.invdbfconduces/invdbfdetconduces (duke2 no tiene estas tablas).</summary>
public sealed class SqlDeliveryNoteStore(ISqlConnectionFactory connectionFactory) : IDeliveryNoteStore
{
    private const int TimeoutSeconds = 15;

    private const string SummarySelect = """
        RTRIM(c.numcon) AS Number, c.feccon AS Date, COALESCE(LTRIM(RTRIM(c.refcon)), '') AS Reference, ISNULL(c.codcli, 0) AS CustomerId,
        COALESCE(LTRIM(RTRIM(c.nomcli)), '') AS CustomerName, COALESCE(LTRIM(RTRIM(c.numfac)), '') AS InvoiceNumber,
        CONVERT(decimal(18,2), ISNULL(c.totcon, 0)) AS Total, ISNULL(c.nulo, 0) AS RawStatus, c.sucursal AS BranchId
        """;

    public async Task<PagedResult<DeliveryNoteSummary>> GetAllAsync(DeliveryNoteFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        const string where = """
            WHERE (@Search IS NULL OR c.numcon LIKE '%' + @Search + '%' OR c.nomcli LIKE '%' + @Search + '%' OR c.refcon LIKE '%' + @Search + '%')
                AND (@From IS NULL OR c.feccon >= @From) AND (@To IS NULL OR c.feccon < DATEADD(day, 1, @To))
                AND (@RawStatus IS NULL OR c.nulo = @RawStatus)
            """;
        var parameters = new
        {
            Search = SqlPurchasingProcessStore.Like(string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim()),
            From = filter.From?.ToDateTime(TimeOnly.MinValue), To = filter.To?.ToDateTime(TimeOnly.MinValue), filter.RawStatus,
            Offset = (filter.Page - 1) * filter.PageSize, filter.PageSize,
        };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var results = await connection.QueryMultipleAsync(new CommandDefinition($"""
            SELECT COUNT(*) FROM dbo.invdbfconduces c {where};
            SELECT {SummarySelect} FROM dbo.invdbfconduces c {where}
            ORDER BY c.feccon DESC, c.numcon DESC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, parameters, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
        var count = await results.ReadSingleAsync<int>();
        var items = (await results.ReadAsync<SummaryRow>()).Select(row => row.ToSummary()).ToList();
        return new(items, filter.Page, filter.PageSize, count, (int)Math.Ceiling(count / (double)filter.PageSize));
    }

    public async Task<DeliveryNoteDocument?> GetAsync(string number, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var results = await connection.QueryMultipleAsync(new CommandDefinition($"""
            SELECT TOP (2) {SummarySelect}, COALESCE(c.entpor, '') AS DeliveredBy, COALESCE(c.comcon, '') AS Comment, ISNULL(c.codalm, 0) AS WarehouseId,
                ISNULL(c.codven, 0) AS SellerId, CONVERT(decimal(18,2), ISNULL(c.subtot, 0)) AS Subtotal, CONVERT(decimal(18,2), ISNULL(c.totdes, 0)) AS Discount,
                CONVERT(decimal(18,2), ISNULL(c.totitb, 0)) AS Tax, COALESCE(c.envio_nombre, '') AS ShipName, COALESCE(c.envio_direccion, '') AS ShipAddress,
                COALESCE(c.envio_sector, '') AS ShipSector, COALESCE(c.envio_telefono, '') AS ShipPhone,
                CASE WHEN c.nulo <> 0 THEN c.feccan END AS CanceledAt, COALESCE(LTRIM(RTRIM(c.notcan)), '') AS CancellationReason
            FROM dbo.invdbfconduces c WHERE c.numcon = @Number;
            SELECT ISNULL(d.numord, 0) AS Position, d.codpro AS ProductId,
                COALESCE(NULLIF(LTRIM(RTRIM(d.despro)), ''), LTRIM(RTRIM(p.despro)), CONVERT(nvarchar(20), d.codpro)) AS Description,
                COALESCE(LTRIM(RTRIM(u.abruni)), CONVERT(nvarchar(20), d.coduni)) AS UnitName,
                CONVERT(decimal(18,6), ISNULL(d.canpro, 0)) AS Quantity, CONVERT(decimal(18,6), ISNULL(d.preven, 0)) AS UnitPrice,
                CONVERT(decimal(18,2), ISNULL(d.mondes, 0)) AS Discount, CONVERT(decimal(18,2), ISNULL(d.monitb, 0)) AS Tax,
                CONVERT(decimal(18,2), ISNULL(d.monimp, 0)) AS Amount
            FROM dbo.invdbfdetconduces d
            LEFT JOIN Duke_comun.dbo.InvdbfProductos p ON p.codpro = d.codpro
            LEFT JOIN Duke_comun.dbo.invdbfunidades u ON u.coduni = d.coduni
            WHERE d.numcon = @Number ORDER BY d.numord, d.codpro;
            """, new { Number = number }, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
        var headers = (await results.ReadAsync<DetailRow>()).AsList();
        var lines = (await results.ReadAsync<DeliveryNoteLine>()).AsList();
        if (headers.Count != 1) return null;
        var h = headers[0];
        return new(h.ToSummary(), h.DeliveredBy.Trim(), h.Comment.Trim(), h.WarehouseId, h.SellerId, h.Subtotal, h.Discount, h.Tax,
            h.ShipName.Trim(), h.ShipAddress.Trim(), h.ShipSector.Trim(), h.ShipPhone.Trim(), h.CanceledAt, h.CancellationReason, lines);
    }

    public async Task<DeliverableInvoice?> GetDeliverableInvoiceAsync(string invoiceNumber, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var results = await connection.QueryMultipleAsync(new CommandDefinition("""
            SELECT TOP (2) RTRIM(v.numfac) AS Number, v.fecfac AS Date, ISNULL(v.codcli, 0) AS CustomerId, COALESCE(LTRIM(RTRIM(v.nomcli)), '') AS CustomerName,
                ISNULL(v.codven, 0) AS SellerId, ISNULL(v.codalm, 1) AS WarehouseId, ISNULL(v.nulo, 0) AS RawStatus
            FROM dbo.invdbfventas v WHERE v.numfac = @Number;
            SELECT ISNULL(d.numord, 0) AS Position, d.codpro AS ProductId, d.coduni AS UnitId,
                COALESCE(NULLIF(LTRIM(RTRIM(d.despro)), ''), LTRIM(RTRIM(p.despro)), CONVERT(nvarchar(20), d.codpro)) AS Description,
                CONVERT(decimal(18,6), ISNULL(d.canven, 0)) AS Invoiced, CONVERT(decimal(18,6), ISNULL(d.balance_conduce, 0)) AS Pending,
                CONVERT(decimal(18,6), ISNULL(d.preven, 0)) AS UnitPrice, CONVERT(decimal(18,2), ISNULL(d.pordes, 0)) AS DiscountPercent,
                CONVERT(decimal(18,2), ISNULL(d.monimp, 0)) AS Amount, CONVERT(decimal(18,2), ISNULL(d.monitb, 0)) AS Tax,
                CONVERT(decimal(18,6), CASE WHEN ISNULL(d.conuni, 0) > 0 THEN d.conuni ELSE 1 END) AS Factor,
                CONVERT(decimal(18,6), ISNULL(d.moncos, 0)) AS UnitCost, CONVERT(decimal(18,2), ISNULL(d.tasitb, 0)) AS TaxRate
            FROM dbo.invdbfdetventas d
            LEFT JOIN Duke_comun.dbo.InvdbfProductos p ON p.codpro = d.codpro
            WHERE d.numfac = @Number ORDER BY d.numord, d.codpro;
            """, new { Number = invoiceNumber }, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
        var headers = (await results.ReadAsync<InvoiceRow>()).AsList();
        var lines = (await results.ReadAsync<DeliverableLine>()).AsList();
        if (headers.Count == 0) return null;
        var h = headers[0];
        return new(h.Number, h.Date, h.CustomerId, h.CustomerName, h.SellerId, h.WarehouseId, h.RawStatus, lines, headers.Count);
    }

    private record SummaryRow
    {
        public string Number { get; init; } = "";
        public DateTime Date { get; init; }
        public string Reference { get; init; } = "";
        public int CustomerId { get; init; }
        public string CustomerName { get; init; } = "";
        public string InvoiceNumber { get; init; } = "";
        public decimal Total { get; init; }
        public int RawStatus { get; init; }
        public int? BranchId { get; init; }
        public DeliveryNoteSummary ToSummary() => new(Number, Date, Reference, CustomerId, CustomerName, InvoiceNumber, Total, RawStatus, BranchId);
    }

    private sealed record DetailRow : SummaryRow
    {
        public string DeliveredBy { get; init; } = "";
        public string Comment { get; init; } = "";
        public int WarehouseId { get; init; }
        public int SellerId { get; init; }
        public decimal Subtotal { get; init; }
        public decimal Discount { get; init; }
        public decimal Tax { get; init; }
        public string ShipName { get; init; } = "";
        public string ShipAddress { get; init; } = "";
        public string ShipSector { get; init; } = "";
        public string ShipPhone { get; init; } = "";
        public DateTime? CanceledAt { get; init; }
        public string CancellationReason { get; init; } = "";
    }

    private sealed record InvoiceRow
    {
        public string Number { get; init; } = "";
        public DateTime Date { get; init; }
        public int CustomerId { get; init; }
        public string CustomerName { get; init; } = "";
        public int SellerId { get; init; }
        public int WarehouseId { get; init; }
        public int RawStatus { get; init; }
    }
}

/// <summary>Estadísticas de ventas (111) sobre view_inv_movimiento_ventas (excluye anuladas, nulo = 0).</summary>
public sealed class SqlSalesStatisticsQueries(ISqlConnectionFactory connectionFactory) : ISalesStatisticsQueries
{
    public async Task<IReadOnlyList<SalesStatisticsRow>> GetAsync(SalesStatisticsFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var (key, label) = filter.GroupBy switch
        {
            "customer" => ("CONVERT(nvarchar(100), LTRIM(RTRIM(v.nomcli)))", "MAX(LTRIM(RTRIM(v.nomcli)))"),
            "month" => ("CONVERT(nvarchar(7), v.fecfac, 126)", "MAX(CONVERT(nvarchar(7), v.fecfac, 126))"),
            "day" => ("CONVERT(nvarchar(10), v.fecfac, 23)", "MAX(CONVERT(nvarchar(10), v.fecfac, 23))"),
            _ => ("CONVERT(nvarchar(100), v.codpro)", "MAX(LTRIM(RTRIM(v.despro)))"),
        };
        var order = filter.GroupBy is "month" or "day" ? "[Key]" : "Sales DESC, [Key]";
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<SalesStatisticsRow>(new CommandDefinition($"""
            SELECT TOP (@Top) {key} AS [Key], COALESCE({label}, '') AS Label, COUNT(DISTINCT v.numfac) AS Documents,
                CONVERT(decimal(18,2), SUM(v.canven)) AS Quantity, CONVERT(decimal(18,2), SUM(v.monimp)) AS Sales,
                CONVERT(decimal(18,2), SUM(v.mondes)) AS Discount, CONVERT(decimal(18,2), SUM(v.monitb)) AS Tax,
                CONVERT(decimal(18,2), SUM(v.moncos * v.canven)) AS Cost,
                CONVERT(decimal(18,2), SUM(v.monimp) - SUM(v.moncos * v.canven)) AS Margin
            FROM dbo.view_inv_movimiento_ventas v
            WHERE v.fecfac >= @From AND v.fecfac < DATEADD(day, 1, @To)
                AND (@Search IS NULL OR v.despro LIKE '%' + @Search + '%' OR v.nomcli LIKE '%' + @Search + '%'
                    OR v.refpro LIKE '%' + @Search + '%' OR CONVERT(varchar(20), v.codpro) = @Raw)
            GROUP BY {key}
            ORDER BY {order};
            """, new
        {
            filter.Top, From = filter.From.ToDateTime(TimeOnly.MinValue), To = filter.To.ToDateTime(TimeOnly.MinValue),
            Search = SqlPurchasingProcessStore.Like(filter.Search), Raw = filter.Search,
        }, commandTimeout: 60, cancellationToken: cancellationToken))).AsList();
    }
}
