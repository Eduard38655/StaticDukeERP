using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DukeERP.Application.Modules.InventoryReports;
using DukeERP.Application.Modules.Users;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class InventoryReportsTests
{
    private static readonly InventoryReportFilter September = new() { From = new(2026, 9, 1), To = new(2026, 9, 30) };

    [Fact]
    public async Task SalesListShowsCancelledInvoicesButNeverAddsThem()
    {
        var reader = new Reader();
        reader.Sales.Add(Sale("A1", total: 100m, cash: 100m));
        reader.Sales.Add(Sale("A2", total: 50m, saleType: 1));
        reader.Sales.Add(Sale("A3", total: 999m, cash: 999m, status: 1));
        var report = (await Service(reader).GetSalesAsync(September)).Value!;
        Assert.Equal(3, report.RowCount);
        Assert.Equal(2, report.ActiveCount);
        Assert.Equal(1, report.CancelledCount);
        Assert.Equal(150m, report.Totals["total"]);
        Assert.Equal(100m, report.Summary.Single(item => item.Label == "Total contado").Value);
        Assert.Equal(50m, report.Summary.Single(item => item.Label == "Total crédito").Value);
        Assert.Equal(100m, report.Summary.Single(item => item.Label == "Efectivo").Value);
        Assert.Equal(true, report.Groups.Single().Rows[2]["cancelled"]);
    }

    [Fact]
    public async Task SalesListTaxedIncludesSpecialTaxedButNcfFormatDoesNot()
    {
        var reader = new Reader();
        reader.Sales.Add(Sale("A1", total: 118m, taxed: 80m, taxedSpecial: 20m));
        var list = (await Service(reader).GetSalesAsync(September)).Value!;
        var ncf = (await Service(reader).GetSalesAsync(September with { Format = "ncf" })).Value!;
        Assert.Equal(100m, list.Totals["taxed"]);
        Assert.Equal(80m, ncf.Totals["taxed"]);
    }

    [Fact]
    public async Task SalesByCustomerGroupsAndSubtotalsEachCustomer()
    {
        var reader = new Reader();
        reader.Sales.Add(Sale("A1", customer: 2, name: "ZULEMA", total: 10m));
        reader.Sales.Add(Sale("A2", customer: 1, name: "ANA", total: 5m));
        reader.Sales.Add(Sale("A3", customer: 2, name: "ZULEMA", total: 7m));
        var report = (await Service(reader).GetSalesAsync(September with { Format = "byCustomer" })).Value!;
        Assert.Equal(["[1] ANA", "[2] ZULEMA"], report.Groups.Select(group => group.Title));
        Assert.Equal(17m, report.Groups[1].Totals["total"]);
        Assert.Equal(22m, report.Totals["total"]);
    }

    [Fact]
    public async Task ProfitMarginReplicatesTheFrxFormulaAndAvoidsDivisionByZero()
    {
        var reader = new Reader();
        reader.Sales.Add(Sale("A1", total: 150m, cost: 100m));
        reader.Sales.Add(Sale("A2", total: 10m, cost: 0m));
        var report = (await Service(reader).GetSalesAsync(September with { Format = "profit" })).Value!;
        var rows = report.Groups.Single().Rows;
        Assert.Equal(50m, rows[0]["margin"]);
        Assert.Equal(0m, rows[1]["margin"]);
        Assert.Equal(60m, report.Summary.Single(item => item.Label == "Margen promedio").Value);
    }

    [Theory]
    [InlineData("list", 366, true)]
    [InlineData("list", 367, false)]
    [InlineData("byMonth", 1830, true)]
    [InlineData("byMonth", 1831, false)]
    public async Task SalesRangeIsLimitedBeforeReachingSql(string format, int days, bool valid)
    {
        var reader = new Reader();
        var from = new DateOnly(2020, 1, 1);
        var result = await Service(reader).GetSalesAsync(new InventoryReportFilter { Format = format, From = from, To = from.AddDays(days - 1) });
        Assert.Equal(valid, result.IsSuccess);
        Assert.Equal(valid ? 1 : 0, reader.Calls);
        if (!valid) Assert.Equal("InventoryReports.InvalidFilter", result.Error.Code);
    }

    [Fact]
    public async Task ReportsLargerThanTheLimitAreRejected()
    {
        var reader = new Reader();
        for (var index = 0; index <= InventoryReportService.MaximumRows; index++) reader.Sales.Add(Sale($"A{index}"));
        var result = await Service(reader).GetSalesAsync(September);
        Assert.False(result.IsSuccess);
        Assert.Equal("InventoryReports.ReportTooLarge", result.Error.Code);
        Assert.Equal(InventoryReportService.MaximumRows + 1, reader.LastLimit);
    }

    [Fact]
    public async Task ProductFormatsGroupAndTotalLikeTheirFrx()
    {
        var reader = new Reader();
        reader.Products.Add(Product(2, "TORNILLO", department: (2, "FERRETERIA"), stock: 10m, cost: 3m));
        reader.Products.Add(Product(1, "ACEITE", department: (1, "LUBRICANTES"), stock: 4m, cost: 5m, supplier: (7, "SUPLIDOR A")));
        reader.Products.Add(Product(3, "FILTRO", department: (1, "LUBRICANTES"), stock: 2m, cost: 1m, status: 1));
        var service = Service(reader);
        var byDepartment = (await service.GetProductsAsync(new() { Format = "byDepartment" })).Value!;
        Assert.Equal(["FERRETERIA", "LUBRICANTES"], byDepartment.Groups.Select(group => group.Title));
        Assert.Equal(["ACEITE", "FILTRO"], byDepartment.Groups[1].Rows.Select(row => row["description"]));
        var cost = (await service.GetProductsAsync(new() { Format = "cost" })).Value!;
        Assert.Equal(50m, cost.Totals["amount"]);
        var bySupplier = (await service.GetProductsAsync(new() { Format = "bySupplier", OrderBy = "code" })).Value!;
        Assert.Equal(["7 [ SUPLIDOR A ]", "NO COMPRA"], bySupplier.Groups.Select(group => group.Title));
        Assert.False((await service.GetProductsAsync(new() { Format = "stockVsSold" })).IsSuccess);
        Assert.False((await service.GetProductsAsync(new() { Format = "listCost" })).IsSuccess);
    }

    [Fact]
    public async Task DailyCashSummaryFollowsBothCuadreFormats()
    {
        var reader = new Reader();
        reader.Cash.Add(Cash("A1", 0, total: 100m, cash: 60m, card: 30m, transfer: 10m));
        reader.Cash.Add(Cash("B1", 1, total: 40m));
        reader.Cash.Add(Cash("D1", 2, total: 25m, cash: 25m));
        reader.Cash.Add(Cash("L1", 8, total: 15m, cash: 15m));
        reader.Cash.Add(Cash("C1", 9, total: 12m, cash: 12m, returnType: 2));
        reader.Cash.Add(Cash("C2", 9, total: 9m, returnType: 1));
        reader.Cash.Add(Cash("A9", 0, total: 500m, cash: 500m, status: 1));
        var service = Service(reader);
        var daily = (await service.GetDailyCashAsync(September with { Format = "daily" })).Value!;
        decimal Item(InventoryReport report, string label) => report.Summary.Single(item => item.Label == label).Value;
        Assert.Equal(100m, Item(daily, "Venta de contado"));
        Assert.Equal(40m, Item(daily, "Venta a crédito"));
        Assert.Equal(25m, Item(daily, "Recibos de ingresos"));
        Assert.Equal(9m, Item(daily, "Dev. y/o crédito"));
        Assert.Equal(85m, Item(daily, "Efectivo"));
        Assert.Equal(125m, Item(daily, "Sub total"));
        Assert.Equal(12m, Item(daily, "Dev. efectivo"));
        Assert.Equal(27m, Item(daily, "Total egresos"));
        Assert.Equal(98m, Item(daily, "Total RD$"));
        var general = (await service.GetDailyCashAsync(September with { Format = "general" })).Value!;
        // INVREPCUADRE002 no suma transferencias en el subtotal.
        Assert.Equal(115m, Item(general, "Sub total"));
        Assert.Equal(88m, Item(general, "Total RD$"));
        Assert.Equal("Recibo egreso", daily.Groups.Single().Rows[3]["type"]);
    }

    [Fact]
    public async Task MovementsRequireAProductAndDropRowsAfterTheEndDate()
    {
        var reader = new Reader();
        reader.Movements.Add(Movement("BI00000001", new(2026, 8, 31), "Bal. Inicial", 10m, 4m, 6m, opening: true));
        reader.Movements.Add(Movement("G1", new(2026, 9, 5), "Compra", 5m, 0m, 11m));
        reader.Movements.Add(Movement("A1", new(2026, 9, 20), "Venta", 0m, 3m, 8m));
        reader.Movements.Add(Movement("A2", new(2026, 10, 2), "Venta", 0m, 1m, 7m));
        var service = Service(reader);
        Assert.False((await service.GetMovementsAsync(September)).IsSuccess);
        Assert.Equal(0, reader.Calls);
        var report = (await service.GetMovementsAsync(September with { ProductId = 5, Format = "detailed" })).Value!;
        var group = report.Groups.Single();
        Assert.Equal(3, group.Rows.Count);
        Assert.Equal(5m, group.Totals["in"]);
        Assert.Equal(3m, group.Totals["out"]);
        Assert.Equal(6m, group.Summary.Single(item => item.Label == "Balance anterior").Value);
        Assert.Equal(8m, group.Summary.Single(item => item.Label == "Existencia final").Value);
    }

    [Fact]
    public async Task StockAsOfTotalFormatAddsWarehousesPerProduct()
    {
        var reader = new Reader();
        reader.Stock.Add(new() { ProductId = 1, Description = "ACEITE", WarehouseId = 1, WarehouseName = "GENERAL", Quantity = 4m, Cost = 10m });
        reader.Stock.Add(new() { ProductId = 1, Description = "ACEITE", WarehouseId = 2, WarehouseName = "OTRO", Quantity = 6m, Cost = 20m });
        var service = Service(reader);
        Assert.False((await service.GetStockAsOfAsync(new())).IsSuccess);
        var total = (await service.GetStockAsOfAsync(new() { AsOf = new(2026, 9, 30) })).Value!;
        var row = total.Groups.Single().Rows.Single();
        Assert.Equal(10m, row["quantity"]);
        Assert.Equal(160m, row["amount"]);
        Assert.Equal(16m, row["cost"]);
        var byWarehouse = (await service.GetStockAsOfAsync(new() { AsOf = new(2026, 9, 30), Format = "byWarehouse" })).Value!;
        Assert.Equal(2, byWarehouse.Groups.Count);
        Assert.Equal(160m, byWarehouse.Totals["amount"]);
    }

    [Fact]
    public async Task PurchaseOrderDetailFooterUsesTheOrderTotals()
    {
        var reader = new Reader();
        reader.Lines.Add(new() { Number = "F1", Date = new(2026, 9, 2), PartyName = "SUPLIDOR", ProductId = 1, ProductName = "A", Quantity = 2m, Price = 50m, HeaderDiscount = 5m, HeaderItbis = 16.2m, HeaderTotal = 111.2m });
        reader.Lines.Add(new() { Number = "F1", Date = new(2026, 9, 2), PartyName = "SUPLIDOR", ProductId = 2, ProductName = "B", Quantity = 1m, Price = 0m, HeaderDiscount = 5m, HeaderItbis = 16.2m, HeaderTotal = 111.2m });
        var report = (await Service(reader).GetPurchaseOrdersAsync(September with { Format = "detail" })).Value!;
        var group = report.Groups.Single();
        Assert.StartsWith("Orden F1", group.Title, StringComparison.Ordinal);
        Assert.Equal([100m, 5m, 16.2m, 111.2m], group.Summary.Select(item => item.Value));
    }

    [Fact]
    public async Task LabelsNeedAFilterAndRespectTheBatchLimit()
    {
        var reader = new Reader();
        reader.Products.Add(Product(1, "ACEITE", barcode: ""));
        var service = Service(reader);
        Assert.False((await service.GetLabelsAsync(new())).IsSuccess);
        var labels = (await service.GetLabelsAsync(new() { DepartmentId = 1, Copies = 3 })).Value!;
        Assert.Equal("1", labels.Labels.Single().Barcode);
        Assert.Equal(3, labels.TotalCopies);
        Assert.False((await service.GetLabelsAsync(new() { DepartmentId = 1, Copies = 501 })).IsSuccess);
    }

    [Theory]
    [InlineData("products", 19)]
    [InlineData("labels?departmentId=1", 20)]
    [InlineData("sales?from=2026-09-01&to=2026-09-30", 21)]
    [InlineData("sales-detail?from=2026-09-01&to=2026-09-30", 22)]
    [InlineData("sales-returns?from=2026-09-01&to=2026-09-30", 23)]
    [InlineData("daily-cash?from=2026-09-01&to=2026-09-30", 24)]
    [InlineData("purchases?from=2026-09-01&to=2026-09-30", 25)]
    [InlineData("purchase-detail?from=2026-09-01&to=2026-09-30", 26)]
    [InlineData("purchase-returns?from=2026-09-01&to=2026-09-30", 27)]
    [InlineData("purchase-orders?from=2026-09-01&to=2026-09-30", 28)]
    [InlineData("stock-as-of?asOf=2026-09-30", 29)]
    [InlineData("movements?productId=1&from=2026-09-01&to=2026-09-30", 29)]
    [InlineData("movements?productId=1&from=2026-09-01&to=2026-09-30", 19)]
    [InlineData("adjustments?from=2026-09-01&to=2026-09-30", 30)]
    [InlineData("quotes?from=2026-09-01&to=2026-09-30", 31)]
    [InlineData("sales-orders?from=2026-09-01&to=2026-09-30", 33)]
    [InlineData("catalogs", 24)]
    [InlineData("products/search?search=ace", 33)]
    [InlineData("customers/search?search=ana", 21)]
    public async Task ReportsRequireTheirLegacyConsultPermissionAndNeverOpenSql(string path, int code)
    {
        var reader = new Reader(); using var factory = Factory(reader); using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/inventory/reports/" + path)).StatusCode);
        factory.Repository.Permissions = [new AccessGrant(12345, "Otro", true, true, true, true, true)];
        await CancellationApiTestFactory.LoginAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/inventory/reports/" + path)).StatusCode);
        Assert.Equal(0, reader.Calls);
        factory.Repository.Permissions = [new AccessGrant(code, "Inventario", true, false, false, false, false)];
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/inventory/reports/" + path)).StatusCode);
        Assert.True(reader.Calls > 0); Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData("products", 21)]
    [InlineData("labels?departmentId=1", 19)]
    [InlineData("sales?from=2026-09-01&to=2026-09-30", 22)]
    [InlineData("daily-cash?from=2026-09-01&to=2026-09-30", 21)]
    [InlineData("stock-as-of?asOf=2026-09-30", 19)]
    [InlineData("movements?productId=1&from=2026-09-01&to=2026-09-30", 30)]
    [InlineData("sales-orders?from=2026-09-01&to=2026-09-30", 31)]
    public async Task AReportPermissionDoesNotOpenAnotherReport(string path, int code)
    {
        var reader = new Reader(); using var factory = Factory(reader); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(code, "Inventario", true, true, true, true, true)];
        await CancellationApiTestFactory.LoginAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/inventory/reports/" + path)).StatusCode);
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData("sales?from=2025-01-01&to=2026-09-30", 21)]
    [InlineData("sales?from=2026-09-01&to=2026-09-30&format=unsafe", 21)]
    [InlineData("sales?from=2026-09-01&to=2026-09-30&status=deleted", 21)]
    [InlineData("movements?from=2026-09-01&to=2026-09-30", 29)]
    [InlineData("stock-as-of?stockOperator=like", 29)]
    [InlineData("labels", 20)]
    public async Task InvalidFiltersAreProblemDetailsAndNeverReachSql(string path, int code)
    {
        var reader = new Reader(); using var factory = Factory(reader); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(code, "Inventario", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        var response = await client.GetAsync("/api/inventory/reports/" + path);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.Equal("InventoryReports.InvalidFilter", problem!.Title);
        Assert.Equal(0, reader.Calls); Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Fact]
    public async Task ReportJsonKeepsColumnKeysAndRowValues()
    {
        var reader = new Reader();
        reader.Sales.Add(Sale("A1", total: 10m, status: 1));
        using var factory = Factory(reader); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(21, "Ventas", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        using var document = JsonDocument.Parse(await client.GetStringAsync("/api/inventory/reports/sales?from=2026-09-01&to=2026-09-30"));
        var root = document.RootElement;
        Assert.Equal("landscape", root.GetProperty("orientation").GetString());
        Assert.Equal("document", root.GetProperty("columns")[0].GetProperty("key").GetString());
        var row = root.GetProperty("groups")[0].GetProperty("rows")[0];
        Assert.Equal("A1", row.GetProperty("document").GetString());
        Assert.True(row.GetProperty("cancelled").GetBoolean());
        Assert.Equal(0m, root.GetProperty("totals").GetProperty("total").GetDecimal());
    }

    private static InventoryReportService Service(Reader reader) => new(reader, TimeProvider.System);

    private static CancellationApiTestFactory Factory(Reader reader) => new(services =>
    {
        services.RemoveAll<IInventoryReportQueries>(); services.AddSingleton<IInventoryReportQueries>(reader);
    });

    private static InventorySaleRow Sale(string number, int customer = 1, string name = "CLIENTE", decimal total = 1m, decimal cash = 0m,
        int saleType = 0, int status = 0, decimal taxed = 0m, decimal taxedSpecial = 0m, decimal cost = 0m) => new()
        {
            Number = number, Date = new(2026, 9, 10), CustomerId = customer, CustomerName = name, SaleType = saleType, Total = total,
            Cash = cash, Taxed = taxed, TaxedSpecial = taxedSpecial, Cost = cost, RawStatus = status, CurrencyAbbreviation = "RD$"
        };

    private static InventoryProductRow Product(int code, string description, (int Id, string Name)? department = null,
        decimal stock = 0m, decimal cost = 0m, (int Id, string Name)? supplier = null, int status = 0, string barcode = "X") => new()
        {
            Code = code, Description = description, DepartmentId = department?.Id ?? 0, Department = department?.Name ?? "",
            Stock = stock, Cost = cost, SupplierId = supplier?.Id ?? 0, Supplier = supplier?.Name ?? "", RawStatus = status,
            Barcode = barcode
        };

    private static InventoryCashRow Cash(string number, int type, decimal total, decimal cash = 0m, decimal card = 0m,
        decimal transfer = 0m, int returnType = 0, int status = 0) => new()
        {
            Number = number, Date = new(2026, 9, 10), TypeCode = type, Total = total, Cash = cash, Card = card, Transfer = transfer,
            ReturnType = returnType, RawStatus = status
        };

    private static InventoryMovementRow Movement(string document, DateTime date, string type, decimal @in, decimal @out, decimal running,
        bool opening = false) => new()
        {
            Document = document, Date = date, Type = type, In = @in, Out = @out, Running = running, ProductId = 5, Description = "ACEITE",
            WarehouseId = 1, WarehouseName = "GENERAL", IsOpening = opening
        };

    private sealed class Reader : IInventoryReportQueries
    {
        public List<InventoryProductRow> Products { get; } = [];
        public List<InventorySaleRow> Sales { get; } = [];
        public List<InventoryLineRow> Lines { get; } = [];
        public List<InventoryCashRow> Cash { get; } = [];
        public List<InventoryStockRow> Stock { get; } = [];
        public List<InventoryMovementRow> Movements { get; } = [];
        public int Calls { get; private set; }
        public int LastLimit { get; private set; }

        private Task<IReadOnlyList<T>> Take<T>(IEnumerable<T> rows, int limit = int.MaxValue)
        {
            Calls++; LastLimit = limit;
            return Task.FromResult<IReadOnlyList<T>>(rows.Take(limit).ToArray());
        }

        public Task<InventoryReportCatalogs> GetCatalogsAsync(CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(new InventoryReportCatalogs([new(1, "GENERAL")], [], [], [], [], [], [], [])); }

        public Task<IReadOnlyList<InventoryReportProductOption>> SearchProductsAsync(string search, CancellationToken cancellationToken = default) =>
            Take(new[] { new InventoryReportProductOption(1, "ACEITE", "", "", 0) });

        public Task<IReadOnlyList<InventoryReportCustomerOption>> SearchCustomersAsync(string search, CancellationToken cancellationToken = default) =>
            Take(new[] { new InventoryReportCustomerOption(1, "ANA", "", 0) });

        public Task<IReadOnlyList<InventoryProductRow>> GetProductsAsync(InventoryReportFilter filter, bool withSales, bool belowMinimum,
            bool withMinimum, int limit, CancellationToken cancellationToken = default) => Take(Products, limit);

        public Task<IReadOnlyList<InventoryProductRow>> GetProductListAsync(int listId, int limit, CancellationToken cancellationToken = default) =>
            Take(Products, limit);

        public Task<IReadOnlyList<InventoryLabel>> GetPurchaseLabelsAsync(string purchaseNumber, int limit, CancellationToken cancellationToken = default) =>
            Take(Array.Empty<InventoryLabel>(), limit);

        public Task<IReadOnlyList<InventorySaleRow>> GetSalesAsync(InventoryReportFilter filter, int limit, CancellationToken cancellationToken = default) =>
            Take(Sales, limit);

        public Task<IReadOnlyList<InventorySalesAggregateRow>> GetSalesAggregatesAsync(InventoryReportFilter filter,
            InventorySalesAggregation aggregation, CancellationToken cancellationToken = default) => Take(Array.Empty<InventorySalesAggregateRow>());

        public Task<IReadOnlyList<InventoryLineRow>> GetLinesAsync(InventoryLineKind kind, InventoryReportFilter filter, int limit,
            CancellationToken cancellationToken = default) => Take(Lines, limit);

        public Task<IReadOnlyList<InventoryProductSalesRow>> GetProductSalesAsync(InventoryReportFilter filter, bool zeroStockOnly, string orderBy,
            int limit, CancellationToken cancellationToken = default) => Take(Array.Empty<InventoryProductSalesRow>(), limit);

        public Task<IReadOnlyList<InventoryLastSaleRow>> GetLastSalesAsync(InventoryReportFilter filter, int limit,
            CancellationToken cancellationToken = default) => Take(Array.Empty<InventoryLastSaleRow>(), limit);

        public Task<IReadOnlyList<InventoryDocumentRow>> GetDocumentsAsync(InventoryDocumentKind kind, InventoryReportFilter filter, int limit,
            CancellationToken cancellationToken = default) => Take(Array.Empty<InventoryDocumentRow>(), limit);

        public Task<IReadOnlyList<InventoryCashRow>> GetCashDocumentsAsync(InventoryReportFilter filter, int limit,
            CancellationToken cancellationToken = default) => Take(Cash, limit);

        public Task<IReadOnlyList<InventoryStockRow>> GetStockAsOfAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default) =>
            Take(Stock);

        public Task<IReadOnlyList<InventoryMovementRow>> GetMovementsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default) =>
            Take(Movements);
    }
}
