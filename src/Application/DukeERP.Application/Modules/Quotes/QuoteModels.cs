namespace DukeERP.Application.Modules.Quotes;

public sealed record SaveQuoteCommand
{
    public DateTime? Date { get; init; }
    public string Reference { get; init; } = string.Empty;
    public int CustomerId { get; init; }
    /// <summary>Nombre a mostrar en la cotización; vacío usa el nombre del cliente (útil para el cliente de contado).</summary>
    public string? CustomerName { get; init; }
    public int ConditionId { get; init; }
    public string Comment { get; init; } = string.Empty;
    public IReadOnlyList<SaveQuoteLineCommand> Lines { get; init; } = [];
}

public sealed record SaveQuoteLineCommand
{
    public int ProductId { get; init; }
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal DiscountPercent { get; init; }
}

public sealed record CancelQuoteCommand
{
    public string Reason { get; init; } = string.Empty;
}

/// <summary>Estado de la cotización: Activa (editable), Anulada (nulo = 1) o Facturada (numfac lleno).</summary>
public static class QuoteStatus
{
    public const string Active = "Activa";
    public const string Cancelled = "Anulada";
    public const string Invoiced = "Facturada";
}

public sealed record QuoteDto
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public DateTime DueDate { get; init; }
    public string Reference { get; init; } = string.Empty;
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerTaxId { get; init; } = string.Empty;
    public string CustomerAddress { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public int ConditionId { get; init; }
    public string ConditionName { get; init; } = string.Empty;
    public int SalespersonId { get; init; }
    public string SalespersonName { get; init; } = string.Empty;
    public string Comment { get; init; } = string.Empty;
    public decimal Subtotal { get; init; }
    public decimal Discount { get; init; }
    public decimal Tax { get; init; }
    public decimal Total { get; init; }
    public string Status { get; init; } = QuoteStatus.Active;
    public string InvoiceNumber { get; init; } = string.Empty;
    public bool IsEditable { get; init; }
    public IReadOnlyList<QuoteLineDto> Lines { get; init; } = [];
}

public sealed record QuoteLineDto
{
    public int Order { get; init; }
    public int ProductId { get; init; }
    public string Description { get; init; } = string.Empty;
    public int UnitId { get; init; }
    public string Unit { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal DiscountPercent { get; init; }
    public decimal Discount { get; init; }
    public decimal Tax { get; init; }
    public decimal Amount { get; init; }
}

public sealed record QuoteSummaryDto
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Reference { get; init; } = string.Empty;
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public decimal Total { get; init; }
    public string Status { get; init; } = QuoteStatus.Active;
    public bool IsEditable { get; init; }
}

public sealed record QuoteFormatDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Report { get; init; } = string.Empty;
}
