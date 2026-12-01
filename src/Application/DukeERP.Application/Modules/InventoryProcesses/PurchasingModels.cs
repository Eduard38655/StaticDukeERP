namespace DukeERP.Application.Modules.InventoryProcesses;

public sealed record SupplierOption(int Id, string Name, string Rnc, int ConditionId, int ExpenseCode, bool IsActive);

public sealed record ProductOption(int Id, string Name, string Reference, string Barcode, decimal Stock, bool Taxed, int BaseUnitId);

/// <summary>Unidad de compra/venta del producto, leída de Duke_Comun.dbo.invdbfproductosunidad.</summary>
public sealed record ProductUnitInfo(
    int ProductId, int UnitId, string UnitName, decimal Factor, decimal Cost, decimal PurchasePrice, decimal SalePrice,
    string ProductName, bool Taxed, bool IsActive);

public sealed record PurchaseLineInput
{
    public int ProductId { get; init; }
    public int UnitId { get; init; }
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal Discount { get; init; }
}

public sealed record PurchaseOrderCommand
{
    public DateOnly Date { get; init; }
    public int SupplierId { get; init; }
    public string Reference { get; init; } = "";
    public string Comment { get; init; } = "";
    public int TaxMode { get; init; } = (int)PurchaseTaxMode.Added;
    public int CurrencyId { get; init; } = 1;
    public decimal Freight { get; init; }
    public IReadOnlyList<PurchaseLineInput> Lines { get; init; } = [];
}

public sealed record PurchaseCommand
{
    public DateOnly Date { get; init; }
    public int SupplierId { get; init; }
    public string SupplierInvoice { get; init; } = "";
    public string Ncf { get; init; } = "";
    public bool GenerateInformalNcf { get; init; }
    public bool Credit { get; init; } = true;
    public DateOnly? DueDate { get; init; }
    public int WarehouseId { get; init; } = 1;
    public int TaxMode { get; init; } = (int)PurchaseTaxMode.Added;
    public int CurrencyId { get; init; } = 1;
    public decimal ExchangeRate { get; init; } = 1;
    public string Comment { get; init; } = "";
    public string? OrderNumber { get; init; }
    public decimal Freight { get; init; }
    public IReadOnlyList<PurchaseLineInput> Lines { get; init; } = [];
}

public sealed record PurchaseReturnLineInput
{
    public int ProductId { get; init; }
    public decimal Quantity { get; init; }
}

public sealed record PurchaseReturnCommand
{
    public DateOnly Date { get; init; }
    public string PurchaseNumber { get; init; } = "";
    public string CreditNoteNcf { get; init; } = "";
    public string Note { get; init; } = "";
    public IReadOnlyList<PurchaseReturnLineInput> Lines { get; init; } = [];
}

public sealed record PurchaseDocumentSaved(string Number, PurchaseTotals Totals, IReadOnlyList<PurchaseLineCalculation> Lines);

public sealed record PurchaseQuote(PurchaseTotals Totals, IReadOnlyList<PurchaseLineCalculation> Lines);

public sealed record StoredOrderLine(
    int Position, int ProductId, int UnitId, string Description, decimal Quantity, decimal UnitPrice, decimal Discount,
    decimal Tax, decimal Amount, decimal Factor, decimal Received);

public sealed record StoredOrder(
    string Number, DateOnly Date, string Reference, int SupplierId, string SupplierName, int TaxMode, int CurrencyId,
    string Comment, decimal Freight, decimal Total, int RawStatus, int OrderStatus, string LinkedPurchase,
    string Processed, int? BranchId, IReadOnlyList<StoredOrderLine> Lines, int HeaderCount);

public sealed record EditablePurchaseOrder(
    string Number, DateOnly Date, string Reference, int SupplierId, string SupplierName, int TaxMode, int CurrencyId,
    string Comment, decimal Freight, decimal Total, int RawStatus, bool CanEdit, bool CanReceive, string? Reason,
    IReadOnlyList<StoredOrderLine> Lines);

public sealed record StoredPurchaseLine(
    int Position, int ProductId, int UnitId, string Description, decimal Quantity, decimal Returned, decimal UnitPrice,
    decimal Discount, decimal TaxRate, decimal Tax, decimal UnitCost, decimal Factor);

public sealed record StoredPurchase(
    string Number, DateOnly Date, int SupplierId, string SupplierName, string Ncf, int TaxMode, int Credit,
    int CurrencyId, decimal ExchangeRate, int WarehouseId, int RawStatus, int? BranchId, decimal Total,
    IReadOnlyList<StoredPurchaseLine> Lines, int HeaderCount);

public sealed record ReturnableLine(
    int ProductId, int UnitId, string Description, decimal Purchased, decimal Returned, decimal Available,
    decimal UnitPrice, decimal TaxRate, decimal UnitCost, bool Unique);

public sealed record ReturnablePurchase(
    string Number, DateOnly Date, int SupplierId, string SupplierName, string Ncf, int TaxMode, bool Credit,
    int CurrencyId, decimal Total, bool CanReturn, string? Reason, IReadOnlyList<ReturnableLine> Lines);

public sealed record CancellationHeader(int Count, int RawStatus, int? BranchId, string Reference);

public enum CancellableDocument
{
    Purchase,
    PurchaseReturn,
    Invoice,
    DeliveryNote,
}

public interface IPurchasingProcessStore
{
    Task<IReadOnlyList<SupplierOption>> SearchSuppliersAsync(string? search, CancellationToken cancellationToken = default);
    Task<SupplierOption?> GetSupplierAsync(int supplierId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductOption>> SearchProductsAsync(string? search, int? warehouseId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductUnitInfo>> GetUnitsAsync(IReadOnlyCollection<int> productIds, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CatalogOption>> GetWarehousesAsync(CancellationToken cancellationToken = default);
    Task<decimal> GetTaxRateAsync(CancellationToken cancellationToken = default);
    Task<StoredOrder?> GetOrderAsync(string number, CancellationToken cancellationToken = default);
    Task<StoredPurchase?> GetPurchaseAsync(string number, CancellationToken cancellationToken = default);
    Task<CancellationHeader?> GetCancellationHeaderAsync(CancellableDocument document, string number, CancellationToken cancellationToken = default);
}
