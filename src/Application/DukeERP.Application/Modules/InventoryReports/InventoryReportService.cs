using System.Globalization;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using static DukeERP.Application.Modules.InventoryReports.InventoryReportBuilder;

namespace DukeERP.Application.Modules.InventoryReports;

public interface IInventoryReports
{
    Task<Result<IReadOnlyList<InventoryReportProductOption>>> SearchProductsAsync(string? search, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<InventoryReportCustomerOption>>> SearchCustomersAsync(string? search, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetProductsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryLabelsReport>> GetLabelsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetSalesAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetSalesDetailAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetSalesReturnsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetDailyCashAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetPurchasesAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetPurchaseDetailAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetPurchaseReturnsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetPurchaseOrdersAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetStockAsOfAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetMovementsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetAdjustmentsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetQuotesAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<Result<InventoryReport>> GetSalesOrdersAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
}

/// <summary>
/// Reportes del menú legacy «Inventario → Reportes» (invrep). Columnas, grupos y totales replican los formatos
/// INVREP*.FRX; las reglas que el cliente FoxPro resolvía fuera de SQL están documentadas en
/// specs/migration/inventario-reportes-spec.md.
/// </summary>
public sealed class InventoryReportService(IInventoryReportQueries queries, TimeProvider timeProvider) : IInventoryReports
{
    public const int MaximumRows = 10000;
    public const int MaximumRangeDays = 366;
    public const int MaximumMonthlyRangeDays = 1830;
    public const int MaximumLabels = 2000;

    public static IReadOnlyList<string> ProductFormats { get; } = ["list", "byDepartment", "countSheet", "cost", "byBrand", "stockVsSold",
        "minimum", "belowMinimum", "bySupplier", "listPrices", "listCost", "saleCosts"];
    public static IReadOnlyList<string> SalesFormats { get; } = ["list", "ncf", "byCustomer", "bySeller", "profit", "byDay", "byRoute",
        "byMonth", "byNcfType", "byPaymentType", "reception"];
    public static IReadOnlyList<string> SalesDetailFormats { get; } = ["byProduct", "productSummary", "salesAndReturns",
        "salesAndReturnsSummary", "zeroStock", "topQuantity", "topAmount", "topFrequency", "lastSales"];
    public static IReadOnlyList<string> LabelFormats { get; } = ["monarch", "small", "large"];

    public async Task<Result<IReadOnlyList<InventoryReportProductOption>>> SearchProductsAsync(string? search,
        CancellationToken cancellationToken = default)
    {
        var text = search?.Trim() ?? string.Empty;
        if (text.Length > 60) return Result<IReadOnlyList<InventoryReportProductOption>>.Failure(
            InventoryReportFilter.Invalid("La búsqueda no puede superar 60 caracteres."));
        return Result<IReadOnlyList<InventoryReportProductOption>>.Success(await queries.SearchProductsAsync(text, cancellationToken));
    }

    public async Task<Result<IReadOnlyList<InventoryReportCustomerOption>>> SearchCustomersAsync(string? search,
        CancellationToken cancellationToken = default)
    {
        var text = search?.Trim() ?? string.Empty;
        if (text.Length > 60) return Result<IReadOnlyList<InventoryReportCustomerOption>>.Failure(
            InventoryReportFilter.Invalid("La búsqueda no puede superar 60 caracteres."));
        return Result<IReadOnlyList<InventoryReportCustomerOption>>.Success(await queries.SearchCustomersAsync(text, cancellationToken));
    }

    // -----------------------------------------------------------------------------------------
    // 19 Productos (INVREPPRODUCTOS001-0010, INVREPLISTAPRODUCTOS001-002, INVREPCOSTOINVENTARIOS001)
    // -----------------------------------------------------------------------------------------
    public async Task<Result<InventoryReport>> GetProductsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ProductFormats);
        if (format is null || !filter.IdsValid()) return Invalid("Revise el formato y los filtros del listado de productos.");
        if (format is "stockVsSold" or "saleCosts" && !filter.RangeValid(MaximumRangeDays)) return InvalidRange();
        if (format is "listPrices" or "listCost" && filter.ListId is null) return Invalid("Seleccione la lista de productos.");
        if (format == "saleCosts")
        {
            var sales = await queries.GetSalesAsync(filter, MaximumRows + 1, cancellationToken);
            if (sales.Count > MaximumRows) return TooLarge();
            return Ok(Build(Header(filter, "products", format, "Listado de costos por ventas", "portrait", true),
                [Text("document", "Documento"), Date("date", "Fecha"), Text("ncf", "NCF"), Text("customer", "Cliente"),
                    Amount("cost", "Costo", true)],
                sales.Select(sale => (string.Empty, Row(sale.RawStatus != 0, ("document", sale.Number), ("date", sale.Date),
                    ("ncf", sale.Ncf), ("customer", sale.CustomerName), ("cost", sale.Cost))))));
        }
        var rows = format is "listPrices" or "listCost"
            ? await queries.GetProductListAsync(filter.ListId!.Value, MaximumRows + 1, cancellationToken)
            : await queries.GetProductsAsync(filter, format == "stockVsSold", format == "belowMinimum", format == "minimum",
                MaximumRows + 1, cancellationToken);
        if (rows.Count > MaximumRows) return TooLarge();
        var ordered = filter.OrderBy == "code"
            ? rows.OrderBy(row => row.Code).ToArray()
            : rows.OrderBy(row => row.Description, StringComparer.CurrentCultureIgnoreCase).ThenBy(row => row.Code).ToArray();
        static (string, Dictionary<string, object?>) Plain(InventoryProductRow product, params (string, object?)[] values) =>
            (string.Empty, Row(product.RawStatus != 0, values));
        var header = (string title, string orientation) => Header(filter, "products", format, title, orientation,
            format == "stockVsSold");
        InventoryReport report = format switch
        {
            "list" => Build(header("Listado de productos", "portrait"),
                [Integer("code", "Código"), Text("reference", "Referencia"), Text("barcode", "Código barra"),
                    Text("description", "Descripción"), Quantity("stock", "Existencia"), Amount("cashPrice", "Precio")],
                ordered.Select(product => Plain(product, ("code", product.Code), ("reference", product.Reference),
                    ("barcode", product.Barcode), ("description", product.Description), ("stock", product.Stock),
                    ("cashPrice", product.CashPrice)))),
            "byDepartment" => Build(header("Listado de productos por departamentos", "portrait"),
                [Integer("code", "Código"), Text("description", "Descripción"), Quantity("stock", "Existencia"),
                    Amount("cashPrice", "Contado"), Amount("creditPrice", "Crédito")],
                ordered.OrderBy(product => product.Department, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(product => product.DepartmentId).Select(product => (GroupName(product.DepartmentId, product.Department),
                        Row(product.RawStatus != 0, ("code", product.Code), ("description", product.Description),
                            ("stock", product.Stock), ("cashPrice", product.CashPrice), ("creditPrice", product.CreditPrice))))),
            "countSheet" => Build(header("Toma de inventario", "portrait"),
                [Integer("code", "Código"), Text("description", "Descripción"), Text("reference", "Referencia"),
                    Quantity("stock", "Existencia"), Text("counted", "Conteo físico")],
                ordered.OrderBy(product => product.Department, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(product => product.DepartmentId).Select(product => (GroupName(product.DepartmentId, product.Department),
                        Row(product.RawStatus != 0, ("code", product.Code), ("description", product.Description),
                            ("reference", product.Reference), ("stock", product.Stock), ("counted", string.Empty))))),
            "cost" => Build(header("Costo de inventario", "portrait"),
                [Integer("code", "Código"), Text("description", "Descripción"), Text("reference", "Referencia"),
                    Quantity("stock", "Existencia"), Amount("cost", "Costo"), Amount("amount", "Importe", true)],
                ordered.Select(product => Plain(product, ("code", product.Code), ("description", product.Description),
                    ("reference", product.Reference), ("stock", product.Stock), ("cost", product.Cost),
                    ("amount", product.Stock * product.Cost)))),
            "byBrand" => Build(header("Listado de productos por marca", "portrait"),
                [Text("description", "Producto"), Text("reference", "Referencia"), Text("unit", "Medida"),
                    Quantity("stock", "Existencia")],
                ordered.OrderBy(product => product.Brand, StringComparer.CurrentCultureIgnoreCase).ThenBy(product => product.BrandId)
                    .Select(product => ($"Marca: {GroupName(product.BrandId, product.Brand)}", Row(product.RawStatus != 0,
                        ("description", product.Description), ("reference", product.Reference), ("unit", product.Unit),
                        ("stock", product.Stock))))),
            "stockVsSold" => Build(header("Existencia de productos y cantidad vendida", "portrait"),
                [Integer("code", "Código"), Text("description", "Descripción"), Text("reference", "Referencia"),
                    Quantity("stock", "Existencia"), Quantity("sold", "Cantidad vendida"), Quantity("difference", "Diferencia")],
                ordered.Select(product => Plain(product, ("code", product.Code), ("description", product.Description),
                    ("reference", product.Reference), ("stock", product.Stock), ("sold", product.SoldQuantity),
                    ("difference", Math.Abs(product.Stock - product.SoldQuantity))))),
            "minimum" or "belowMinimum" => Build(header(format == "minimum" ? "Listado de productos por existencia mínima"
                    : "Productos por debajo de la existencia mínima", "portrait"),
                [Integer("code", "Código"), Text("description", "Descripción"), Text("reference", "Referencia"),
                    Text("unit", "Unidad"), Quantity("minimum", "Mínima"), Quantity("stock", "Actual")],
                ordered.Select(product => Plain(product, ("code", product.Code), ("description", product.Description),
                    ("reference", product.Reference), ("unit", product.Unit), ("minimum", product.Minimum), ("stock", product.Stock)))),
            "bySupplier" => Build(header("Listado de productos por suplidores", "landscape"),
                [Integer("code", "Código"), Text("description", "Descripción"), Text("reference", "Código anterior"),
                    Text("brand", "Marca"), Quantity("stock", "Existencia", true), Amount("cost", "Costo", true),
                    Amount("creditPrice", "Crédito", true)],
                ordered.OrderBy(product => product.Supplier.Length == 0 ? 1 : 0)
                    .ThenBy(product => product.Supplier, StringComparer.CurrentCultureIgnoreCase).ThenBy(product => product.SupplierId)
                    .Select(product => (product.Supplier.Length == 0 ? "NO COMPRA" : $"{product.SupplierId} [ {product.Supplier} ]",
                        Row(product.RawStatus != 0, ("code", product.Code), ("description", product.Description),
                            ("reference", product.Reference), ("brand", product.Brand), ("stock", product.Stock),
                            ("cost", product.Cost), ("creditPrice", product.CreditPrice))))),
            "listPrices" => Build(header("Lista de productos", "portrait"),
                [Integer("code", "Código"), Text("description", "Descripción"), Text("reference", "Referencia"),
                    Amount("cashPrice", "Contado"), Amount("creditPrice", "Crédito"), Amount("specialPrice", "Especial")],
                rows.Select(product => Plain(product, ("code", product.Code), ("description", product.Description),
                    ("reference", product.Reference), ("cashPrice", product.CashPrice), ("creditPrice", product.CreditPrice),
                    ("specialPrice", product.SpecialPrice)))),
            _ => Build(header("Lista de productos por inventario", "portrait"),
                [Integer("code", "Código"), Text("description", "Descripción"), Text("reference", "Referencia"),
                    Quantity("stock", "Existencia"), Amount("cost", "Costo", true), Amount("amount", "Importe", true)],
                rows.Select(product => Plain(product, ("code", product.Code), ("description", product.Description),
                    ("reference", product.Reference), ("stock", product.Stock), ("cost", product.Cost),
                    ("amount", product.Stock * product.Cost)))),
        };
        return Ok(report);
    }

    // -----------------------------------------------------------------------------------------
    // 20 Etiquetas (INVREPETIQUETAS001-003: Monarch, label pequeño, label grande)
    // -----------------------------------------------------------------------------------------
    public async Task<Result<InventoryLabelsReport>> GetLabelsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var invalid = !filter.IdsValid() || (filter.Format.Length > 0 && !LabelFormats.Contains(filter.Format, StringComparer.Ordinal));
        var fromPurchase = !string.IsNullOrWhiteSpace(filter.PurchaseNumber);
        if (invalid || (!fromPurchase && filter.ProductId is null && filter.DepartmentId is null && filter.BrandId is null
                && filter.SupplierId is null && string.IsNullOrWhiteSpace(filter.Search)))
            return Result<InventoryLabelsReport>.Failure(InventoryReportFilter.Invalid(
                "Indique una compra o al menos un filtro de productos (producto, departamento, marca, suplidor o búsqueda)."));
        IReadOnlyList<InventoryLabel> labels;
        if (fromPurchase)
        {
            labels = await queries.GetPurchaseLabelsAsync(filter.PurchaseNumber!.Trim(), MaximumLabels + 1, cancellationToken);
        }
        else
        {
            var products = await queries.GetProductsAsync(filter with { Status = "active" }, false, false, false, MaximumLabels + 1,
                cancellationToken);
            labels = products.OrderBy(product => product.Description, StringComparer.CurrentCultureIgnoreCase)
                .Select(product => new InventoryLabel(product.Code, product.Description, product.Reference,
                    product.Barcode.Length > 0 ? product.Barcode : product.Code.ToString(CultureInfo.InvariantCulture),
                    product.CashPrice, product.CreditPrice, product.Unit, filter.Copies)).ToArray();
        }
        var copies = labels.Sum(label => label.Copies);
        if (labels.Count > MaximumLabels || copies > MaximumLabels)
            return Result<InventoryLabelsReport>.Failure(Error.Validation("InventoryReports.ReportTooLarge",
                $"Se pueden imprimir hasta {MaximumLabels} etiquetas por lote. Reduzca los productos o las copias."));
        return Result<InventoryLabelsReport>.Success(new(timeProvider.GetUtcNow().UtcDateTime,
            fromPurchase ? "purchase" : "products", labels, copies));
    }

    // -----------------------------------------------------------------------------------------
    // 21 Ventas (INVREPVENTAS001-011)
    // -----------------------------------------------------------------------------------------
    public async Task<Result<InventoryReport>> GetSalesAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, SalesFormats);
        if (format is null || !filter.IdsValid()) return Invalid("Revise el formato y los filtros del reporte de ventas.");
        if (!filter.RangeValid(format == "byMonth" ? MaximumMonthlyRangeDays : MaximumRangeDays))
            return InvalidRange(format == "byMonth" ? MaximumMonthlyRangeDays : MaximumRangeDays);
        if (format is "byDay" or "byMonth" or "byNcfType" or "byPaymentType")
            return Ok(await SalesAggregateAsync(filter, format, cancellationToken));
        var rows = await queries.GetSalesAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.Count > MaximumRows) return TooLarge();
        var sales = format == "ncf"
            ? rows.OrderBy(sale => sale.Ncf, StringComparer.Ordinal).ThenBy(sale => sale.Number, StringComparer.Ordinal).ToArray()
            : rows.ToArray();
        var header = (string title, string orientation) => Header(filter, "sales", format, title, orientation, true);
        var documentColumns = new[]
        {
            Text("document", "Factura"), Date("date", "Fecha"), Text("ncf", "NCF"), Text("customer", "Cliente"),
            Text("currency", "Moneda"), Amount("taxed", "Gravado", true), Amount("exempt", "Exento", true),
            Amount("itbis", "Itbis", true), Amount("total", "Total", true)
        };
        InventoryReport report;
        switch (format)
        {
            case "list":
            case "ncf":
                // INVREPVENTAS001 imprime gravado = totGra + totgraesp; el 002 sólo totgra.
                report = Build(header(format == "list" ? "Listado de ventas" : "Listado de ventas por NCF", "landscape"),
                    documentColumns, sales.Select(sale => (string.Empty, Row(sale.RawStatus != 0, ("document", sale.Number),
                        ("date", sale.Date), ("ncf", sale.Ncf), ("customer", sale.CustomerName),
                        ("currency", sale.CurrencyAbbreviation),
                        ("taxed", format == "list" ? sale.Taxed + sale.TaxedSpecial : sale.Taxed),
                        ("exempt", sale.Exempt), ("itbis", sale.Itbis), ("total", sale.Total)))),
                    SalesSummary(sales));
                break;
            case "byCustomer":
            case "bySeller":
            case "byRoute":
                var grouped = format switch
                {
                    "byCustomer" => sales.OrderBy(sale => sale.CustomerName, StringComparer.CurrentCultureIgnoreCase)
                        .ThenBy(sale => sale.CustomerId).ThenBy(sale => sale.Date).ThenBy(sale => sale.Number, StringComparer.Ordinal)
                        .Select(sale => (CustomerGroup(sale), sale)),
                    "bySeller" => sales.OrderBy(sale => sale.SellerName, StringComparer.CurrentCultureIgnoreCase)
                        .ThenBy(sale => sale.SellerId).ThenBy(sale => sale.Date).ThenBy(sale => sale.Number, StringComparer.Ordinal)
                        .Select(sale => ($"[{sale.SellerId}] {sale.SellerName}".TrimEnd(), sale)),
                    _ => sales.OrderBy(sale => sale.RouteId).ThenBy(sale => sale.Date).ThenBy(sale => sale.Number, StringComparer.Ordinal)
                        .Select(sale => (RouteGroup(sale), sale)),
                };
                IReadOnlyList<InventoryReportColumn> columns = format == "byRoute"
                    ? [Text("document", "Documento"), Date("date", "Fecha"), Text("reference", "Referencia"),
                        Text("customer", "Cliente"), Text("currency", "Moneda"), Amount("discount", "Desc.", true),
                        Amount("itbis", "Itbis", true), Amount("total", "Neto", true)]
                    : [Text("document", "Documento"), Date("date", "Fecha"), Text("reference", "Referencia"),
                        format == "byCustomer" ? Integer("seller", "Vend.") : Text("customer", "Cliente"),
                        Text("currency", "Moneda"), Amount("subtotal", "Importe", true), Amount("discount", "Descuento", true),
                        Amount("itbis", "Itbis", true), Amount("total", "Neto", true)];
                report = Build(header(format switch
                    {
                        "byCustomer" => "Listado de ventas por clientes",
                        "bySeller" => "Listado de ventas por vendedor",
                        _ => "Listado de ventas por ruta"
                    }, "landscape"), columns,
                    grouped.Select(item => (item.Item1, Row(item.sale.RawStatus != 0, ("document", item.sale.Number),
                        ("date", item.sale.Date), ("reference", item.sale.Reference), ("seller", item.sale.SellerId),
                        ("customer", item.sale.CustomerName), ("currency", item.sale.CurrencyAbbreviation),
                        ("subtotal", item.sale.Subtotal), ("discount", item.sale.Discount), ("itbis", item.sale.Itbis),
                        ("total", item.sale.Total)))),
                    CountSummary(sales.Count(sale => sale.RawStatus == 0), sales.Count(sale => sale.RawStatus != 0), "Facturas"));
                break;
            case "profit":
                var active = sales.Where(sale => sale.RawStatus == 0).ToArray();
                var cost = active.Sum(sale => sale.Cost);
                var profit = active.Sum(sale => sale.Total - sale.Cost);
                report = Build(header("Listado de utilidad", "landscape"),
                    [Text("document", "Documento"), Date("date", "Fecha"), Text("customer", "Cliente"), Integer("seller", "Vendedor"),
                        Amount("total", "Monto", true), Amount("cost", "Costo", true), Amount("profit", "Utilidad", true),
                        Percent("margin", "%")],
                    sales.Select(sale => (string.Empty, Row(sale.RawStatus != 0, ("document", sale.Number), ("date", sale.Date),
                        ("customer", sale.CustomerName), ("seller", sale.SellerId), ("total", sale.Total), ("cost", sale.Cost),
                        ("profit", sale.Total - sale.Cost), ("margin", Margin(sale.Total - sale.Cost, sale.Cost))))),
                    [new("Facturas activas", active.Length, "integer"), new("Margen promedio", Margin(profit, cost), "percent")]);
                break;
            default:
                report = Build(header("Recepción de facturas", "landscape"),
                    [Text("document", "Factura"), Date("date", "Fecha"), Text("customerCode", "Cód."), Text("customer", "Cliente"),
                        Integer("seller", "Vend."), Text("deliveredBy", "Entregado por"), Text("receivedBy", "Recibido por"),
                        Text("receivedDate", "Fecha")],
                    sales.Select(sale => (string.Empty, Row(sale.RawStatus != 0, ("document", sale.Number), ("date", sale.Date),
                        ("customerCode", sale.CustomerReference.Length > 0 ? sale.CustomerReference
                            : sale.CustomerId.ToString(CultureInfo.InvariantCulture)),
                        ("customer", sale.CustomerName), ("seller", sale.SellerId), ("deliveredBy", string.Empty),
                        ("receivedBy", string.Empty), ("receivedDate", string.Empty)))),
                    [new("Cantidad de facturas", sales.Count(sale => sale.RawStatus == 0), "integer")]);
                break;
        }
        return Ok(report);
    }

    private async Task<InventoryReport> SalesAggregateAsync(InventoryReportFilter filter, string format, CancellationToken cancellationToken)
    {
        var aggregation = format switch
        {
            "byDay" => InventorySalesAggregation.Day,
            "byMonth" => InventorySalesAggregation.Month,
            "byNcfType" => InventorySalesAggregation.NcfType,
            _ => InventorySalesAggregation.PaymentPeriod
        };
        // Los agregados suman sólo ventas activas (nulo = 0) aunque el FRX no filtre: las anuladas conservan sus montos.
        var rows = await queries.GetSalesAggregatesAsync(filter with { Status = "active" }, aggregation, cancellationToken);
        var header = (string title) => Header(filter with { Status = "active" }, "sales", format, title, "portrait", true);
        var plain = (InventorySalesAggregateRow row, (string, object?)[] values) => (string.Empty, Row(false, values));
        return format switch
        {
            "byDay" => Build(header("Listado de ventas por día"),
                [Date("date", "Fecha"), Text("day", "Día"), Amount("taxed", "Gravado", true), Amount("freight", "Flete", true),
                    Amount("itbis", "Itbis", true), Amount("total", "Neto", true)],
                rows.Select(row => plain(row, [("date", row.Date), ("day", DayName(row.Date)), ("taxed", row.Taxed),
                    ("freight", row.Freight), ("itbis", row.Itbis), ("total", row.Total)])),
                [new("Total gravado", rows.Sum(row => row.Taxed)), new("Total exento", rows.Sum(row => row.Exempt)),
                    new("Total flete", rows.Sum(row => row.Freight)), new("Total itbis", rows.Sum(row => row.Itbis)),
                    new("Total contado", rows.Sum(row => row.CashSales)), new("Total crédito", rows.Sum(row => row.CreditSales)),
                    new("Total", rows.Sum(row => row.Total))]),
            "byMonth" => Build(header("Listado de ventas por mes"),
                [Text("month", "Mes"), Amount("taxed", "Gravado", true), Amount("exempt", "Exento", true),
                    Amount("freight", "Flete", true), Amount("itbis", "Itbis", true), Amount("total", "Total", true)],
                rows.Select(row => plain(row, [("month", MonthName(row.Date)), ("taxed", row.Taxed), ("exempt", row.Exempt),
                    ("freight", row.Freight), ("itbis", row.Itbis), ("total", row.Total)]))),
            "byNcfType" => Build(header("Listado de ventas por tipo de NCF"),
                [Text("description", "N.C.F."), Text("type", "Tipo N.C.F."), Integer("count", "Cantidad", true),
                    Amount("taxed", "Gravado", true), Amount("itbis", "Itbis", true), Amount("total", "Total", true)],
                rows.Select(row => plain(row, [("description", row.Description), ("type", row.Key), ("count", row.Count),
                    ("taxed", row.Total - row.Itbis), ("itbis", row.Itbis), ("total", row.Total)]))),
            _ => Build(header("Listado de ventas por tipo de pago"),
                [Text("period", "Período"), Amount("cash", "Efectivo", true), Amount("check", "Cheque", true),
                    Amount("card", "Tarjeta", true), Amount("transfer", "Transferencia", true), Amount("voucher", "Voucher", true),
                    Amount("cashTotal", "Total contado", true), Amount("credit", "Ventas a crédito", true),
                    Amount("total", "Total ventas", true)],
                rows.Select(row =>
                {
                    var cashTotal = row.Cash + row.Check + row.Card + row.Transfer + row.Voucher;
                    return plain(row, [("period", row.Key), ("cash", row.Cash), ("check", row.Check), ("card", row.Card),
                        ("transfer", row.Transfer), ("voucher", row.Voucher), ("cashTotal", cashTotal),
                        ("credit", row.CreditSales), ("total", cashTotal + row.CreditSales)]);
                })),
        };
    }

    // -----------------------------------------------------------------------------------------
    // 22 Detalle de ventas (INVREPDETVENTAS001-004) y varios (INVREPVARIOS001-005)
    // -----------------------------------------------------------------------------------------
    public async Task<Result<InventoryReport>> GetSalesDetailAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, SalesDetailFormats);
        if (format is null || !filter.IdsValid()) return Invalid("Revise el formato y los filtros del detalle de ventas.");
        if (format == "lastSales")
        {
            if (filter.AsOf is not { } asOf || asOf < InventoryReportFilter.MinimumDate || asOf >= DateOnly.MaxValue)
                return Invalid("Indique la fecha de corte de las últimas ventas.");
            var customers = await queries.GetLastSalesAsync(filter, MaximumRows + 1, cancellationToken);
            if (customers.Count > MaximumRows) return TooLarge();
            var cutoff = asOf.ToDateTime(TimeOnly.MinValue);
            return Ok(Build(new ReportHeader("salesDetail", format, $"Clientes con ventas menores al {DateText(asOf)}", "portrait",
                    Now(), [$"Última venta anterior al {DateText(asOf)}"]),
                [Text("customer", "Cliente"), Text("phone", "Teléfono"), Integer("days", "Días"), Text("document", "Última venta"),
                    Date("date", "Fecha"), Amount("total", "Total", true)],
                customers.Select(customer => (string.Empty, Row(false, ("customer", $"[ {customer.CustomerId} ] {customer.CustomerName}"),
                    ("phone", customer.Phone), ("days", customer.Date is { } date ? (int)(cutoff - date.Date).TotalDays : 0),
                    ("document", customer.Number), ("date", customer.Date), ("total", customer.Total)))),
                [new("Cantidad de clientes", customers.Count, "integer")]));
        }
        if (!filter.RangeValid(MaximumRangeDays)) return InvalidRange();
        var header = (string title, string orientation) => Header(filter, "salesDetail", format, title, orientation, true);
        if (format is "productSummary" or "zeroStock" or "topQuantity" or "topAmount" or "topFrequency")
        {
            var order = format switch
            {
                "topQuantity" => "quantity",
                "topAmount" => "amount",
                "topFrequency" => "frequency",
                _ => "description"
            };
            var limit = order == "description" ? MaximumRows + 1 : filter.Top;
            var products = await queries.GetProductSalesAsync(filter, format == "zeroStock", order, limit, cancellationToken);
            if (products.Count > MaximumRows) return TooLarge();
            var plain = (InventoryProductSalesRow row, (string, object?)[] values) => (string.Empty, Row(false, values));
            return Ok(format switch
            {
                "productSummary" => Build(header("Resumen de ventas por productos", "portrait"),
                    [Integer("code", "Código"), Text("description", "Producto"), Text("unit", "Medida"),
                        Quantity("quantity", "Cantidad", true), Amount("price", "Precio"), Amount("amount", "Monto", true)],
                    products.Select(row => plain(row, [("code", row.ProductId), ("description", row.Description), ("unit", row.Unit),
                        ("quantity", row.Quantity), ("price", AveragePrice(row)), ("amount", row.Amount)])),
                    [new("Cantidad de productos", products.Count, "integer")]),
                "zeroStock" => Build(header("Productos con existencia en cero (0) con ventas realizadas", "portrait"),
                    [Integer("code", "Código"), Text("reference", "Referencia"), Text("description", "Descripción"),
                        Quantity("stock", "Existencia"), Quantity("quantity", "Cantidad", true), Amount("price", "Precio"),
                        Amount("amount", "Monto", true)],
                    products.Select(row => plain(row, [("code", row.ProductId), ("reference", row.Reference),
                        ("description", row.Description), ("stock", row.Stock), ("quantity", row.Quantity),
                        ("price", AveragePrice(row)), ("amount", row.Amount)])),
                    [new("Cantidad de registros", products.Count, "integer")]),
                "topFrequency" => Build(header("Productos más vendidos con más frecuencia", "portrait"),
                    [Integer("code", "Código"), Text("reference", "Referencia"), Text("description", "Descripción"),
                        Quantity("stock", "Existencia"), Integer("frequency", "Facturas", true), Quantity("quantity", "Cantidad", true),
                        Amount("amount", "Monto", true)],
                    products.Select(row => plain(row, [("code", row.ProductId), ("reference", row.Reference),
                        ("description", row.Description), ("stock", row.Stock), ("frequency", row.Frequency),
                        ("quantity", row.Quantity), ("amount", row.Amount)])),
                    [new("Cantidad de productos", products.Count, "integer")]),
                _ => Build(header(format == "topQuantity" ? "Productos más vendidos (cantidad)" : "Productos más vendidos (monto)",
                        "portrait"),
                    [Integer("code", "Código"), Text("reference", "Referencia"), Text("description", "Descripción"),
                        Quantity("stock", "Existencia"), Quantity("quantity", "Cantidad", true), Amount("price", "Precio"),
                        Amount("amount", "Monto", true)],
                    products.Select(row => plain(row, [("code", row.ProductId), ("reference", row.Reference),
                        ("description", row.Description), ("stock", row.Stock), ("quantity", row.Quantity),
                        ("price", AveragePrice(row)), ("amount", row.Amount)])),
                    [new("Cantidad de productos", products.Count, "integer")]),
            });
        }
        var withReturns = format is "salesAndReturns" or "salesAndReturnsSummary";
        var lines = await queries.GetLinesAsync(withReturns ? InventoryLineKind.SalesWithReturns : InventoryLineKind.Sales, filter,
            MaximumRows + 1, cancellationToken);
        if (lines.Count > MaximumRows) return TooLarge();
        var byProduct = lines.OrderBy(line => line.ProductName, StringComparer.CurrentCultureIgnoreCase).ThenBy(line => line.ProductId)
            .ThenBy(line => line.Date).ThenBy(line => line.Number, StringComparer.Ordinal).ToArray();
        if (format == "byProduct")
            return Ok(Build(header("Listado de ventas por productos", "landscape"),
                [Text("document", "Factura"), Date("date", "Fecha"), Text("reference", "Referencia"), Text("customer", "Cliente"),
                    Quantity("quantity", "Cantidad", true), Text("unit", "Medida"), Amount("price", "Precio"), Amount("cost", "Costo")],
                byProduct.Select(line => ($"[{line.ProductId}] {line.ProductName}", Row(line.RawStatus != 0,
                    ("document", line.Number), ("date", line.Date), ("reference", line.Reference), ("customer", line.PartyName),
                    ("quantity", line.Quantity), ("unit", line.Unit), ("price", line.Price), ("cost", line.Cost))))));
        // INVREPDETVENTAS003/004: importe = cantidad × (precio − descuento); las devoluciones restan (cantidad negativa).
        if (format == "salesAndReturns")
            return Ok(Build(header("Ventas y devoluciones por productos", "landscape"),
                [Text("document", "Factura"), Date("date", "Fecha"), Text("customer", "Cliente"), Text("kind", "Tipo"),
                    Quantity("quantity", "Cantidad", true), Text("unit", "Medida"), Amount("price", "Precio"),
                    Amount("amount", "Importe", true)],
                byProduct.Select(line => ($"{line.ProductName} [{line.ProductId}]{(line.ProductReference.Length > 0
                        ? $" · Cód. anterior {line.ProductReference}" : string.Empty)}",
                    Row(line.RawStatus != 0, ("document", line.Number), ("date", line.Date), ("customer", line.PartyName),
                        ("kind", line.IsReturn ? "Devolución" : "Venta"), ("quantity", line.Quantity), ("unit", line.Unit),
                        ("price", line.Price - line.Discount), ("amount", line.Quantity * (line.Price - line.Discount)))))));
        var summary = byProduct.Where(line => line.RawStatus == 0).GroupBy(line => line.ProductId).Select(group =>
        {
            var first = group.First();
            return (string.Empty, Row(false, ("description", first.ProductName), ("code", first.ProductId),
                ("reference", first.ProductReference), ("quantity", group.Sum(line => line.Quantity)), ("unit", first.Unit),
                ("amount", group.Sum(line => line.Quantity * (line.Price - line.Discount)))));
        }).ToArray();
        return Ok(Build(header("Ventas y devoluciones resumido por productos", "portrait"),
            [Text("description", "Producto"), Integer("code", "Código"), Text("reference", "Referencia"),
                Quantity("quantity", "Cantidad", true), Text("unit", "Medida"), Amount("amount", "Importe", true)], summary,
            [new("Cantidad de productos", summary.Length, "integer")]));
    }

    // -----------------------------------------------------------------------------------------
    // 23 Devoluciones de ventas (INVREPDEVVENTAS001-002)
    // -----------------------------------------------------------------------------------------
    public async Task<Result<InventoryReport>> GetSalesReturnsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ["list", "compact"]);
        if (format is null || !filter.IdsValid()) return Invalid("Revise el formato y los filtros de devoluciones de ventas.");
        if (!filter.RangeValid(MaximumRangeDays)) return InvalidRange();
        var rows = await queries.GetDocumentsAsync(InventoryDocumentKind.SalesReturns, filter, MaximumRows + 1, cancellationToken);
        if (rows.Count > MaximumRows) return TooLarge();
        var active = rows.Where(row => row.RawStatus == 0).ToArray();
        var header = Header(filter, "salesReturns", format, "Listado de devoluciones de ventas", format == "list" ? "landscape" : "portrait", true);
        if (format == "compact")
            return Ok(Build(header,
                [Text("document", "Devolución"), Date("date", "Fecha"), Text("invoice", "Factura"), Text("customer", "Cliente"),
                    Text("ncf", "NCF"), Amount("itbis", "Itbis", true), Amount("total", "Neto", true)],
                rows.Select(row => (string.Empty, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date),
                    ("invoice", row.Reference), ("customer", row.PartyName), ("ncf", row.Ncf), ("itbis", row.Itbis),
                    ("total", row.Total)))),
                [new("Devoluciones activas", active.Length, "integer")]));
        return Ok(Build(header,
            [Text("document", "Devolución"), Date("date", "Fecha"), Text("invoice", "Factura"), Text("customer", "Cliente"),
                Text("ncf", "NCF"), Text("modifiedNcf", "NCF afectado"), Text("currency", "Moneda"),
                Amount("taxed", "Gravado", true), Amount("itbis", "Itbis", true), Amount("total", "Total", true)],
            rows.Select(row => (string.Empty, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date),
                ("invoice", row.Reference), ("customer", row.PartyName), ("ncf", row.Ncf), ("modifiedNcf", row.ModifiedNcf),
                ("currency", row.CurrencyAbbreviation), ("taxed", row.Total - row.Itbis), ("itbis", row.Itbis),
                ("total", row.Total)))),
            [new("Cantidad de devoluciones", active.Length, "integer"),
                new("Total gravado", active.Sum(row => row.Total - row.Itbis - row.Exempt)),
                new("Total exento", active.Sum(row => row.Exempt)), new("Total itbis", active.Sum(row => row.Itbis)),
                new("Total", active.Sum(row => row.Total))]));
    }

    // -----------------------------------------------------------------------------------------
    // 24 Cuadre diario (INVREPCUADRE001-002)
    // -----------------------------------------------------------------------------------------
    public async Task<Result<InventoryReport>> GetDailyCashAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ["daily", "general"]);
        if (format is null || !filter.IdsValid()) return Invalid("Revise el formato del cuadre diario.");
        if (!filter.RangeValid(MaximumRangeDays)) return InvalidRange();
        var rows = await queries.GetCashDocumentsAsync(filter, MaximumRows + 1, cancellationToken);
        if (rows.Count > MaximumRows) return TooLarge();
        var active = rows.Where(row => row.RawStatus == 0).ToArray();
        decimal Sum(Func<InventoryCashRow, bool> predicate, Func<InventoryCashRow, decimal> value) =>
            active.Where(predicate).Sum(value);
        var salesCash = format == "daily"
            ? Sum(row => row.TypeCode == 0, row => row.Cash + row.Check + row.Card + row.Transfer + row.Advance)
            : Sum(row => row.TypeCode == 0, row => row.Total);
        var currencies = format == "daily"
            ? Sum(row => row.TypeCode < 8, row => row.Cash + row.Check + row.Card + row.Transfer + row.Voucher + row.Advance)
            : Sum(row => row.TypeCode < 8, row => row.Cash + row.Check + row.Card + row.Voucher);
        var cashReturns = format == "daily"
            ? Sum(row => row.TypeCode == 9, row => row.Cash)
            : Sum(row => row.TypeCode == 9 && row.ReturnType == 2, row => row.Total);
        var creditReturns = Sum(row => row.TypeCode == 9 && row.ReturnType != 2, row => row.Total);
        var expenses = Sum(row => row.TypeCode == 8, row => row.Total);
        // El FRX acumula totVou sin excluir anulados; aquí se excluyen como en el resto de los totales.
        var creditPayments = active.Sum(row => row.Voucher);
        var summary = new List<InventoryReportSummaryItem>
        {
            new("Venta de contado", salesCash), new("Venta a crédito", Sum(row => row.TypeCode == 1, row => row.Total)),
            new("Recibos de ingresos", Sum(row => row.TypeCode == 2, row => row.Total)),
            new("Otros ingresos", Sum(row => row.TypeCode == 4, row => row.Total)),
            new("Cobro adelantado", Sum(row => row.TypeCode == 5, row => row.Total)),
            new("Dev. y/o crédito", creditReturns),
            new("Efectivo", Sum(row => row.TypeCode < 8, row => row.Cash)), new("Cheques", active.Sum(row => row.Check)),
            new("Tarjetas", active.Sum(row => row.Card)),
        };
        if (format == "daily") summary.Add(new("Transferencias", active.Sum(row => row.Transfer)));
        summary.AddRange([new("Sub total", currencies), new("Dev. efectivo", cashReturns), new("Rec. egreso", expenses),
            new("Pag. crédito", creditPayments), new("Total egresos", cashReturns + expenses + creditPayments)]);
        if (format == "daily") summary.Add(new("Créd. voucher", active.Sum(row => row.Advance)));
        summary.Add(new("Total RD$", currencies - cashReturns - expenses - creditPayments));
        return Ok(Build(Header(filter, "dailyCash", format, format == "daily" ? "Cuadre diario" : "Cuadre diario general",
                "portrait", true),
            [Text("document", "Documento"), Date("date", "Fecha"), Text("name", "Cliente"), Text("type", "Tipo"),
                Amount("total", "Neto"), Text("payment", "Pago")],
            rows.Select(row => (string.Empty, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date),
                ("name", row.Name), ("type", CashTypeName(row.TypeCode)), ("total", row.Total),
                ("payment", row.RawStatus != 0 ? string.Empty : row.PaymentNote)))),
            summary));
    }

    // -----------------------------------------------------------------------------------------
    // 25-28 Compras, detalle, devoluciones y órdenes de compra
    // -----------------------------------------------------------------------------------------
    public async Task<Result<InventoryReport>> GetPurchasesAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ["list", "ncf"]);
        if (format is null || !filter.IdsValid()) return Invalid("Revise el formato y los filtros del listado de compras.");
        if (!filter.RangeValid(MaximumRangeDays)) return InvalidRange();
        var rows = await queries.GetDocumentsAsync(InventoryDocumentKind.Purchases, filter, MaximumRows + 1, cancellationToken);
        if (rows.Count > MaximumRows) return TooLarge();
        var header = Header(filter, "purchases", format, format == "list" ? "Listado de compras" : "Listado de compras (NCF)",
            "landscape", true);
        var count = new InventoryReportSummaryItem[] { new("Compras activas", rows.Count(row => row.RawStatus == 0), "integer") };
        if (format == "ncf")
            return Ok(Build(header,
                [Text("document", "Compra"), Date("date", "Fecha"), Text("reference", "Referencia"), Text("ncf", "NCF"),
                    Text("supplier", "Suplidor"), Amount("amount", "Importe", true), Amount("itbis", "Itbis", true),
                    Amount("total", "Neto", true)],
                rows.Select(row => (string.Empty, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date),
                    ("reference", row.Reference), ("ncf", row.Ncf), ("supplier", row.PartyName), ("amount", row.Total - row.Itbis),
                    ("itbis", row.Itbis), ("total", row.Total)))), count));
        return Ok(Build(header,
            [Text("document", "Compra"), Date("date", "Fecha"), Text("reference", "Referencia"), Text("supplier", "Suplidor"),
                Text("ncf", "NCF"), Text("currency", "Moneda"), Amount("subtotal", "Sub total", true),
                Amount("discount", "Desc.", true), Amount("freight", "Flete", true), Amount("itbis", "Itbis", true),
                Amount("total", "Total", true)],
            rows.Select(row => (string.Empty, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date),
                ("reference", row.Reference), ("supplier", row.PartyName), ("ncf", row.Ncf),
                ("currency", row.CurrencyAbbreviation), ("subtotal", row.Subtotal), ("discount", row.Discount),
                ("freight", row.Freight), ("itbis", row.Itbis), ("total", row.Total)))), count));
    }

    public async Task<Result<InventoryReport>> GetPurchaseDetailAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ["byProduct"]);
        if (format is null || !filter.IdsValid()) return Invalid("Revise los filtros del detalle de compras.");
        if (!filter.RangeValid(MaximumRangeDays)) return InvalidRange();
        var lines = await queries.GetLinesAsync(InventoryLineKind.Purchases, filter, MaximumRows + 1, cancellationToken);
        if (lines.Count > MaximumRows) return TooLarge();
        // INVREPDETCOMPRAS001 imprime el total de la factura en cada línea; aquí el importe es el de la línea (monimp).
        return Ok(Build(Header(filter, "purchaseDetail", format, "Compras por productos", "landscape", true),
            [Text("document", "Factura"), Date("date", "Fecha"), Text("supplier", "Suplidor"), Quantity("quantity", "Cantidad", true),
                Amount("price", "Precio"), Amount("discount", "Descuento"), Amount("amount", "Importe", true)],
            lines.OrderBy(line => line.ProductName, StringComparer.CurrentCultureIgnoreCase).ThenBy(line => line.ProductId)
                .ThenBy(line => line.Date).ThenBy(line => line.Number, StringComparer.Ordinal)
                .Select(line => ($"[{line.ProductId}] {line.ProductName}", Row(line.RawStatus != 0, ("document", line.Number),
                    ("date", line.Date), ("supplier", line.PartyName), ("quantity", line.Quantity), ("price", line.Price),
                    ("discount", line.Discount), ("amount", line.Amount))))));
    }

    public async Task<Result<InventoryReport>> GetPurchaseReturnsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ["list"]);
        if (format is null || !filter.IdsValid()) return Invalid("Revise los filtros de devoluciones de compras.");
        if (!filter.RangeValid(MaximumRangeDays)) return InvalidRange();
        var rows = await queries.GetDocumentsAsync(InventoryDocumentKind.PurchaseReturns, filter, MaximumRows + 1, cancellationToken);
        if (rows.Count > MaximumRows) return TooLarge();
        return Ok(Build(Header(filter, "purchaseReturns", format, "Devoluciones de compras", "landscape", true),
            [Text("document", "Devolución"), Date("date", "Fecha"), Text("invoice", "Factura"), Text("supplier", "Suplidor"),
                Text("ncf", "NCF"), Text("currency", "Moneda"), Amount("itbis", "Itbis", true), Amount("total", "Neto", true)],
            rows.Select(row => (string.Empty, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date),
                ("invoice", row.Reference), ("supplier", row.PartyName), ("ncf", row.Ncf), ("currency", row.CurrencyAbbreviation),
                ("itbis", row.Itbis), ("total", row.Total)))),
            [new("Registros activos", rows.Count(row => row.RawStatus == 0), "integer")]));
    }

    public async Task<Result<InventoryReport>> GetPurchaseOrdersAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ["list", "detail"]);
        if (format is null || !filter.IdsValid()) return Invalid("Revise el formato y los filtros de órdenes de compras.");
        if (!filter.RangeValid(MaximumRangeDays)) return InvalidRange();
        if (format == "list")
        {
            var rows = await queries.GetDocumentsAsync(InventoryDocumentKind.PurchaseOrders, filter, MaximumRows + 1, cancellationToken);
            if (rows.Count > MaximumRows) return TooLarge();
            return Ok(Build(Header(filter, "purchaseOrders", format, "Listado de órdenes de compras", "landscape", true),
                [Text("document", "Orden"), Date("date", "Fecha"), Text("reference", "Referencia"), Text("supplier", "Suplidor"),
                    Amount("discount", "Descuento", true), Amount("itbis", "Itbis", true), Amount("total", "Neto", true)],
                rows.Select(row => (string.Empty, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date),
                    ("reference", row.Reference), ("supplier", row.PartyName), ("discount", row.Discount), ("itbis", row.Itbis),
                    ("total", row.Total)))),
                [new("Órdenes activas", rows.Count(row => row.RawStatus == 0), "integer")]));
        }
        var lines = await queries.GetLinesAsync(InventoryLineKind.PurchaseOrders, filter, MaximumRows + 1, cancellationToken);
        if (lines.Count > MaximumRows) return TooLarge();
        var headers = lines.GroupBy(line => line.Number, StringComparer.Ordinal).ToDictionary(group => OrderGroup(group.First()),
            group => group.First(), StringComparer.Ordinal);
        return Ok(Build(Header(filter, "purchaseOrders", format, "Detalle de órdenes de compras", "portrait", true),
            [Integer("code", "Código"), Text("description", "Descripción"), Quantity("quantity", "Cantidad"), Text("unit", "Medida"),
                Amount("price", "Precio"), Percent("discount", "Descuento"), Amount("amount", "Importe", true)],
            lines.Select(line => (OrderGroup(line), Row(line.RawStatus != 0, ("code", line.ProductId),
                ("description", line.ProductName), ("quantity", line.Quantity), ("unit", line.Unit), ("price", line.Price),
                ("discount", line.DiscountPercent), ("amount", line.Quantity * line.Price)))),
            null,
            (title, rows) =>
            {
                var order = headers[title];
                return [new("Sub total", rows.Sum(row => Number(row, "amount"))), new("Descuento", order.HeaderDiscount),
                    new("Itbis", order.HeaderItbis), new("Total", order.HeaderTotal)];
            }));
    }

    // -----------------------------------------------------------------------------------------
    // 29 Inventario a la fecha (INVREPBALANCEFECHA001-002) y movimientos (INVREPMOVIMIENTOS001-002)
    // -----------------------------------------------------------------------------------------
    public async Task<Result<InventoryReport>> GetStockAsOfAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ["total", "byWarehouse"]);
        if (format is null || !filter.IdsValid() || filter.AsOf is not { } asOf || asOf < InventoryReportFilter.MinimumDate
            || asOf >= DateOnly.MaxValue || filter.StockValue is < -999_999_999m or > 999_999_999m)
            return Invalid("Indique la fecha de corte y revise los filtros del inventario a la fecha.");
        var rows = await queries.GetStockAsOfAsync(filter, cancellationToken);
        if (rows.Count > MaximumRows) return TooLarge();
        var columns = new[]
        {
            Integer("code", "Código"), Text("reference", "Referencia"), Text("description", "Producto"),
            Quantity("quantity", "Existencia", format == "byWarehouse"), Amount("cost", "Costo"), Amount("amount", "Importe", true)
        };
        var header = new ReportHeader("stockAsOf", format, format == "total" ? $"Costo del inventario al {DateText(asOf)}"
            : $"Costo del inventario por almacén al {DateText(asOf)}", "portrait", Now(), [$"Al {DateText(asOf)}"]);
        if (format == "byWarehouse")
            return Ok(Build(header, columns, rows.Select(row => ($"Almacén: [{row.WarehouseId}] {row.WarehouseName}".TrimEnd(),
                    Row(false, ("code", row.ProductId), ("reference", row.Reference), ("description", row.Description),
                        ("quantity", row.Quantity), ("cost", row.Cost), ("amount", row.Quantity * row.Cost)))),
                [new("Cantidad de registros", rows.Count, "integer")],
                (_, groupRows) => [new("Cantidad de productos", groupRows.Count, "integer")]));
        // Formato 001: una línea por producto sumando los almacenes; costo = importe / existencia.
        var products = rows.GroupBy(row => row.ProductId).Select(group =>
        {
            var first = group.First();
            var quantity = group.Sum(row => row.Quantity);
            var amount = group.Sum(row => row.Quantity * row.Cost);
            return (string.Empty, Row(false, ("code", first.ProductId), ("reference", first.Reference),
                ("description", first.Description), ("quantity", quantity),
                ("cost", group.Count() == 1 ? first.Cost : quantity == 0 ? 0m : Math.Round(amount / quantity, 3)),
                ("amount", amount)));
        }).ToArray();
        return Ok(Build(header, columns, products, [new("Cantidad de productos", products.Length, "integer")]));
    }

    public async Task<Result<InventoryReport>> GetMovementsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ["summary", "detailed"]);
        if (format is null || !filter.IdsValid() || filter.ProductId is null
            || !(filter.Purchases || filter.Sales || filter.SalesReturns || filter.PurchaseReturns || filter.AdjustmentsIn || filter.AdjustmentsOut))
            return Invalid("Seleccione el producto y al menos un tipo de movimiento.");
        if (!filter.RangeValid(int.MaxValue)) return InvalidRange(null);
        var rows = await queries.GetMovementsAsync(filter, cancellationToken);
        // pa_inv_movimientos_inventario no recibe fecha final: los movimientos posteriores se descartan aquí.
        var until = filter.RangeEnd();
        var visible = rows.Where(row => row.Date < until).ToArray();
        if (visible.Length > MaximumRows) return TooLarge();
        var header = Header(filter, "movements", format, "Listado de movimiento de productos", format == "detailed" ? "landscape" : "portrait", true);
        static string Group(InventoryMovementRow row) =>
            $"Almacén [{row.WarehouseId}] {row.WarehouseName} · [{row.ProductId}] {row.Description}".Replace("  ", " ", StringComparison.Ordinal);
        var items = visible.Select(row => (Group(row), Row(false, ("date", row.Date), ("document", row.IsOpening ? string.Empty : row.Document),
            ("type", row.Type), ("name", row.Name), ("in", row.IsOpening ? 0m : row.In), ("out", row.IsOpening ? 0m : row.Out),
            ("quantity", row.IsOpening ? row.Running : row.In - row.Out), ("running", row.Running), ("price", row.Price))));
        IReadOnlyList<InventoryReportColumn> columns = format == "detailed"
            ? [Date("date", "Fecha"), Text("document", "Documento"), Text("type", "Tipo"), Text("name", "Nombre"),
                Quantity("in", "Suma", true), Quantity("out", "Resta", true), Quantity("running", "Acumulado"), Amount("price", "Valor")]
            : [Date("date", "Fecha"), Text("document", "Documento"), Text("type", "Tipo"), Text("name", "Nombre"),
                Quantity("quantity", "Cantidad"), Amount("price", "Valor")];
        return Ok(Build(header, columns, items, [new("Cantidad de registros", visible.Count(row => !row.IsOpening), "integer")],
            (_, groupRows) =>
            {
                var opening = groupRows.Where(row => Equals(row["type"], "Bal. Inicial")).Sum(row => Number(row, "running"));
                var last = groupRows.Count == 0 ? 0m : Number(groupRows[^1], "running");
                return [new("Balance anterior", opening, "quantity"),
                    new("Entradas", groupRows.Sum(row => Number(row, "in")), "quantity"),
                    new("Salidas", groupRows.Sum(row => Number(row, "out")), "quantity"), new("Existencia final", last, "quantity")];
            }));
    }

    // -----------------------------------------------------------------------------------------
    // 30 Ajustes, 31 Cotizaciones, 33 Pedidos
    // -----------------------------------------------------------------------------------------
    public async Task<Result<InventoryReport>> GetAdjustmentsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ["list"]);
        if (format is null || !filter.IdsValid()) return Invalid("Revise los filtros del listado de ajustes.");
        if (!filter.RangeValid(MaximumRangeDays)) return InvalidRange();
        var rows = await queries.GetDocumentsAsync(InventoryDocumentKind.Adjustments, filter, MaximumRows + 1, cancellationToken);
        if (rows.Count > MaximumRows) return TooLarge();
        return Ok(Build(Header(filter, "adjustments", format, "Listado de ajustes de inventario", "portrait", true),
            [Text("document", "Ajuste"), Date("date", "Fecha"), Text("operation", "Operación"), Text("type", "Tipo"),
                Amount("total", "Valor", true)],
            rows.Select(row => (string.Empty, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date),
                ("operation", row.TypeCode == 1 ? "SUMA" : "RESTA"), ("type", row.TypeDescription), ("total", row.Total)))),
            [new("Cantidad de registros", rows.Count(row => row.RawStatus == 0), "integer")]));
    }

    public async Task<Result<InventoryReport>> GetQuotesAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ["list"]);
        if (format is null || !filter.IdsValid()) return Invalid("Revise los filtros del listado de cotizaciones.");
        if (!filter.RangeValid(MaximumRangeDays)) return InvalidRange();
        var rows = await queries.GetDocumentsAsync(InventoryDocumentKind.Quotes, filter, MaximumRows + 1, cancellationToken);
        if (rows.Count > MaximumRows) return TooLarge();
        return Ok(Build(Header(filter, "quotes", format, "Listado de cotizaciones", "landscape", true),
            [Text("document", "Documento"), Date("date", "Fecha"), Text("reference", "Referencia"), Text("customer", "Cliente"),
                Integer("seller", "Vendedor"), Amount("discount", "Descuento", true), Amount("itbis", "Itbis", true),
                Amount("total", "Neto", true)],
            rows.Select(row => (string.Empty, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date),
                ("reference", row.Reference), ("customer", row.PartyName), ("seller", row.SellerId), ("discount", row.Discount),
                ("itbis", row.Itbis), ("total", row.Total)))),
            [new("Cotizaciones activas", rows.Count(row => row.RawStatus == 0), "integer")]));
    }

    public async Task<Result<InventoryReport>> GetSalesOrdersAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var format = Resolve(filter, ["list"]);
        if (format is null || !filter.IdsValid()) return Invalid("Revise los filtros del listado de pedidos.");
        if (!filter.RangeValid(MaximumRangeDays)) return InvalidRange();
        var rows = await queries.GetDocumentsAsync(InventoryDocumentKind.SalesOrders, filter, MaximumRows + 1, cancellationToken);
        if (rows.Count > MaximumRows) return TooLarge();
        var active = rows.Where(row => row.RawStatus == 0).ToArray();
        return Ok(Build(Header(filter, "salesOrders", format, "Listado de pedidos", "portrait", true),
            [Text("document", "Documento"), Date("date", "Fecha"), Text("reference", "Referencia"), Text("customer", "Cliente"),
                Amount("total", "Neto", true)],
            rows.Select(row => (string.Empty, Row(row.RawStatus != 0, ("document", row.Number), ("date", row.Date),
                ("reference", row.Reference), ("customer", row.PartyName), ("total", row.Total)))),
            [new("Cantidad de registros", active.Length, "integer"),
                new("Total contado", active.Where(row => row.TypeCode == 0).Sum(row => row.Total)),
                new("Total crédito", active.Where(row => row.TypeCode == 1).Sum(row => row.Total))]));
    }

    // -----------------------------------------------------------------------------------------
    // Ayudas
    // -----------------------------------------------------------------------------------------
    private static IReadOnlyList<InventoryReportSummaryItem> SalesSummary(InventorySaleRow[] sales)
    {
        var active = sales.Where(sale => sale.RawStatus == 0).ToArray();
        var collected = active.Sum(sale => sale.Cash + sale.Check + sale.Card + sale.Transfer + sale.Voucher);
        return
        [
            new("Facturas activas", active.Length, "integer"), new("Facturas nulas", sales.Length - active.Length, "integer"),
            new("Total gravado", active.Sum(sale => sale.Taxed)), new("Total exento", active.Sum(sale => sale.Exempt)),
            new("Gravado especial", active.Sum(sale => sale.TaxedSpecial)), new("Total itbis", active.Sum(sale => sale.Itbis)),
            new("Total", active.Sum(sale => sale.Total)),
            new("Total contado", active.Where(sale => sale.SaleType == 0).Sum(sale => sale.Total)),
            new("Total crédito", active.Where(sale => sale.SaleType == 1).Sum(sale => sale.Total)),
            new("Efectivo", active.Sum(sale => sale.Cash)), new("Cheque", active.Sum(sale => sale.Check)),
            new("Tarjeta", active.Sum(sale => sale.Card)), new("Transferencia", active.Sum(sale => sale.Transfer)),
            new("Nota de crédito / voucher", active.Sum(sale => sale.Voucher)), new("Total cobrado", collected),
        ];
    }

    private static InventoryReportSummaryItem[] CountSummary(int active, int cancelled, string noun) =>
        [new($"{noun} activas", active, "integer"), new($"{noun} nulas", cancelled, "integer")];

    private static string CustomerGroup(InventorySaleRow sale)
    {
        var contact = string.Join(" · ", new[] { sale.CustomerAddress, sale.CustomerPhone.Length > 0 ? $"Tel. {sale.CustomerPhone}" : "" }
            .Where(part => part.Length > 0));
        return contact.Length > 0 ? $"[{sale.CustomerId}] {sale.CustomerName} — {contact}" : $"[{sale.CustomerId}] {sale.CustomerName}";
    }

    private static string RouteGroup(InventorySaleRow sale) =>
        sale.RouteId == 0 ? "Sin ruta" : $"{sale.RouteSeller} [{sale.RouteId}] {sale.RouteName}".Trim();

    private static string OrderGroup(InventoryLineRow line) =>
        $"Orden {line.Number} · {DateText(line.Date)} · {line.PartyName}{(line.PartyRnc.Length > 0 ? $" (RNC {line.PartyRnc})" : string.Empty)}"
        + $"{(line.Reference.Length > 0 ? $" · Ref. {line.Reference}" : string.Empty)}{(line.Comment.Length > 0 ? $" · {line.Comment}" : string.Empty)}"
        + (line.RawStatus != 0 ? " · NULO" : string.Empty);

    private static string GroupName(int code, string name) => name.Length > 0 ? name : $"Código {code}";

    private static decimal Margin(decimal profit, decimal cost) => cost == 0 ? 0m : Math.Round(profit / cost * 100m, 2);

    private static decimal AveragePrice(InventoryProductSalesRow row) => row.Quantity == 0 ? 0m : Math.Round(row.Amount / row.Quantity, 2);

    internal static string CashTypeName(int type) => type switch
    {
        0 => "Contado",
        1 => "Crédito",
        2 => "Recibo ingreso",
        4 => "Otro ingreso",
        5 => "Cobro adelantado",
        8 => "Recibo egreso",
        9 => "Devolución",
        _ => $"Tipo {type}"
    };

    private static string DayName(DateTime? date) => date is { } value
        ? Spanish.TextInfo.ToTitleCase(Spanish.DateTimeFormat.GetDayName(value.DayOfWeek)) : string.Empty;

    private static string MonthName(DateTime? date) => date is { } value
        ? $"{Spanish.TextInfo.ToTitleCase(Spanish.DateTimeFormat.GetMonthName(value.Month))} del {value.Year.ToString(CultureInfo.InvariantCulture)}"
        : string.Empty;

    private static string? Resolve(InventoryReportFilter filter, IReadOnlyList<string> formats)
    {
        var format = string.IsNullOrEmpty(filter.Format) ? formats[0] : filter.Format;
        return formats.Contains(format, StringComparer.Ordinal) ? format : null;
    }

    private ReportHeader Header(InventoryReportFilter filter, string report, string format, string title, string orientation, bool range)
    {
        var criteria = new List<string>();
        if (range && filter.From is { } from && filter.To is { } to) criteria.Add($"Desde {DateText(from)} hasta {DateText(to)}");
        criteria.Add(filter.Status switch
        {
            "active" => "Solo documentos activos",
            "cancelled" => "Solo documentos anulados",
            _ => "Activos y anulados (los anulados no suman)"
        });
        return new(report, format, title, orientation, Now(), criteria);
    }

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;

    private static Result<InventoryReport> Ok(InventoryReport report) => Result<InventoryReport>.Success(report);

    private static Result<InventoryReport> Invalid(string message) =>
        Result<InventoryReport>.Failure(InventoryReportFilter.Invalid(message));

    private static Result<InventoryReport> InvalidRange(int? days = MaximumRangeDays) => Invalid(days is null
        ? "Indique un rango de fechas válido (la fecha inicial no puede ser mayor que la final)."
        : $"Indique un rango de fechas válido de máximo {days} días.");

    private static Result<InventoryReport> TooLarge() => Result<InventoryReport>.Failure(Error.Validation(
        "InventoryReports.ReportTooLarge", $"El reporte supera 10 000 filas. Reduzca el rango de fechas o agregue filtros."));
}
