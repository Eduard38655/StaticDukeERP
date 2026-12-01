using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.InventoryReports;

/// <summary>
/// Filtros compartidos por los reportes del menú legacy «invrep». Cada reporte valida sólo los campos que usa
/// (rango de fechas, fecha de corte, producto, etc.); los demás se ignoran.
/// </summary>
public sealed record InventoryReportFilter
{
    /// <summary>Formato FRX elegido (p. ej. list, byCustomer, summary). Cada reporte define los suyos.</summary>
    public string Format { get; init; } = string.Empty;
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public DateOnly? AsOf { get; init; }
    public int? ProductId { get; init; }
    public int? DepartmentId { get; init; }
    public int? BrandId { get; init; }
    public int? SupplierId { get; init; }
    public int? CustomerId { get; init; }
    public int? SellerId { get; init; }
    public int? RouteId { get; init; }
    public int? WarehouseId { get; init; }
    public int? AdjustmentTypeId { get; init; }
    public int? ListId { get; init; }
    /// <summary>all | active | cancelled (campo nulo). Los anulados se listan pero nunca suman.</summary>
    public string Status { get; init; } = "all";
    /// <summary>all | cash | credit (tipfac/tipped 0 contado, 1 crédito).</summary>
    public string SaleType { get; init; } = "all";
    /// <summary>all | positive | zero | negative | nonPositive | nonZero sobre la existencia del maestro.</summary>
    public string Stock { get; init; } = "all";
    public string? Search { get; init; }
    /// <summary>description | code (productos) o date | document (documentos).</summary>
    public string OrderBy { get; init; } = "default";
    /// <summary>Cantidad de productos en los rankings de «más vendidos».</summary>
    public int Top { get; init; } = 50;
    /// <summary>Operador de existencia de pa_inv_inventario_fecha: all | gt | lt | ge | le | eq | ne.</summary>
    public string StockOperator { get; init; } = "all";
    public decimal StockValue { get; init; }
    public string? PurchaseNumber { get; init; }
    public int Copies { get; init; } = 1;
    public bool IncludeServices { get; init; }
    public bool Purchases { get; init; } = true;
    public bool Sales { get; init; } = true;
    public bool SalesReturns { get; init; } = true;
    public bool PurchaseReturns { get; init; } = true;
    public bool AdjustmentsIn { get; init; } = true;
    public bool AdjustmentsOut { get; init; } = true;

    public static readonly DateOnly MinimumDate = new(1753, 1, 1);

    internal bool IdsValid() => ProductId is null or > 0 && DepartmentId is null or > 0 && BrandId is null or > 0
        && SupplierId is null or > 0 && CustomerId is null or > 0 && SellerId is null or > 0 && RouteId is null or > 0
        && WarehouseId is null or > 0 && AdjustmentTypeId is null or > 0 && ListId is null or > 0
        && Status is "all" or "active" or "cancelled" && SaleType is "all" or "cash" or "credit"
        && Stock is "all" or "positive" or "zero" or "negative" or "nonPositive" or "nonZero"
        && (Search is null || Search.Trim().Length <= 60) && Top is > 0 and <= 1000 && Copies is > 0 and <= 500
        && StockOperator is "all" or "gt" or "lt" or "ge" or "le" or "eq" or "ne"
        && (PurchaseNumber is null || PurchaseNumber.Trim().Length <= 20);

    internal bool RangeValid(int maximumDays) => From is { } from && To is { } to && from >= MinimumDate
        && to < DateOnly.MaxValue && from <= to && to.DayNumber - from.DayNumber < maximumDays;

    public DateTime RangeStart() => (From ?? MinimumDate).ToDateTime(TimeOnly.MinValue);

    /// <summary>Límite exclusivo del rango (día siguiente a <see cref="To"/>) para comparar columnas datetime.</summary>
    public DateTime RangeEnd() => (To ?? DateOnly.FromDateTime(DateTime.Today)).AddDays(1).ToDateTime(TimeOnly.MinValue);

    internal static Error Invalid(string message) => Error.Validation("InventoryReports.InvalidFilter", message);
}

public sealed record InventoryReportOption(int Code, string Description);

public sealed record InventoryReportCatalogs(IReadOnlyList<InventoryReportOption> Almacenes,
    IReadOnlyList<InventoryReportOption> Departamentos, IReadOnlyList<InventoryReportOption> Marcas,
    IReadOnlyList<InventoryReportOption> Suplidores, IReadOnlyList<InventoryReportOption> Vendedores,
    IReadOnlyList<InventoryReportOption> Rutas, IReadOnlyList<InventoryReportOption> TiposAjuste,
    IReadOnlyList<InventoryReportOption> ListasProductos);

public sealed record InventoryReportProductOption(int Code, string Description, string Reference, string Barcode, int RawStatus);

