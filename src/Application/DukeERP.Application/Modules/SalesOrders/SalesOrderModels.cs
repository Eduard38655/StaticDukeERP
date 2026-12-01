namespace DukeERP.Application.Modules.SalesOrders;

public sealed record SaveSalesOrderCommand
{
    public DateTime? Date { get; init; }
    public string Reference { get; init; } = string.Empty;
    public int CustomerId { get; init; }
    /// <summary>Nombre a mostrar en el pedido; vacío usa el nombre del cliente (útil para el cliente de contado).</summary>
    public string? CustomerName { get; init; }
    public int ConditionId { get; init; }
    public string Comment { get; init; } = string.Empty;
    public IReadOnlyList<SaveSalesOrderLineCommand> Lines { get; init; } = [];
}

public sealed record SaveSalesOrderLineCommand
{
    public int ProductId { get; init; }
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal DiscountPercent { get; init; }
}

public sealed record CancelSalesOrderCommand
{
    public string Reason { get; init; } = string.Empty;
}

/// <summary>
/// Estado del pedido: Activo (editable), Anulado (nulo = 1) o Procesado (estped lleno con el número
/// de la factura que lo despachó).
/// </summary>
public static class SalesOrderStatus
{
    public const string Active = "Activo";
    public const string Cancelled = "Anulado";
    public const string Processed = "Procesado";
}

public sealed record SalesOrderDto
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
    public int RouteId { get; init; }
    public string RouteName { get; init; } = string.Empty;
    public string Comment { get; init; } = string.Empty;
    public decimal Subtotal { get; init; }
    public decimal Discount { get; init; }
    public decimal Tax { get; init; }
    public decimal Total { get; init; }
    public string Status { get; init; } = SalesOrderStatus.Active;
    public string InvoiceNumber { get; init; } = string.Empty;
    public bool IsEditable { get; init; }
    public IReadOnlyList<SalesOrderLineDto> Lines { get; init; } = [];
}

public sealed record SalesOrderLineDto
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

public sealed record SalesOrderSummaryDto
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Reference { get; init; } = string.Empty;
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public decimal Total { get; init; }
    public string Status { get; init; } = SalesOrderStatus.Active;
    public bool IsEditable { get; init; }
}

public sealed record SalesOrderFormatDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Report { get; init; } = string.Empty;
}

/// <summary>Fila de la consulta de clientes con los datos del panel inferior de la pantalla legacy.</summary>
public sealed record SalesOrderCustomerLookupDto
{
    public int Code { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string Fax { get; init; } = string.Empty;
    public string Mobile { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public int SalespersonId { get; init; }
    public string SalespersonName { get; init; } = string.Empty;
    public int RouteId { get; init; }
    public string RouteName { get; init; } = string.Empty;
    public string TaxId { get; init; } = string.Empty;
    public int ConditionId { get; init; }
    public bool TaxExempt { get; init; }
}
