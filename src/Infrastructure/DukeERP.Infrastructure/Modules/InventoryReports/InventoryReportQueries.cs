using System.Data;
using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.InventoryReports;

namespace DukeERP.Infrastructure.Modules.InventoryReports;

/// <summary>
/// Lecturas (sólo SELECT) de los reportes de inventario. Los maestros compartidos (productos, departamentos, marcas,
/// unidades, almacenes, clientes, rutas) se califican siempre con Duke_Comun.dbo. Inventario a la fecha y movimientos
/// reutilizan pa_inv_inventario_fecha y pa_inv_movimientos_inventario, que sólo leen (el segundo usa una tabla #temporal).
/// </summary>
public sealed class InventoryReportQueries(ISqlConnectionFactory connectionFactory) : IInventoryReportQueries
{
    private const int CommandTimeout = 90;
    private const int ProcedureTimeout = 240;

    private static string StatusClause(string alias) =>
        $"(@Status = 'all' OR (@Status = 'active' AND {alias}.nulo = 0) OR (@Status = 'cancelled' AND {alias}.nulo <> 0))";

    public async Task<InventoryReportCatalogs> GetCatalogsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CAST(codalm AS int) AS Code, RTRIM(desalm) AS Description FROM Duke_Comun.dbo.invdbfalmacenes WHERE nulo = 0 ORDER BY desalm;
            SELECT CAST(coddep AS int) AS Code, RTRIM(desdep) AS Description FROM Duke_Comun.dbo.invdbfdepartamentos WHERE nulo = 0 ORDER BY desdep;
            SELECT CAST(codmar AS int) AS Code, RTRIM(desmar) AS Description FROM Duke_Comun.dbo.invdbfmarcas WHERE nulo = 0 ORDER BY desmar;
            SELECT CAST(codsup AS int) AS Code, RTRIM(nomsup) AS Description FROM dbo.cxpdbfsuplidor WHERE nulo = 0 ORDER BY nomsup;
            SELECT CAST(CodEmp AS int) AS Code, RTRIM(nomemp) AS Description FROM dbo.nomdbfempleados
                WHERE nulo = 0 AND (venemp <> 0 OR CodEmp IN (SELECT codven FROM Duke_Comun.dbo.cxcdbfrutas)
                    OR CodEmp IN (SELECT codven FROM Duke_Comun.dbo.cxcdbfclientes)) ORDER BY nomemp;
            SELECT CAST(CodRut AS int) AS Code, RTRIM(desrut) AS Description FROM Duke_Comun.dbo.cxcdbfrutas WHERE nulo = 0 ORDER BY desrut;
            SELECT CAST(codtip AS int) AS Code, RTRIM(destip) AS Description FROM dbo.invdbftipos WHERE nulo = 0 ORDER BY destip;
            SELECT CAST(numreg AS int) AS Code, RTRIM(desreg) AS Description FROM Duke_Comun.dbo.invdbflistasproductos WHERE nulo = 0 ORDER BY desreg;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var grid = await connection.QueryMultipleAsync(Command(sql, null, cancellationToken));
        var almacenes = (await grid.ReadAsync<InventoryReportOption>()).ToArray();
        var departamentos = (await grid.ReadAsync<InventoryReportOption>()).ToArray();
        var marcas = (await grid.ReadAsync<InventoryReportOption>()).ToArray();
        var suplidores = (await grid.ReadAsync<InventoryReportOption>()).ToArray();
        var vendedores = (await grid.ReadAsync<InventoryReportOption>()).ToArray();
        var rutas = (await grid.ReadAsync<InventoryReportOption>()).ToArray();
        var tipos = (await grid.ReadAsync<InventoryReportOption>()).ToArray();
        var listas = (await grid.ReadAsync<InventoryReportOption>()).ToArray();
        return new(almacenes, departamentos, marcas, suplidores, vendedores, rutas, tipos, listas);
    }

    public async Task<IReadOnlyList<InventoryReportProductOption>> SearchProductsAsync(string search, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT TOP (30) CAST(codpro AS int) AS Code, RTRIM(ISNULL(despro, '')) AS Description, RTRIM(ISNULL(refpro, '')) AS Reference,
                RTRIM(ISNULL(barpro, '')) AS Barcode, CAST(ISNULL(nulo, 0) AS int) AS RawStatus
            FROM Duke_Comun.dbo.InvdbfProductos
            WHERE @Search = '' OR despro LIKE @Like ESCAPE '^' OR refpro LIKE @Like ESCAPE '^' OR barpro LIKE @Like ESCAPE '^'
                OR (@Code IS NOT NULL AND codpro = @Code)
            ORDER BY CASE WHEN codpro = @Code THEN 0 ELSE 1 END, despro;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventoryReportProductOption>(Command(sql, SearchParameters(search), cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<InventoryReportCustomerOption>> SearchCustomersAsync(string search, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT TOP (30) CAST(codcli AS int) AS Code, RTRIM(ISNULL(nomcli, '')) AS Name, RTRIM(ISNULL(rnccli, '')) AS Rnc,
                CAST(ISNULL(nulo, 0) AS int) AS RawStatus
            FROM Duke_Comun.dbo.cxcdbfclientes
            WHERE @Search = '' OR nomcli LIKE @Like ESCAPE '^' OR rnccli LIKE @Like ESCAPE '^' OR (@Code IS NOT NULL AND codcli = @Code)
            ORDER BY CASE WHEN codcli = @Code THEN 0 ELSE 1 END, nomcli;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventoryReportCustomerOption>(Command(sql, SearchParameters(search), cancellationToken))).ToArray();
    }

    private const string ProductColumns = """
        CAST(p.codpro AS int) AS Code, RTRIM(ISNULL(p.despro, '')) AS Description, RTRIM(ISNULL(p.refpro, '')) AS Reference,
        RTRIM(ISNULL(p.barpro, '')) AS Barcode, CAST(ISNULL(p.exipro, 0) AS decimal(18, 4)) AS Stock,
        CAST(ISNULL(p.cospro, 0) AS decimal(18, 4)) AS Cost, CAST(ISNULL(p.precon, 0) AS decimal(18, 4)) AS CashPrice,
        CAST(ISNULL(p.precre, 0) AS decimal(18, 4)) AS CreditPrice, CAST(ISNULL(p.preesp, 0) AS decimal(18, 4)) AS SpecialPrice,
        CAST(ISNULL(p.minpro, 0) AS decimal(18, 4)) AS Minimum, CAST(ISNULL(p.coddep, 0) AS int) AS DepartmentId,
        RTRIM(ISNULL(d.desdep, '')) AS Department, CAST(ISNULL(p.codmar, 0) AS int) AS BrandId, RTRIM(ISNULL(m.desmar, '')) AS Brand,
        RTRIM(ISNULL(u.desuni, '')) AS Unit, CAST(ISNULL(p.codsup, 0) AS int) AS SupplierId, RTRIM(ISNULL(s.nomsup, '')) AS Supplier,
        CAST(ISNULL(p.nulo, 0) AS int) AS RawStatus
        """;

    private const string ProductJoins = """
        LEFT JOIN Duke_Comun.dbo.invdbfdepartamentos d ON d.coddep = p.coddep
        LEFT JOIN Duke_Comun.dbo.invdbfmarcas m ON m.codmar = p.codmar
        LEFT JOIN Duke_Comun.dbo.invdbfunidades u ON u.coduni = p.coduni
        LEFT JOIN dbo.cxpdbfsuplidor s ON s.codsup = p.codsup
        """;

    public async Task<IReadOnlyList<InventoryProductRow>> GetProductsAsync(InventoryReportFilter filter, bool withSales,
        bool belowMinimum, bool withMinimum, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // Existencia del maestro (exipro), igual que los FRX de productos.
        var sold = withSales ? """
            LEFT JOIN (SELECT dv.codpro, SUM(dv.canven) AS cantidad FROM dbo.invdbfventas v
                INNER JOIN dbo.invdbfdetventas dv ON dv.numfac = v.numfac
                WHERE v.nulo = 0 AND v.fecfac >= @From AND v.fecfac < @Until GROUP BY dv.codpro) vendidos ON vendidos.codpro = p.codpro
            """ : string.Empty;
        var sql = $"""
            SELECT TOP (@Limit) {ProductColumns},
                CAST({(withSales ? "ISNULL(vendidos.cantidad, 0)" : "0")} AS decimal(18, 4)) AS SoldQuantity
            FROM Duke_Comun.dbo.InvdbfProductos p
            {ProductJoins}
            {sold}
            WHERE (@ProductId IS NULL OR p.codpro = @ProductId) AND (@DepartmentId IS NULL OR p.coddep = @DepartmentId)
                AND (@BrandId IS NULL OR p.codmar = @BrandId) AND (@SupplierId IS NULL OR p.codsup = @SupplierId)
                AND {StatusClause("p")}
                AND (@Search = '' OR p.despro LIKE @Like ESCAPE '^' OR p.refpro LIKE @Like ESCAPE '^' OR p.barpro LIKE @Like ESCAPE '^')
                AND (@Stock = 'all' OR (@Stock = 'positive' AND p.exipro > 0) OR (@Stock = 'zero' AND p.exipro = 0)
                    OR (@Stock = 'negative' AND p.exipro < 0) OR (@Stock = 'nonPositive' AND p.exipro <= 0)
                    OR (@Stock = 'nonZero' AND p.exipro <> 0))
                {(belowMinimum ? "AND p.minpro > 0 AND p.exipro < p.minpro" : withMinimum ? "AND p.minpro > 0" : string.Empty)}
            ORDER BY p.despro, p.codpro
            OPTION (RECOMPILE);
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventoryProductRow>(Command(sql, Parameters(filter, limit), cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<InventoryProductRow>> GetProductListAsync(int listId, int limit, CancellationToken cancellationToken = default)
    {
        var sql = $"""
            SELECT TOP (@Limit) {ProductColumns}, CAST(0 AS decimal(18, 4)) AS SoldQuantity
            FROM Duke_Comun.dbo.invdbfdetlistasproductos l
            INNER JOIN Duke_Comun.dbo.InvdbfProductos p ON p.codpro = l.codpro
            {ProductJoins}
            WHERE l.numreg = @ListId
            ORDER BY l.orden, p.despro;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventoryProductRow>(Command(sql, new { ListId = listId, Limit = limit }, cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<InventoryLabel>> GetPurchaseLabelsAsync(string purchaseNumber, int limit,
        CancellationToken cancellationToken = default)
    {
        // Una etiqueta por unidad comprada (cancom redondeado hacia arriba). Acepta el número completo o sólo los dígitos.
        const string sql = """
            SELECT TOP (@Limit) CAST(p.codpro AS int) AS ProductId, RTRIM(ISNULL(p.despro, '')) AS Description,
                RTRIM(ISNULL(p.refpro, '')) AS Reference,
                RTRIM(CASE WHEN RTRIM(ISNULL(p.barpro, '')) = '' THEN CONVERT(varchar(20), p.codpro) ELSE p.barpro END) AS Barcode,
                CAST(ISNULL(p.precon, 0) AS decimal(18, 4)) AS CashPrice, CAST(ISNULL(p.precre, 0) AS decimal(18, 4)) AS CreditPrice,
                RTRIM(ISNULL(u.desuni, '')) AS Unit, CAST(CEILING(SUM(dc.cancom)) AS int) AS Copies
            FROM dbo.invdbfcompras c
            INNER JOIN dbo.invdbfdetcompras dc ON dc.numfac = c.numfac
            INNER JOIN Duke_Comun.dbo.InvdbfProductos p ON p.codpro = dc.codpro
            LEFT JOIN Duke_Comun.dbo.invdbfunidades u ON u.coduni = p.coduni
            WHERE c.nulo = 0 AND (c.numfac = @Number OR c.numfac = (SELECT TOP (1) RTRIM(Letra) FROM dbo.Invdbfsecuencias WHERE numero = 6)
                + RIGHT('000000000' + @Number, 9))
            GROUP BY p.codpro, p.despro, p.refpro, p.barpro, p.precon, p.precre, u.desuni
            HAVING SUM(dc.cancom) > 0
            ORDER BY MIN(dc.numord), p.despro;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventoryLabel>(Command(sql, new { Number = purchaseNumber, Limit = limit }, cancellationToken))).ToArray();
    }

    private const string SalesWhere = """
        v.fecfac >= @From AND v.fecfac < @Until
            AND (@CustomerId IS NULL OR v.codcli = @CustomerId) AND (@SellerId IS NULL OR v.codven = @SellerId)
            AND (@RouteId IS NULL OR v.codrut = @RouteId) AND (@WarehouseId IS NULL OR v.codalm = @WarehouseId)
            AND (@SaleType = 'all' OR (@SaleType = 'cash' AND v.tipfac = 0) OR (@SaleType = 'credit' AND v.tipfac = 1))
            AND (@Status = 'all' OR (@Status = 'active' AND v.nulo = 0) OR (@Status = 'cancelled' AND v.nulo <> 0))
        """;

    public async Task<IReadOnlyList<InventorySaleRow>> GetSalesAsync(InventoryReportFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var sql = $"""
            SELECT TOP (@Limit) RTRIM(v.numfac) AS Number, v.fecfac AS Date, RTRIM(ISNULL(v.reffac, '')) AS Reference,
                RTRIM(ISNULL(v.ncffac, '')) AS Ncf, CAST(v.codcli AS int) AS CustomerId,
                RTRIM(COALESCE(NULLIF(RTRIM(v.nomcli), ''), c.nomcli, '')) AS CustomerName, RTRIM(ISNULL(c.dircli, '')) AS CustomerAddress,
                RTRIM(ISNULL(c.telcli, '')) AS CustomerPhone, RTRIM(ISNULL(c.refcli, '')) AS CustomerReference,
                CAST(ISNULL(v.codven, 0) AS int) AS SellerId, RTRIM(ISNULL(e.nomemp, '')) AS SellerName,
                CAST(ISNULL(r.CodRut, 0) AS int) AS RouteId, RTRIM(ISNULL(r.desrut, '')) AS RouteName,
                RTRIM(ISNULL(re.nomemp, '')) AS RouteSeller, CAST(ISNULL(v.tipfac, 0) AS int) AS SaleType,
                RTRIM(ISNULL(mo.abrmon, '')) AS CurrencyAbbreviation,
                CAST(ISNULL(v.subtot, 0) AS decimal(18, 2)) AS Subtotal, CAST(ISNULL(v.totdes, 0) AS decimal(18, 2)) AS Discount,
                CAST(ISNULL(v.totgra, 0) AS decimal(18, 2)) AS Taxed, CAST(ISNULL(v.totgraesp, 0) AS decimal(18, 2)) AS TaxedSpecial,
                CAST(ISNULL(v.totexe, 0) AS decimal(18, 2)) AS Exempt, CAST(ISNULL(v.totitb, 0) AS decimal(18, 2)) AS Itbis,
                CAST(ISNULL(v.totfle, 0) AS decimal(18, 2)) AS Freight, CAST(ISNULL(v.totfac, 0) AS decimal(18, 2)) AS Total,
                CAST(ISNULL(v.totcos, 0) AS decimal(18, 2)) AS Cost, CAST(ISNULL(v.totefe, 0) AS decimal(18, 2)) AS Cash,
                CAST(ISNULL(v.totche, 0) AS decimal(18, 2)) AS [Check], CAST(ISNULL(v.tottar, 0) AS decimal(18, 2)) AS Card,
                CAST(ISNULL(v.tottra, 0) AS decimal(18, 2)) AS Transfer, CAST(ISNULL(v.totvou, 0) AS decimal(18, 2)) AS Voucher,
                CAST(ISNULL(v.nulo, 0) AS int) AS RawStatus
            FROM dbo.invdbfventas v
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = v.codcli
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = v.codven
            LEFT JOIN Duke_Comun.dbo.cxcdbfrutas r ON r.CodRut = COALESCE(NULLIF(v.codrut, 0), c.codrut)
            LEFT JOIN dbo.nomdbfempleados re ON re.CodEmp = r.codven
            LEFT JOIN dbo.invdbfmonedas mo ON mo.codmon = v.moneda
            WHERE {SalesWhere}
            ORDER BY v.fecfac, v.numfac
            OPTION (RECOMPILE);
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventorySaleRow>(Command(sql, Parameters(filter, limit), cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<InventorySalesAggregateRow>> GetSalesAggregatesAsync(InventoryReportFilter filter,
        InventorySalesAggregation aggregation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        const string sums = """
            COUNT(*) AS [Count], CAST(SUM(ISNULL(v.totgra, 0)) AS decimal(18, 2)) AS Taxed,
            CAST(SUM(ISNULL(v.totexe, 0)) AS decimal(18, 2)) AS Exempt, CAST(SUM(ISNULL(v.totfle, 0)) AS decimal(18, 2)) AS Freight,
            CAST(SUM(ISNULL(v.totitb, 0)) AS decimal(18, 2)) AS Itbis, CAST(SUM(ISNULL(v.totfac, 0)) AS decimal(18, 2)) AS Total,
            CAST(SUM(CASE WHEN v.tipfac = 0 THEN ISNULL(v.totfac, 0) ELSE 0 END) AS decimal(18, 2)) AS CashSales,
            CAST(SUM(CASE WHEN v.tipfac <> 0 THEN ISNULL(v.totfac, 0) ELSE 0 END) AS decimal(18, 2)) AS CreditSales,
            CAST(SUM(ISNULL(v.totefe, 0)) AS decimal(18, 2)) AS Cash, CAST(SUM(ISNULL(v.totche, 0)) AS decimal(18, 2)) AS [Check],
            CAST(SUM(ISNULL(v.tottar, 0)) AS decimal(18, 2)) AS Card, CAST(SUM(ISNULL(v.tottra, 0)) AS decimal(18, 2)) AS Transfer,
            CAST(SUM(ISNULL(v.totvou, 0)) AS decimal(18, 2)) AS Voucher
            """;
        var sql = aggregation switch
        {
            InventorySalesAggregation.Day => $"""
                SELECT CONVERT(varchar(10), CAST(v.fecfac AS date), 23) AS [Key], '' AS Description,
                    CAST(CAST(v.fecfac AS date) AS datetime) AS Date, {sums}
                FROM dbo.invdbfventas v WHERE {SalesWhere}
                GROUP BY CAST(v.fecfac AS date) ORDER BY CAST(v.fecfac AS date) OPTION (RECOMPILE);
                """,
            InventorySalesAggregation.NcfType => $"""
                WITH agregado AS (
                    SELECT LEFT(RTRIM(ISNULL(v.ncffac, '')), 3) AS tipo, {sums}
                    FROM dbo.invdbfventas v WHERE {SalesWhere}
                    GROUP BY LEFT(RTRIM(ISNULL(v.ncffac, '')), 3))
                SELECT a.tipo AS [Key], COALESCE(g.descripcion, e.descripcion, CASE WHEN a.tipo = '' THEN 'SIN NCF' ELSE a.tipo END) AS Description,
                    CAST(NULL AS datetime) AS Date, a.[Count], a.Taxed, a.Exempt, a.Freight, a.Itbis, a.Total, a.CashSales, a.CreditSales,
                    a.Cash, a.[Check], a.Card, a.Transfer, a.Voucher
                FROM agregado a
                OUTER APPLY (SELECT TOP (1) RTRIM(x.descripcion) AS descripcion FROM dbo.gendbfncf x
                    WHERE RTRIM(x.serie) = LEFT(a.tipo, 1) AND RTRIM(x.tipo_ncf) = SUBSTRING(a.tipo, 2, 2)) g
                OUTER APPLY (SELECT TOP (1) RTRIM(y.descripcion) AS descripcion FROM dbo.ncfdbfencf_tipos y
                    WHERE RTRIM(y.serie) = LEFT(a.tipo, 1) AND CONVERT(varchar(3), y.tipo_NCF) = SUBSTRING(a.tipo, 2, 2)) e
                ORDER BY a.tipo OPTION (RECOMPILE);
                """,
            _ => $"""
                SELECT {(aggregation == InventorySalesAggregation.Month
                    ? "CONVERT(varchar(7), MIN(v.fecfac), 126)"
                    : "RIGHT(CONVERT(varchar(10), MIN(v.fecfac), 103), 7)")} AS [Key], '' AS Description,
                    CONVERT(datetime, CONVERT(varchar(6), MIN(v.fecfac), 112) + '01', 112) AS Date, {sums}
                FROM dbo.invdbfventas v WHERE {SalesWhere}
                GROUP BY YEAR(v.fecfac), MONTH(v.fecfac) ORDER BY YEAR(v.fecfac), MONTH(v.fecfac) OPTION (RECOMPILE);
                """,
        };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventorySalesAggregateRow>(Command(sql, Parameters(filter, 0), cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<InventoryLineRow>> GetLinesAsync(InventoryLineKind kind, InventoryReportFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        const string productFilter = """
            AND (@ProductId IS NULL OR det.codpro = @ProductId) AND (@DepartmentId IS NULL OR p.coddep = @DepartmentId)
            AND (@BrandId IS NULL OR p.codmar = @BrandId)
            """;
        const string productJoins = """
            LEFT JOIN Duke_Comun.dbo.InvdbfProductos p ON p.codpro = det.codpro
            LEFT JOIN Duke_Comun.dbo.invdbfunidades u ON u.coduni = det.coduni
            """;
        var sales = $"""
            SELECT RTRIM(v.numfac) AS Number, v.fecfac AS Date, RTRIM(ISNULL(v.reffac, '')) AS Reference, CAST(v.codcli AS int) AS PartyId,
                RTRIM(ISNULL(v.nomcli, '')) AS PartyName, '' AS PartyRnc, '' AS Comment, CAST(det.codpro AS int) AS ProductId,
                RTRIM(COALESCE(p.despro, det.despro, '')) AS ProductName, RTRIM(ISNULL(p.refpro, '')) AS ProductReference,
                RTRIM(ISNULL(u.desuni, '')) AS Unit, CAST(ISNULL(det.canven, 0) AS decimal(18, 4)) AS Quantity,
                CAST(ISNULL(det.preven, 0) AS decimal(18, 4)) AS Price, CAST(ISNULL(det.mondes, 0) AS decimal(18, 4)) AS Discount,
                CAST(ISNULL(det.pordes, 0) AS decimal(18, 4)) AS DiscountPercent, CAST(ISNULL(det.monimp, 0) AS decimal(18, 4)) AS Amount,
                CAST(ISNULL(det.moncos, 0) AS decimal(18, 4)) AS Cost, CAST(0 AS bit) AS IsReturn,
                CAST(0 AS decimal(18, 2)) AS HeaderDiscount, CAST(0 AS decimal(18, 2)) AS HeaderItbis, CAST(0 AS decimal(18, 2)) AS HeaderTotal,
                CAST(ISNULL(v.nulo, 0) AS int) AS RawStatus
            FROM dbo.invdbfventas v
            INNER JOIN dbo.invdbfdetventas det ON det.numfac = v.numfac
            {productJoins}
            WHERE {SalesWhere} {productFilter}
            """;
        var sql = kind switch
        {
            InventoryLineKind.Sales => $"SELECT TOP (@Limit) * FROM ({sales}) lineas OPTION (RECOMPILE);",
            InventoryLineKind.SalesWithReturns => $"""
                SELECT TOP (@Limit) * FROM ({sales}
                UNION ALL
                SELECT RTRIM(r.numdev), r.fecdev, RTRIM(ISNULL(r.refdev, '')), CAST(r.codcli AS int), RTRIM(ISNULL(r.nomcli, '')), '', '',
                    CAST(det.codpro AS int), RTRIM(COALESCE(p.despro, det.despro, '')), RTRIM(ISNULL(p.refpro, '')), RTRIM(ISNULL(u.desuni, '')),
                    CAST(-ISNULL(det.candev, 0) AS decimal(18, 4)), CAST(ISNULL(det.predev, 0) AS decimal(18, 4)),
                    CAST(ISNULL(det.mondes, 0) AS decimal(18, 4)), CAST(0 AS decimal(18, 4)), CAST(ISNULL(det.monimp, 0) AS decimal(18, 4)),
                    CAST(ISNULL(det.moncos, 0) AS decimal(18, 4)), CAST(1 AS bit), CAST(0 AS decimal(18, 2)), CAST(0 AS decimal(18, 2)),
                    CAST(0 AS decimal(18, 2)), CAST(ISNULL(r.nulo, 0) AS int)
                FROM dbo.invdbfdevventas r
                INNER JOIN dbo.invdbfdetdevventas det ON det.numdev = r.numdev
                {productJoins}
                WHERE r.fecdev >= @From AND r.fecdev < @Until AND (@CustomerId IS NULL OR r.codcli = @CustomerId)
                    AND (@SellerId IS NULL OR r.codven = @SellerId) AND (@WarehouseId IS NULL OR r.codalm = @WarehouseId)
                    AND {StatusClause("r")} {productFilter}) lineas
                OPTION (RECOMPILE);
                """,
            InventoryLineKind.Purchases => $"""
                SELECT TOP (@Limit) RTRIM(c.numfac) AS Number, c.fecfac AS Date, RTRIM(ISNULL(c.reffac, '')) AS Reference,
                    CAST(c.codsup AS int) AS PartyId, RTRIM(ISNULL(s.nomsup, '')) AS PartyName, RTRIM(ISNULL(s.rncsup, '')) AS PartyRnc,
                    RTRIM(ISNULL(c.comfac, '')) AS Comment, CAST(det.codpro AS int) AS ProductId, RTRIM(ISNULL(p.despro, '')) AS ProductName,
                    RTRIM(ISNULL(p.refpro, '')) AS ProductReference, RTRIM(ISNULL(u.desuni, '')) AS Unit,
                    CAST(ISNULL(det.cancom, 0) AS decimal(18, 4)) AS Quantity, CAST(ISNULL(det.precom, 0) AS decimal(18, 4)) AS Price,
                    CAST(ISNULL(det.mondes, 0) AS decimal(18, 4)) AS Discount, CAST(ISNULL(det.pordes, 0) AS decimal(18, 4)) AS DiscountPercent,
                    CAST(ISNULL(det.monimp, 0) AS decimal(18, 4)) AS Amount, CAST(ISNULL(det.moncos, 0) AS decimal(18, 4)) AS Cost,
                    CAST(0 AS bit) AS IsReturn, CAST(ISNULL(c.totdes, 0) AS decimal(18, 2)) AS HeaderDiscount,
                    CAST(ISNULL(c.totitb, 0) AS decimal(18, 2)) AS HeaderItbis, CAST(ISNULL(c.totfac, 0) AS decimal(18, 2)) AS HeaderTotal,
                    CAST(ISNULL(c.nulo, 0) AS int) AS RawStatus
                FROM dbo.invdbfcompras c
                INNER JOIN dbo.invdbfdetcompras det ON det.numfac = c.numfac
                LEFT JOIN dbo.cxpdbfsuplidor s ON s.codsup = c.codsup
                {productJoins}
                WHERE c.fecfac >= @From AND c.fecfac < @Until AND (@SupplierId IS NULL OR c.codsup = @SupplierId)
                    AND (@WarehouseId IS NULL OR c.codalm = @WarehouseId) AND {StatusClause("c")}
                    {productFilter}
                OPTION (RECOMPILE);
                """,
            _ => $"""
                SELECT TOP (@Limit) RTRIM(o.numord) AS Number, o.fecord AS Date, RTRIM(ISNULL(o.reford, '')) AS Reference,
                    CAST(o.codsup AS int) AS PartyId, RTRIM(ISNULL(s.nomsup, '')) AS PartyName, RTRIM(ISNULL(s.rncsup, '')) AS PartyRnc,
                    RTRIM(ISNULL(o.comord, '')) AS Comment, CAST(det.codpro AS int) AS ProductId,
                    RTRIM(COALESCE(p.despro, det.despro, '')) AS ProductName, RTRIM(ISNULL(p.refpro, '')) AS ProductReference,
                    RTRIM(ISNULL(u.desuni, '')) AS Unit, CAST(ISNULL(det.canord, 0) AS decimal(18, 4)) AS Quantity,
                    CAST(ISNULL(det.preord, 0) AS decimal(18, 4)) AS Price, CAST(ISNULL(det.mondes, 0) AS decimal(18, 4)) AS Discount,
                    CAST(ISNULL(det.pordes, 0) AS decimal(18, 4)) AS DiscountPercent, CAST(ISNULL(det.monimp, 0) AS decimal(18, 4)) AS Amount,
                    CAST(ISNULL(det.moncos, 0) AS decimal(18, 4)) AS Cost, CAST(0 AS bit) AS IsReturn,
                    CAST(ISNULL(o.totdes, 0) AS decimal(18, 2)) AS HeaderDiscount, CAST(ISNULL(o.totitb, 0) AS decimal(18, 2)) AS HeaderItbis,
                    CAST(ISNULL(o.totord, 0) AS decimal(18, 2)) AS HeaderTotal, CAST(ISNULL(o.nulo, 0) AS int) AS RawStatus
                FROM dbo.invdbfordenes o
                INNER JOIN dbo.invdbfdetordenes det ON det.numord = o.numord
                LEFT JOIN dbo.cxpdbfsuplidor s ON s.codsup = o.codsup
                {productJoins}
                WHERE o.fecord >= @From AND o.fecord < @Until AND (@SupplierId IS NULL OR o.codsup = @SupplierId)
                    AND {StatusClause("o")} {productFilter}
                ORDER BY o.fecord, o.numord, det.orden
                OPTION (RECOMPILE);
                """,
        };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventoryLineRow>(Command(sql, Parameters(filter, limit), cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<InventoryProductSalesRow>> GetProductSalesAsync(InventoryReportFilter filter, bool zeroStockOnly,
        string orderBy, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var order = orderBy switch
        {
            "quantity" => "SUM(det.canven) DESC, MAX(p.despro)",
            "amount" => "SUM(det.canven * det.preven) DESC, MAX(p.despro)",
            "frequency" => "COUNT(DISTINCT det.numfac) DESC, MAX(p.despro)",
            _ => "MAX(COALESCE(p.despro, det.despro)), det.codpro"
        };
        // Sólo ventas activas: los anulados no forman parte de rankings ni resúmenes.
        var sql = $"""
            SELECT TOP (@Limit) CAST(det.codpro AS int) AS ProductId, RTRIM(MAX(COALESCE(p.despro, det.despro, ''))) AS Description,
                RTRIM(MAX(ISNULL(p.refpro, ''))) AS Reference, RTRIM(MAX(ISNULL(u.desuni, ''))) AS Unit,
                CAST(MAX(ISNULL(p.exipro, 0)) AS decimal(18, 4)) AS Stock, CAST(SUM(ISNULL(det.canven, 0)) AS decimal(18, 4)) AS Quantity,
                CAST(SUM(ISNULL(det.canven, 0) * ISNULL(det.preven, 0)) AS decimal(18, 4)) AS Amount,
                COUNT(DISTINCT det.numfac) AS Frequency
            FROM dbo.invdbfventas v
            INNER JOIN dbo.invdbfdetventas det ON det.numfac = v.numfac
            LEFT JOIN Duke_Comun.dbo.InvdbfProductos p ON p.codpro = det.codpro
            LEFT JOIN Duke_Comun.dbo.invdbfunidades u ON u.coduni = p.coduni
            WHERE v.nulo = 0 AND v.fecfac >= @From AND v.fecfac < @Until
                AND (@CustomerId IS NULL OR v.codcli = @CustomerId) AND (@SellerId IS NULL OR v.codven = @SellerId)
                AND (@WarehouseId IS NULL OR v.codalm = @WarehouseId)
                AND (@ProductId IS NULL OR det.codpro = @ProductId) AND (@DepartmentId IS NULL OR p.coddep = @DepartmentId)
                AND (@BrandId IS NULL OR p.codmar = @BrandId)
            GROUP BY det.codpro
            HAVING {(zeroStockOnly ? "MAX(ISNULL(p.exipro, 0)) <= 0" : "1 = 1")}
            ORDER BY {order}
            OPTION (RECOMPILE);
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventoryProductSalesRow>(Command(sql, Parameters(filter, limit), cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<InventoryLastSaleRow>> GetLastSalesAsync(InventoryReportFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // Última venta activa de cada cliente (sin límite superior) y se listan los que compraron por última vez antes del corte.
        const string sql = """
            WITH ultimas AS (
                SELECT v.codcli, v.numfac, v.fecfac, v.totfac,
                    ROW_NUMBER() OVER (PARTITION BY v.codcli ORDER BY v.fecfac DESC, v.numfac DESC) AS orden
                FROM dbo.invdbfventas v WHERE v.nulo = 0)
            SELECT TOP (@Limit) CAST(c.codcli AS int) AS CustomerId, RTRIM(ISNULL(c.nomcli, '')) AS CustomerName,
                RTRIM(ISNULL(c.telcli, '')) AS Phone, RTRIM(u.numfac) AS Number, u.fecfac AS Date,
                CAST(ISNULL(u.totfac, 0) AS decimal(18, 2)) AS Total
            FROM ultimas u
            INNER JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = u.codcli
            WHERE u.orden = 1 AND u.fecfac < @Cutoff AND (@LowerBound IS NULL OR u.fecfac >= @LowerBound)
                AND (@CustomerId IS NULL OR c.codcli = @CustomerId) AND (@SellerId IS NULL OR c.codven = @SellerId)
                AND (@RouteId IS NULL OR c.codrut = @RouteId)
            ORDER BY c.nomcli, c.codcli
            OPTION (RECOMPILE);
            """;
        var parameters = Parameters(filter, limit);
        parameters.Add("Cutoff", (filter.AsOf ?? DateOnly.FromDateTime(DateTime.Today)).ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        parameters.Add("LowerBound", filter.From?.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventoryLastSaleRow>(Command(sql, parameters, cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<InventoryDocumentRow>> GetDocumentsAsync(InventoryDocumentKind kind, InventoryReportFilter filter,
        int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        static string Money(string expression) => $"CAST(ISNULL({expression}, 0) AS decimal(18, 2))";
        string Select(string alias, string number, string date, string reference, string partyId, string partyName, string seller,
            string typeCode, string typeDescription, string ncf, string modifiedNcf, string subtotal, string discount, string freight,
            string exempt, string itbis, string total) => $"""
            SELECT TOP (@Limit) RTRIM({alias}.{number}) AS Number, {alias}.{date} AS Date, RTRIM(ISNULL({reference}, '')) AS Reference,
                CAST(ISNULL({partyId}, 0) AS int) AS PartyId, RTRIM(ISNULL({partyName}, '')) AS PartyName,
                CAST(ISNULL({seller}, 0) AS int) AS SellerId, CAST(ISNULL({typeCode}, 0) AS int) AS TypeCode,
                RTRIM(ISNULL({typeDescription}, '')) AS TypeDescription, RTRIM(ISNULL({ncf}, '')) AS Ncf,
                RTRIM(ISNULL({modifiedNcf}, '')) AS ModifiedNcf, RTRIM(ISNULL(mo.abrmon, '')) AS CurrencyAbbreviation,
                {Money(subtotal)} AS Subtotal, {Money(discount)} AS Discount, {Money(freight)} AS Freight, {Money(exempt)} AS Exempt,
                {Money(itbis)} AS Itbis, {Money(total)} AS Total, CAST(ISNULL({alias}.nulo, 0) AS int) AS RawStatus
            """;
        string Range(string alias, string date) =>
            $"{alias}.{date} >= @From AND {alias}.{date} < @Until AND {StatusClause(alias)}";
        var sql = kind switch
        {
            InventoryDocumentKind.SalesReturns => $"""
                {Select("r", "numdev", "fecdev", "r.refdev", "r.codcli", "COALESCE(NULLIF(RTRIM(r.nomcli), ''), c.nomcli)", "r.codven",
                    "r.tipdev", "''", "r.ncfdev", "r.ncfmod", "r.totgra", "0", "0", "r.totexe", "r.totitb", "r.totdev")}
                FROM dbo.invdbfdevventas r
                LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = r.codcli
                LEFT JOIN dbo.invdbfmonedas mo ON mo.codmon = r.moneda
                WHERE {Range("r", "fecdev")} AND (@CustomerId IS NULL OR r.codcli = @CustomerId)
                    AND (@SellerId IS NULL OR r.codven = @SellerId) AND (@WarehouseId IS NULL OR r.codalm = @WarehouseId)
                ORDER BY r.fecdev, r.numdev
                """,
            InventoryDocumentKind.Purchases => $"""
                {Select("c", "numfac", "fecfac", "c.reffac", "c.codsup", "s.nomsup", "0", "c.tipfac", "''", "c.ncffac", "''", "c.subtot",
                    "c.totdes", "c.totfle", "c.totexe", "c.totitb", "c.totfac")}
                FROM dbo.invdbfcompras c
                LEFT JOIN dbo.cxpdbfsuplidor s ON s.codsup = c.codsup
                LEFT JOIN dbo.invdbfmonedas mo ON mo.codmon = c.moneda
                WHERE {Range("c", "fecfac")} AND (@SupplierId IS NULL OR c.codsup = @SupplierId)
                    AND (@WarehouseId IS NULL OR c.codalm = @WarehouseId)
                ORDER BY c.fecfac, c.numfac
                """,
            InventoryDocumentKind.PurchaseReturns => $"""
                {Select("r", "numdev", "fecdev", "r.refdev", "r.codsup", "s.nomsup", "0", "r.tipdev", "''", "r.ncfdev", "r.ncffac",
                    "r.totgra", "0", "0", "r.totexe", "r.totitb", "r.totdev")}
                FROM dbo.invdbfdevcompras r
                LEFT JOIN dbo.cxpdbfsuplidor s ON s.codsup = r.codsup
                LEFT JOIN dbo.invdbfmonedas mo ON mo.codmon = r.moneda
                WHERE {Range("r", "fecdev")} AND (@SupplierId IS NULL OR r.codsup = @SupplierId)
                    AND (@WarehouseId IS NULL OR r.codalm = @WarehouseId)
                ORDER BY r.fecdev, r.numdev
                """,
            InventoryDocumentKind.PurchaseOrders => $"""
                {Select("o", "numord", "fecord", "o.reford", "o.codsup", "s.nomsup", "0", "o.tipord", "''", "''", "''", "o.subtot",
                    "o.totdes", "o.totfle", "0", "o.totitb", "o.totord")}
                FROM dbo.invdbfordenes o
                LEFT JOIN dbo.cxpdbfsuplidor s ON s.codsup = o.codsup
                LEFT JOIN dbo.invdbfmonedas mo ON mo.codmon = o.moneda
                WHERE {Range("o", "fecord")} AND (@SupplierId IS NULL OR o.codsup = @SupplierId)
                ORDER BY o.fecord, o.numord
                """,
            InventoryDocumentKind.Adjustments => $"""
                {Select("a", "numaju", "fecaju", "a.refaju", "0", "a.comaju", "0", "t.funtip", "t.destip", "''", "''", "a.subtot", "0", "0",
                    "0", "a.totitb", "a.totaju")}
                FROM dbo.invdbfajustes a
                LEFT JOIN dbo.invdbftipos t ON t.codtip = a.codaju
                LEFT JOIN dbo.invdbfmonedas mo ON mo.codmon = 1
                WHERE {Range("a", "fecaju")} AND (@AdjustmentTypeId IS NULL OR a.codaju = @AdjustmentTypeId)
                    AND (@WarehouseId IS NULL OR a.codalm = @WarehouseId)
                ORDER BY a.fecaju, a.numaju
                """,
            InventoryDocumentKind.Quotes => $"""
                {Select("q", "numcot", "feccot", "q.refcot", "q.codcli", "COALESCE(NULLIF(RTRIM(q.nomcli), ''), c.nomcli)", "q.codven", "q.tipcot", "''", "''", "''", "q.subtot",
                    "q.totdes", "q.totfle", "0", "q.totitb", "q.totcot")}
                FROM dbo.invdbfcotizaciones q
                LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = q.codcli
                LEFT JOIN dbo.invdbfmonedas mo ON mo.codmon = q.moneda
                WHERE {Range("q", "feccot")} AND (@CustomerId IS NULL OR q.codcli = @CustomerId)
                    AND (@SellerId IS NULL OR q.codven = @SellerId)
                ORDER BY q.feccot, q.numcot
                """,
            _ => $"""
                {Select("pe", "numped", "fecped", "pe.refped", "pe.codcli", "COALESCE(NULLIF(RTRIM(pe.nomcli), ''), c.nomcli)", "pe.codven", "pe.tipped", "''", "''", "''",
                    "pe.subtot", "pe.totdes", "pe.totfle", "0", "pe.totitb", "pe.totped")}
                FROM dbo.invdbfpedidos pe
                LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = pe.codcli
                LEFT JOIN dbo.invdbfmonedas mo ON mo.codmon = 1
                WHERE {Range("pe", "fecped")} AND (@CustomerId IS NULL OR pe.codcli = @CustomerId)
                    AND (@SellerId IS NULL OR pe.codven = @SellerId) AND (@RouteId IS NULL OR pe.codrut = @RouteId)
                    AND (@SaleType = 'all' OR (@SaleType = 'cash' AND pe.tipped = 0) OR (@SaleType = 'credit' AND pe.tipped = 1))
                ORDER BY pe.fecped, pe.numped
                """,
        };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventoryDocumentRow>(Command(sql + " OPTION (RECOMPILE);", Parameters(filter, limit),
            cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<InventoryCashRow>> GetCashDocumentsAsync(InventoryReportFilter filter, int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        // Tipos de INVREPCUADRE001/002: 0 contado, 1 crédito, 2 recibo de ingreso (cobro CxC), 4 otro ingreso,
        // 5 cobro adelantado (secuencia 37), 8 recibo de egreso (CxP), 9 devolución de venta.
        const string sql = """
            SELECT TOP (@Limit) * FROM (
                SELECT RTRIM(v.numfac) AS Number, v.fecfac AS Date, RTRIM(ISNULL(v.nomcli, '')) AS Name, CAST(v.tipfac AS int) AS TypeCode,
                    RTRIM(ISNULL(v.notPag, '')) AS PaymentNote, 0 AS ReturnType, CAST(ISNULL(v.totfac, 0) AS decimal(18, 2)) AS Total,
                    CAST(ISNULL(v.totefe, 0) AS decimal(18, 2)) AS Cash, CAST(ISNULL(v.totche, 0) AS decimal(18, 2)) AS [Check],
                    CAST(ISNULL(v.tottar, 0) AS decimal(18, 2)) AS Card, CAST(ISNULL(v.tottra, 0) AS decimal(18, 2)) AS Transfer,
                    CAST(ISNULL(v.totvou, 0) AS decimal(18, 2)) AS Voucher, CAST(ISNULL(v.totade, 0) AS decimal(18, 2)) AS Advance,
                    CAST(ISNULL(v.nulo, 0) AS int) AS RawStatus
                FROM dbo.invdbfventas v WHERE v.fecfac >= @From AND v.fecfac < @Until
                UNION ALL
                SELECT RTRIM(cb.numcob), cb.feccob, RTRIM(ISNULL(cl.nomcli, '')), 2, RTRIM(ISNULL(cb.notPag, '')), 0,
                    CAST(ISNULL(cb.totcob, 0) AS decimal(18, 2)), CAST(ISNULL(cb.totefe, 0) AS decimal(18, 2)),
                    CAST(ISNULL(cb.totche, 0) AS decimal(18, 2)), CAST(ISNULL(cb.tottar, 0) AS decimal(18, 2)),
                    CAST(ISNULL(cb.tottra, 0) AS decimal(18, 2)), CAST(0 AS decimal(18, 2)), CAST(0 AS decimal(18, 2)), CAST(ISNULL(cb.nulo, 0) AS int)
                FROM dbo.cxcdbfcobros cb LEFT JOIN Duke_Comun.dbo.cxcdbfclientes cl ON cl.codcli = cb.codcli
                WHERE cb.feccob >= @From AND cb.feccob < @Until
                UNION ALL
                SELECT RTRIM(i.numreg), i.fecreg, RTRIM(ISNULL(i.nomcli, '')),
                    CASE WHEN EXISTS (SELECT 1 FROM dbo.Invdbfsecuencias sq WHERE sq.numero = 37 AND i.numreg LIKE RTRIM(sq.Letra) + '%') THEN 5 ELSE 4 END,
                    RTRIM(ISNULL(i.notpag, '')), 0, CAST(ISNULL(i.totreg, 0) AS decimal(18, 2)), CAST(ISNULL(i.totefe, 0) AS decimal(18, 2)),
                    CAST(ISNULL(i.totche, 0) AS decimal(18, 2)), CAST(ISNULL(i.tottar, 0) AS decimal(18, 2)),
                    CAST(ISNULL(i.tottra, 0) AS decimal(18, 2)), CAST(0 AS decimal(18, 2)), CAST(0 AS decimal(18, 2)), CAST(ISNULL(i.nulo, 0) AS int)
                FROM dbo.cxcdbfingresos i WHERE i.fecreg >= @From AND i.fecreg < @Until
                UNION ALL
                SELECT RTRIM(eg.numreg), eg.fecreg, RTRIM(ISNULL(eg.nomsup, '')), 8, '', 0, CAST(ISNULL(eg.totreg, 0) AS decimal(18, 2)),
                    CAST(ISNULL(eg.totefe, 0) AS decimal(18, 2)), CAST(ISNULL(eg.totche, 0) AS decimal(18, 2)),
                    CAST(ISNULL(eg.tottar, 0) AS decimal(18, 2)), CAST(ISNULL(eg.tottra, 0) AS decimal(18, 2)), CAST(0 AS decimal(18, 2)),
                    CAST(0 AS decimal(18, 2)), CAST(ISNULL(eg.nulo, 0) AS int)
                FROM dbo.cxpdbfegresos eg WHERE eg.fecreg >= @From AND eg.fecreg < @Until
                UNION ALL
                SELECT RTRIM(d.numdev), d.fecdev, RTRIM(ISNULL(d.nomcli, '')), 9, '', CAST(ISNULL(d.tipdev, 0) AS int),
                    CAST(ISNULL(d.totdev, 0) AS decimal(18, 2)), CAST(ISNULL(d.Totefe, 0) AS decimal(18, 2)), CAST(0 AS decimal(18, 2)),
                    CAST(0 AS decimal(18, 2)), CAST(0 AS decimal(18, 2)), CAST(ISNULL(d.Totvou, 0) AS decimal(18, 2)), CAST(0 AS decimal(18, 2)),
                    CAST(ISNULL(d.nulo, 0) AS int)
                FROM dbo.invdbfdevventas d WHERE d.fecdev >= @From AND d.fecdev < @Until
            ) cuadre
            WHERE (@Status = 'all' OR (@Status = 'active' AND cuadre.RawStatus = 0) OR (@Status = 'cancelled' AND cuadre.RawStatus <> 0))
            ORDER BY cuadre.Date, cuadre.TypeCode, cuadre.Number
            OPTION (RECOMPILE);
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<InventoryCashRow>(Command(sql, Parameters(filter, limit), cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<InventoryStockRow>> GetStockAsOfAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var parameters = new DynamicParameters();
        parameters.Add("FechaCorte", (filter.AsOf ?? DateOnly.FromDateTime(DateTime.Today)).ToDateTime(TimeOnly.MinValue), DbType.Date);
        parameters.Add("producto", filter.ProductId, DbType.Int32);
        parameters.Add("Ordenado", filter.OrderBy == "code" ? (byte)2 : (byte)1, DbType.Byte);
        parameters.Add("departamento", filter.DepartmentId, DbType.Int32);
        parameters.Add("marca", filter.BrandId, DbType.Int32);
        parameters.Add("almacen", filter.WarehouseId, DbType.Int32);
        parameters.Add("ExistenciaValor", filter.StockValue, DbType.Decimal, precision: 18, scale: 2);
        parameters.Add("operador", filter.StockOperator switch
        {
            "gt" => "Mayor",
            "lt" => "Menor",
            "ge" => "Mayor o Igual",
            "le" => "Menor o Igual",
            "eq" => "Igual",
            "ne" => "Diferente",
            _ => null
        }, DbType.AnsiString, size: 20);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<StockRecord>(new CommandDefinition("dbo.pa_inv_inventario_fecha", parameters,
            commandType: CommandType.StoredProcedure, commandTimeout: ProcedureTimeout, cancellationToken: cancellationToken))).ToArray();
        var warehouses = await WarehouseNamesAsync(connection, cancellationToken);
        return rows.Select(row => new InventoryStockRow
        {
            ProductId = row.Codpro, Description = Trim(row.Despro), Reference = Trim(row.Refpro), Unit = Trim(row.Unidad),
            WarehouseId = row.Almacen, WarehouseName = warehouses.GetValueOrDefault(row.Almacen, string.Empty),
            Quantity = row.Cantidad ?? 0, Cost = row.Costo ?? 0, TotalCost = row.Costo_Total ?? 0
        }).ToArray();
    }

    public async Task<IReadOnlyList<InventoryMovementRow>> GetMovementsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var parameters = new DynamicParameters();
        parameters.Add("producto", filter.ProductId, DbType.Int32);
        parameters.Add("fechaIni", (filter.From ?? InventoryReportFilter.MinimumDate).ToDateTime(TimeOnly.MinValue), DbType.Date);
        parameters.Add("incluirservicios", filter.IncludeServices, DbType.Boolean);
        parameters.Add("almacen", filter.WarehouseId is { } warehouse and <= byte.MaxValue ? (byte)warehouse : null, DbType.Byte);
        parameters.Add("Ordenado", (byte)1, DbType.Byte);
        parameters.Add("verCompras", filter.Purchases, DbType.Boolean);
        parameters.Add("verVentas", filter.Sales, DbType.Boolean);
        parameters.Add("verDevVentas", filter.SalesReturns, DbType.Boolean);
        parameters.Add("verDevCompras", filter.PurchaseReturns, DbType.Boolean);
        parameters.Add("verAjustesEnt", filter.AdjustmentsIn, DbType.Boolean);
        parameters.Add("verAjustesSal", filter.AdjustmentsOut, DbType.Boolean);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<MovementRecord>(new CommandDefinition("dbo.pa_inv_movimientos_inventario", parameters,
            commandType: CommandType.StoredProcedure, commandTimeout: ProcedureTimeout, cancellationToken: cancellationToken))).ToArray();
        var warehouses = await WarehouseNamesAsync(connection, cancellationToken);
        return rows.Select(row => new InventoryMovementRow
        {
            Document = Trim(row.Documento),
            Date = DateTime.TryParseExact(Trim(row.Fecha), "dd-MM-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? date : DateTime.MinValue,
            Type = Trim(row.Tipo), Name = Trim(row.Nombre), In = row.Entrada ?? 0, Out = row.Salida ?? 0, Running = row.Acumulado ?? 0,
            Price = row.Precio ?? 0, ProductId = row.Codpro, Description = Trim(row.Despro), Unit = Trim(row.Abruni),
            WarehouseId = row.Codalm, WarehouseName = warehouses.GetValueOrDefault(row.Codalm, string.Empty),
            IsOpening = string.Equals(Trim(row.Tipo), "Bal. Inicial", StringComparison.Ordinal)
        }).ToArray();
    }

    private static async Task<Dictionary<int, string>> WarehouseNamesAsync(System.Data.Common.DbConnection connection,
        CancellationToken cancellationToken)
    {
        const string sql = "SELECT CAST(codalm AS int) AS Code, RTRIM(desalm) AS Description FROM Duke_Comun.dbo.invdbfalmacenes;";
        var rows = await connection.QueryAsync<InventoryReportOption>(new CommandDefinition(sql, commandTimeout: CommandTimeout,
            cancellationToken: cancellationToken));
        return rows.GroupBy(row => row.Code).ToDictionary(group => group.Key, group => group.First().Description);
    }

    private static DynamicParameters Parameters(InventoryReportFilter filter, int limit)
    {
        var search = filter.Search?.Trim() ?? string.Empty;
        var parameters = new DynamicParameters();
        parameters.Add("Limit", limit, DbType.Int32);
        parameters.Add("From", filter.RangeStart(), DbType.DateTime);
        parameters.Add("Until", filter.RangeEnd(), DbType.DateTime);
        parameters.Add("ProductId", filter.ProductId, DbType.Int32);
        parameters.Add("DepartmentId", filter.DepartmentId, DbType.Int32);
        parameters.Add("BrandId", filter.BrandId, DbType.Int32);
        parameters.Add("SupplierId", filter.SupplierId, DbType.Int32);
        parameters.Add("CustomerId", filter.CustomerId, DbType.Int32);
        parameters.Add("SellerId", filter.SellerId, DbType.Int32);
        parameters.Add("RouteId", filter.RouteId, DbType.Int32);
        parameters.Add("WarehouseId", filter.WarehouseId, DbType.Int32);
        parameters.Add("AdjustmentTypeId", filter.AdjustmentTypeId, DbType.Int32);
        parameters.Add("Status", filter.Status, DbType.AnsiString, size: 10);
        parameters.Add("SaleType", filter.SaleType, DbType.AnsiString, size: 10);
        parameters.Add("Stock", filter.Stock, DbType.AnsiString, size: 12);
        parameters.Add("Search", search, DbType.String, size: 60);
        parameters.Add("Like", $"%{EscapeLike(search)}%", DbType.String, size: 130);
        return parameters;
    }

    private static object SearchParameters(string search)
    {
        int? code = int.TryParse(search, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed > 0 ? parsed : null;
        return new { Search = search, Like = $"%{EscapeLike(search)}%", Code = code };
    }

    private static CommandDefinition Command(string sql, object? parameters, CancellationToken cancellationToken) =>
        new(sql, parameters, commandTimeout: CommandTimeout, cancellationToken: cancellationToken);

    private static string EscapeLike(string value) => value.Replace("^", "^^", StringComparison.Ordinal)
        .Replace("%", "^%", StringComparison.Ordinal).Replace("_", "^_", StringComparison.Ordinal)
        .Replace("[", "^[", StringComparison.Ordinal);

    private static string Trim(string? value) => value?.Trim() ?? string.Empty;

    private sealed class StockRecord
    {
        public int Codpro { get; init; }
        public string? Despro { get; init; }
        public string? Refpro { get; init; }
        public string? Unidad { get; init; }
        public int Almacen { get; init; }
        public decimal? Cantidad { get; init; }
        public decimal? Costo { get; init; }
        public decimal? Costo_Total { get; init; }
    }

    private sealed class MovementRecord
    {
        public string? Documento { get; init; }
        public string? Fecha { get; init; }
        public string? Tipo { get; init; }
        public string? Nombre { get; init; }
        public decimal? Entrada { get; init; }
        public decimal? Salida { get; init; }
        public decimal? Acumulado { get; init; }
        public decimal? Precio { get; init; }
        public int Codpro { get; init; }
        public string? Despro { get; init; }
        public string? Abruni { get; init; }
        public int Codalm { get; init; }
    }
}
