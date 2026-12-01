using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.InventoryProcesses;

namespace DukeERP.Infrastructure.Modules.InventoryProcesses;

/// <summary>Lecturas de solo consulta para los procesos de compras. Maestros compartidos siempre en Duke_comun.dbo.</summary>
public sealed class SqlPurchasingProcessStore(ISqlConnectionFactory connectionFactory) : IPurchasingProcessStore
{
    private const int TimeoutSeconds = 15;

    internal static string? Like(string? search) => search is null ? null
        : search.Replace("[", "[[]", StringComparison.Ordinal).Replace("%", "[%]", StringComparison.Ordinal).Replace("_", "[_]", StringComparison.Ordinal);

    private const string SupplierSelect = """
        SELECT s.codsup AS Id, COALESCE(LTRIM(RTRIM(s.nomsup)), '') AS Name, COALESCE(LTRIM(RTRIM(s.rncsup)), '') AS Rnc,
            ISNULL(s.codcon, 0) AS ConditionId, ISNULL(s.codgas, 0) AS ExpenseCode,
            CAST(CASE WHEN ISNULL(s.nulo, 0) = 0 THEN 1 ELSE 0 END AS bit) AS IsActive
        FROM dbo.cxpdbfsuplidor s
        """;

    public async Task<IReadOnlyList<SupplierOption>> SearchSuppliersAsync(string? search, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<SupplierOption>(new CommandDefinition($"""
            SELECT TOP (30) x.* FROM ({SupplierSelect}
                WHERE ISNULL(s.nulo, 0) = 0 AND (@Search IS NULL OR s.nomsup LIKE '%' + @Search + '%'
                    OR s.rncsup LIKE '%' + @Search + '%' OR CONVERT(varchar(20), s.codsup) = @Raw)) x
            ORDER BY x.Name, x.Id;
            """, new { Search = Like(search), Raw = search }, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<SupplierOption?> GetSupplierAsync(int supplierId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<SupplierOption>(new CommandDefinition(SupplierSelect + " WHERE s.codsup = @Id;",
            new { Id = supplierId }, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken))).AsList();
        return rows.Count == 1 ? rows[0] : null;
    }

    public async Task<IReadOnlyList<ProductOption>> SearchProductsAsync(string? search, int? warehouseId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ProductOption>(new CommandDefinition("""
            SELECT TOP (50) p.codpro AS Id, COALESCE(LTRIM(RTRIM(p.despro)), '') AS Name,
                COALESCE(LTRIM(RTRIM(p.refpro)), '') AS Reference, COALESCE(LTRIM(RTRIM(p.barpro)), '') AS Barcode,
                CONVERT(decimal(18,6), ISNULL(s.acumulado, 0)) AS Stock,
                CAST(CASE WHEN p.itbpro = 1 THEN 1 ELSE 0 END AS bit) AS Taxed, ISNULL(p.coduni, 0) AS BaseUnitId
            FROM Duke_comun.dbo.InvdbfProductos p
            LEFT JOIN dbo.View_inv_productos_almacen s ON s.codigo_producto = p.codpro AND s.almacen = @WarehouseId
            WHERE p.nulo = 0 AND (@Search IS NULL OR p.despro LIKE '%' + @Search + '%' OR p.refpro LIKE '%' + @Search + '%'
                OR p.barpro LIKE '%' + @Search + '%' OR CONVERT(varchar(20), p.codpro) = @Raw)
            ORDER BY p.despro, p.codpro;
            """, new { Search = Like(search), Raw = search, WarehouseId = warehouseId ?? 1 }, commandTimeout: TimeoutSeconds,
            cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<ProductUnitInfo>> GetUnitsAsync(IReadOnlyCollection<int> productIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(productIds);
        if (productIds.Count == 0) return [];
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ProductUnitInfo>(new CommandDefinition("""
            SELECT u.codpro AS ProductId, u.coduni AS UnitId,
                COALESCE(LTRIM(RTRIM(m.desuni)), CONVERT(nvarchar(20), u.coduni)) AS UnitName,
                CONVERT(decimal(18,6), ISNULL(u.conuni, 0)) AS Factor, CONVERT(decimal(18,6), ISNULL(u.cospro, 0)) AS Cost,
                CONVERT(decimal(18,6), ISNULL(u.precom, 0)) AS PurchasePrice, CONVERT(decimal(18,6), ISNULL(u.precon, 0)) AS SalePrice,
                COALESCE(LTRIM(RTRIM(p.despro)), '') AS ProductName, CAST(CASE WHEN p.itbpro = 1 THEN 1 ELSE 0 END AS bit) AS Taxed,
                CAST(CASE WHEN ISNULL(u.nulo, 0) = 0 AND p.nulo = 0 AND ISNULL(m.nulo, 0) = 0 THEN 1 ELSE 0 END AS bit) AS IsActive
            FROM Duke_comun.dbo.invdbfproductosunidad u
            INNER JOIN Duke_comun.dbo.InvdbfProductos p ON p.codpro = u.codpro
            LEFT JOIN Duke_comun.dbo.invdbfunidades m ON m.coduni = u.coduni
            WHERE u.codpro IN @Ids
            ORDER BY u.codpro, u.conuni, u.coduni;
            """, new { Ids = productIds.Take(2000).ToArray() }, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<CatalogOption>> GetWarehousesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<CatalogOption>(new CommandDefinition(
            "SELECT codalm AS Id, COALESCE(LTRIM(RTRIM(desalm)), '') AS Name FROM Duke_comun.dbo.invdbfalmacenes WHERE nulo = 0 AND codalm BETWEEN 1 AND 255 ORDER BY codalm;",
            commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<decimal> GetTaxRateAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        // Configuración 1 = ITBIS (18.00 en la base verificada).
        var rate = await connection.ExecuteScalarAsync<decimal?>(new CommandDefinition(
            "SELECT TOP (1) CONVERT(decimal(18,2), valor1) FROM dbo.invdbfconfiguracion WHERE numero = 1;",
            commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
        return rate is > 0 and < 100 ? rate.Value : 18m;
    }

    public async Task<StoredOrder?> GetOrderAsync(string number, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var results = await connection.QueryMultipleAsync(new CommandDefinition("""
            SELECT TOP (2) RTRIM(o.numord) AS Number, o.fecord AS Date, COALESCE(LTRIM(RTRIM(o.reford)), '') AS Reference,
                o.codsup AS SupplierId, COALESCE(LTRIM(RTRIM(s.nomsup)), '') AS SupplierName, ISNULL(o.tipitb, 0) AS TaxMode,
                ISNULL(CONVERT(int, o.moneda), 0) AS CurrencyId, COALESCE(o.comord, '') AS Comment, ISNULL(o.totfle, 0) AS Freight,
                ISNULL(o.totord, 0) AS Total, ISNULL(o.nulo, 0) AS RawStatus, ISNULL(o.estord, 0) AS OrderStatus,
                COALESCE(LTRIM(RTRIM(o.numcom)), '') AS LinkedPurchase, COALESCE(LTRIM(RTRIM(o.procesado)), '') AS Processed,
                o.Sucursal AS BranchId
            FROM dbo.invdbfordenes o
            OUTER APPLY (SELECT TOP (1) nomsup FROM dbo.cxpdbfsuplidor x WHERE x.codsup = o.codsup) s
            WHERE o.numord = @Number;
            SELECT d.orden AS Position, d.codpro AS ProductId, d.coduni AS UnitId,
                COALESCE(NULLIF(LTRIM(RTRIM(d.despro)), ''), LTRIM(RTRIM(p.despro)), CONVERT(nvarchar(20), d.codpro)) AS Description,
                CONVERT(decimal(18,6), d.canord) AS Quantity, CONVERT(decimal(18,6), d.preord) AS UnitPrice, d.mondes AS Discount,
                d.monitb AS Tax, d.monimp AS Amount, CONVERT(decimal(18,6), ISNULL(d.conuni, 1)) AS Factor, ISNULL(d.canrec, 0) AS Received
            FROM dbo.invdbfdetordenes d
            LEFT JOIN Duke_comun.dbo.InvdbfProductos p ON p.codpro = d.codpro
            WHERE d.numord = @Number ORDER BY d.orden, d.codpro;
            """, new { Number = number }, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
        var headers = (await results.ReadAsync<OrderRow>()).AsList();
        var lines = (await results.ReadAsync<StoredOrderLine>()).AsList();
        if (headers.Count == 0) return null;
        var h = headers[0];
        return new(h.Number, DateOnly.FromDateTime(h.Date), h.Reference, h.SupplierId, h.SupplierName, h.TaxMode, h.CurrencyId,
            h.Comment, h.Freight, h.Total, h.RawStatus, h.OrderStatus, h.LinkedPurchase, h.Processed, h.BranchId, lines, headers.Count);
    }

    public async Task<StoredPurchase?> GetPurchaseAsync(string number, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var results = await connection.QueryMultipleAsync(new CommandDefinition("""
            SELECT TOP (2) RTRIM(c.numfac) AS Number, c.fecfac AS Date, c.codsup AS SupplierId, COALESCE(LTRIM(RTRIM(s.nomsup)), '') AS SupplierName,
                COALESCE(LTRIM(RTRIM(c.ncffac)), '') AS Ncf, CONVERT(int, ISNULL(c.tipitb, 0)) AS TaxMode, ISNULL(c.tipfac, 0) AS Credit,
                ISNULL(c.moneda, 1) AS CurrencyId, CASE WHEN ISNULL(c.tasa, 0) > 0 THEN c.tasa ELSE 1 END AS ExchangeRate,
                ISNULL(c.codalm, 1) AS WarehouseId, ISNULL(c.nulo, 0) AS RawStatus, c.sucursal AS BranchId, ISNULL(c.totfac, 0) AS Total
            FROM dbo.invdbfcompras c
            OUTER APPLY (SELECT TOP (1) nomsup FROM dbo.cxpdbfsuplidor x WHERE x.codsup = c.codsup) s
            WHERE c.numfac = @Number;
            SELECT ISNULL(d.numord, 0) AS Position, d.codpro AS ProductId, d.coduni AS UnitId,
                COALESCE(LTRIM(RTRIM(p.despro)), CONVERT(nvarchar(20), d.codpro)) AS Description,
                CONVERT(decimal(18,6), d.cancom) AS Quantity, CONVERT(decimal(18,6), ISNULL(d.candev, 0)) AS Returned,
                CONVERT(decimal(18,6), d.precom) AS UnitPrice, ISNULL(d.mondes, 0) AS Discount, ISNULL(d.tasa_itbis, 0) AS TaxRate,
                ISNULL(d.monitb, 0) AS Tax, ISNULL(d.moncos, 0) AS UnitCost, CONVERT(decimal(18,6), CASE WHEN ISNULL(d.conuni, 0) > 0 THEN d.conuni ELSE 1 END) AS Factor
            FROM dbo.invdbfdetcompras d
            LEFT JOIN Duke_comun.dbo.InvdbfProductos p ON p.codpro = d.codpro
            WHERE d.numfac = @Number ORDER BY d.numord, d.codpro;
            """, new { Number = number }, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
        var headers = (await results.ReadAsync<PurchaseRow>()).AsList();
        var lines = (await results.ReadAsync<StoredPurchaseLine>()).AsList();
        if (headers.Count == 0) return null;
        var h = headers[0];
        return new(h.Number, DateOnly.FromDateTime(h.Date), h.SupplierId, h.SupplierName, h.Ncf, h.TaxMode, h.Credit, h.CurrencyId,
            h.ExchangeRate, h.WarehouseId, h.RawStatus, h.BranchId, h.Total, lines, headers.Count);
    }

    public async Task<CancellationHeader?> GetCancellationHeaderAsync(CancellableDocument document, string number, CancellationToken cancellationToken = default)
    {
        var sql = document switch
        {
            CancellableDocument.Purchase => "SELECT TOP (2) ISNULL(nulo, 0) AS RawStatus, sucursal AS BranchId, '' AS Reference FROM dbo.invdbfcompras WHERE numfac = @Number;",
            CancellableDocument.PurchaseReturn => "SELECT TOP (2) ISNULL(nulo, 0) AS RawStatus, sucursal AS BranchId, COALESCE(RTRIM(refdev), '') AS Reference FROM dbo.invdbfdevcompras WHERE numdev = @Number;",
            CancellableDocument.Invoice => "SELECT TOP (2) ISNULL(nulo, 0) AS RawStatus, sucursal AS BranchId, '' AS Reference FROM dbo.invdbfventas WHERE numfac = @Number;",
            _ => "SELECT TOP (2) ISNULL(nulo, 0) AS RawStatus, sucursal AS BranchId, COALESCE(RTRIM(numfac), '') AS Reference FROM dbo.invdbfconduces WHERE numcon = @Number;",
        };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<CancellationRow>(new CommandDefinition(sql, new { Number = number },
            commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken))).AsList();
        return rows.Count == 0 ? null : new(rows.Count, rows[0].RawStatus, rows[0].BranchId, rows[0].Reference.Trim());
    }

    private sealed record OrderRow
    {
        public string Number { get; init; } = "";
        public DateTime Date { get; init; }
        public string Reference { get; init; } = "";
        public int SupplierId { get; init; }
        public string SupplierName { get; init; } = "";
        public int TaxMode { get; init; }
        public int CurrencyId { get; init; }
        public string Comment { get; init; } = "";
        public decimal Freight { get; init; }
        public decimal Total { get; init; }
        public int RawStatus { get; init; }
        public int OrderStatus { get; init; }
        public string LinkedPurchase { get; init; } = "";
        public string Processed { get; init; } = "";
        public int? BranchId { get; init; }
    }

    private sealed record PurchaseRow
    {
        public string Number { get; init; } = "";
        public DateTime Date { get; init; }
        public int SupplierId { get; init; }
        public string SupplierName { get; init; } = "";
        public string Ncf { get; init; } = "";
        public int TaxMode { get; init; }
        public int Credit { get; init; }
        public int CurrencyId { get; init; }
        public decimal ExchangeRate { get; init; }
        public int WarehouseId { get; init; }
        public int RawStatus { get; init; }
        public int? BranchId { get; init; }
        public decimal Total { get; init; }
    }

    private sealed record CancellationRow
    {
        public int RawStatus { get; init; }
        public int? BranchId { get; init; }
        public string Reference { get; init; } = "";
    }
}
