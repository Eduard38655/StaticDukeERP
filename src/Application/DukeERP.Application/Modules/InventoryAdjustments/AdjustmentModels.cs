namespace DukeERP.Application.Modules.InventoryAdjustments;

public sealed record AdjustmentChoice(int Id, string Name);
public sealed record AdjustmentType(int Id, string Name, int Direction);
public sealed record AdjustmentOptions(
    IReadOnlyList<AdjustmentType> Types,
    IReadOnlyList<AdjustmentChoice> Warehouses,
    bool CancellationEnabled);
public sealed record AdjustmentProduct(int Id, string Name, string Reference, string Barcode, decimal Stock);
public sealed record AdjustmentUnit(int Id, string Name, string Abbreviation, decimal Factor, decimal Cost);
public sealed record AdjustmentLineInput(int ProductId, int UnitId, decimal Quantity, decimal UnitPrice);

public sealed record CreateAdjustmentCommand
{
    public DateTime Date { get; init; }
    public int TypeId { get; init; }
    public int WarehouseId { get; init; }
    public string Comment { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public IReadOnlyList<AdjustmentLineInput> Lines { get; init; } = [];
}

public sealed record CancelAdjustmentCommand
{
    public DateTime Date { get; init; }
    public string Reason { get; init; } = string.Empty;
}

public sealed record AdjustmentCreated(string Number, decimal Total);
public sealed record AdjustmentCanceled(string Number, DateTime Date, string Reason);

public sealed record AdjustmentSummary
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public int TypeId { get; init; }
    public string TypeName { get; init; } = string.Empty;
    public int Direction { get; init; }
    public int WarehouseId { get; init; }
    public string WarehouseName { get; init; } = string.Empty;
    public int Branch { get; init; }
    public string Comment { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public decimal Total { get; init; }
    public bool IsCanceled { get; init; }
    public DateTime? CancellationDate { get; init; }
    public string CancellationReason { get; init; } = string.Empty;
}

public sealed record AdjustmentLine
{
    public int Order { get; init; }
    public int ProductId { get; init; }
    public int UnitId { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal Amount { get; init; }
    public decimal Factor { get; init; }
}

public sealed record AdjustmentDocument(AdjustmentSummary Header, IReadOnlyList<AdjustmentLine> Lines);

public sealed record AdjustmentFilter
{
    public string? Search { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public int? TypeId { get; init; }
    public int? WarehouseId { get; init; }
    public bool? IsCanceled { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}