public sealed record InventoryReportCustomerOption(int Code, string Name, string Rnc, int RawStatus);

/// <summary>Columna de un reporte. Kind: text | date | amount | quantity | integer | percent.</summary>
public sealed record InventoryReportColumn(string Key, string Label, string Kind, bool Total = false);

public sealed record InventoryReportSummaryItem(string Label, decimal Value, string Kind = "amount");

public sealed record InventoryReportGroup(string Title, IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    IReadOnlyDictionary<string, decimal> Totals, int ActiveCount, int CancelledCount,
    IReadOnlyList<InventoryReportSummaryItem> Summary);

/// <summary>
/// Resultado tabular común a los reportes de inventario: columnas tomadas del FRX legacy, grupos (bandas de
/// grupo del FRX) con sus subtotales y un resumen final. Las filas anuladas llevan <c>cancelled = true</c> y no suman.
/// </summary>
public sealed record InventoryReport(string Report, string Format, string Title, string Orientation, DateTime GeneratedAt,
    IReadOnlyList<string> Criteria, IReadOnlyList<InventoryReportColumn> Columns, IReadOnlyList<InventoryReportGroup> Groups,
    IReadOnlyDictionary<string, decimal> Totals, IReadOnlyList<InventoryReportSummaryItem> Summary, int RowCount,
    int ActiveCount, int CancelledCount);

public sealed record InventoryLabel(int ProductId, string Description, string Reference, string Barcode, decimal CashPrice,
    decimal CreditPrice, string Unit, int Copies);

public sealed record InventoryLabelsReport(DateTime GeneratedAt, string Source, IReadOnlyList<InventoryLabel> Labels,
    int TotalCopies);

// ---------------------------------------------------------------------------------------------
// Filas que devuelve la infraestructura (Dapper). Valores ya recortados y sin nulos.
// ---------------------------------------------------------------------------------------------

public sealed record InventoryProductRow
{
    public int Code { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public string Barcode { get; init; } = string.Empty;
    public decimal Stock { get; init; }
    public decimal Cost { get; init; }
    public decimal CashPrice { get; init; }
    public decimal CreditPrice { get; init; }
    public decimal SpecialPrice { get; init; }
    public decimal Minimum { get; init; }
    public int DepartmentId { get; init; }
    public string Department { get; init; } = string.Empty;
    public int BrandId { get; init; }
    public string Brand { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public int SupplierId { get; init; }
    public string Supplier { get; init; } = string.Empty;
    public decimal SoldQuantity { get; init; }
    public int RawStatus { get; init; }
}

public sealed record InventorySaleRow
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Reference { get; init; } = string.Empty;
    public string Ncf { get; init; } = string.Empty;
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerAddress { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public string CustomerReference { get; init; } = string.Empty;
    public int SellerId { get; init; }
    public string SellerName { get; init; } = string.Empty;
    public int RouteId { get; init; }
    public string RouteName { get; init; } = string.Empty;
    public string RouteSeller { get; init; } = string.Empty;
    public int SaleType { get; init; }
    public string CurrencyAbbreviation { get; init; } = string.Empty;
    public decimal Subtotal { get; init; }
    public decimal Discount { get; init; }
    public decimal Taxed { get; init; }
    public decimal TaxedSpecial { get; init; }
    public decimal Exempt { get; init; }
    public decimal Itbis { get; init; }
    public decimal Freight { get; init; }
    public decimal Total { get; init; }
    public decimal Cost { get; init; }
    public decimal Cash { get; init; }
    public decimal Check { get; init; }
    public decimal Card { get; init; }
    public decimal Transfer { get; init; }
    public decimal Voucher { get; init; }
    public int RawStatus { get; init; }
}

/// <summary>Agregado de ventas activas por día, mes, tipo de NCF o período de cobro.</summary>
public sealed record InventorySalesAggregateRow
{
    public string Key { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public DateTime? Date { get; init; }
    public int Count { get; init; }
    public decimal Taxed { get; init; }
    public decimal Exempt { get; init; }
    public decimal Freight { get; init; }
    public decimal Itbis { get; init; }
    public decimal Total { get; init; }
    public decimal CashSales { get; init; }
    public decimal CreditSales { get; init; }
    public decimal Cash { get; init; }
    public decimal Check { get; init; }
    public decimal Card { get; init; }
    public decimal Transfer { get; init; }
    public decimal Voucher { get; init; }
}

/// <summary>Línea de documento (venta, devolución, compra, orden) con los datos de su cabecera.</summary>
public sealed record InventoryLineRow
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Reference { get; init; } = string.Empty;
    public int PartyId { get; init; }
    public string PartyName { get; init; } = string.Empty;
    public string PartyRnc { get; init; } = string.Empty;
    public string Comment { get; init; } = string.Empty;
    public int ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string ProductReference { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal Price { get; init; }
    public decimal Discount { get; init; }
    public decimal DiscountPercent { get; init; }
    public decimal Amount { get; init; }
    public decimal Cost { get; init; }
    public bool IsReturn { get; init; }
    public decimal HeaderDiscount { get; init; }
    public decimal HeaderItbis { get; init; }
    public decimal HeaderTotal { get; init; }
    public int RawStatus { get; init; }
}

public sealed record InventoryProductSalesRow
{
    public int ProductId { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public decimal Stock { get; init; }
    public decimal Quantity { get; init; }
    public decimal Amount { get; init; }
    public int Frequency { get; init; }
}

public sealed record InventoryLastSaleRow
{
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string Number { get; init; } = string.Empty;
    public DateTime? Date { get; init; }
    public decimal Total { get; init; }
}

/// <summary>Documento genérico (devoluciones, compras, órdenes, ajustes, cotizaciones, pedidos).</summary>
public sealed record InventoryDocumentRow
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Reference { get; init; } = string.Empty;
    public int PartyId { get; init; }
    public string PartyName { get; init; } = string.Empty;
    public int SellerId { get; init; }
    public int TypeCode { get; init; }
    public string TypeDescription { get; init; } = string.Empty;
    public string Ncf { get; init; } = string.Empty;
    public string ModifiedNcf { get; init; } = string.Empty;
    public string CurrencyAbbreviation { get; init; } = string.Empty;
    public decimal Subtotal { get; init; }
    public decimal Discount { get; init; }
    public decimal Freight { get; init; }
    public decimal Exempt { get; init; }
    public decimal Itbis { get; init; }
    public decimal Total { get; init; }
    public int RawStatus { get; init; }
}

public enum InventoryDocumentKind
{
    SalesReturns,
    Purchases,
    PurchaseReturns,
    PurchaseOrders,
    Adjustments,
    Quotes,
    SalesOrders
}

public enum InventoryLineKind
{
    Sales,
    SalesWithReturns,
    Purchases,
    PurchaseOrders
}

public enum InventorySalesAggregation
{
    Day,
    Month,
    NcfType,
    PaymentPeriod
}

/// <summary>Documento del cuadre diario. TypeCode replica tipfac de INVREPCUADRE001/002.</summary>
public sealed record InventoryCashRow
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Name { get; init; } = string.Empty;
    public int TypeCode { get; init; }
    public string PaymentNote { get; init; } = string.Empty;
    public int ReturnType { get; init; }
    public decimal Total { get; init; }
    public decimal Cash { get; init; }
    public decimal Check { get; init; }
    public decimal Card { get; init; }
    public decimal Transfer { get; init; }
    public decimal Voucher { get; init; }
    public decimal Advance { get; init; }
    public int RawStatus { get; init; }
}

/// <summary>Fila de dbo.pa_inv_inventario_fecha.</summary>
public sealed record InventoryStockRow
{
    public int ProductId { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public int WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal Cost { get; init; }
    public decimal TotalCost { get; init; }
}

/// <summary>Fila de dbo.pa_inv_movimientos_inventario (el balance anterior viene como «Bal. Inicial»).</summary>
public sealed record InventoryMovementRow
{
    public string Document { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public decimal In { get; init; }
    public decimal Out { get; init; }
    public decimal Running { get; init; }
    public decimal Price { get; init; }
    public int ProductId { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public int WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public bool IsOpening { get; init; }
}

public interface IInventoryReportQueries
{
    Task<InventoryReportCatalogs> GetCatalogsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryReportProductOption>> SearchProductsAsync(string search, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryReportCustomerOption>> SearchCustomersAsync(string search, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryProductRow>> GetProductsAsync(InventoryReportFilter filter, bool withSales, bool belowMinimum,
        bool withMinimum, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryProductRow>> GetProductListAsync(int listId, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryLabel>> GetPurchaseLabelsAsync(string purchaseNumber, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventorySaleRow>> GetSalesAsync(InventoryReportFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventorySalesAggregateRow>> GetSalesAggregatesAsync(InventoryReportFilter filter,
        InventorySalesAggregation aggregation, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryLineRow>> GetLinesAsync(InventoryLineKind kind, InventoryReportFilter filter, int limit,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryProductSalesRow>> GetProductSalesAsync(InventoryReportFilter filter, bool zeroStockOnly,
        string orderBy, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryLastSaleRow>> GetLastSalesAsync(InventoryReportFilter filter, int limit,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryDocumentRow>> GetDocumentsAsync(InventoryDocumentKind kind, InventoryReportFilter filter, int limit,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryCashRow>> GetCashDocumentsAsync(InventoryReportFilter filter, int limit,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryStockRow>> GetStockAsOfAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryMovementRow>> GetMovementsAsync(InventoryReportFilter filter, CancellationToken cancellationToken = default);
}
