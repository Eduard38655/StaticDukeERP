using DukeERP.Application.Modules.Common;

namespace DukeERP.Application.Modules.SalesReturns;

public sealed record SalesReturnLineInput(int Order, decimal Quantity);

public sealed record CancelSalesReturnCommand
{
    public DateTime Date { get; init; }
    public string Reason { get; init; } = string.Empty;
}

public sealed record SalesReturnCanceledDto(string Number, string InvoiceNumber, DateTime Date, string Reason);

public sealed record SalesReturnAccountingLineInput(
    string Account,
    decimal Debit,
    decimal Credit,
    int Order);

public sealed record CreateSalesReturnCommand
{
    public string InvoiceNumber { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Comment { get; init; } = string.Empty;
    public bool ReturnTax { get; init; } = true;
    public string RefundMethod { get; init; } = string.Empty;
    public IReadOnlyList<SalesReturnLineInput> Lines { get; init; } = [];
    public IReadOnlyList<SalesReturnAccountingLineInput> AccountingLines { get; init; } = [];
}

public sealed record SalesReturnInvoiceSummaryDto
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Ncf { get; init; } = string.Empty;
    public string ClientName { get; init; } = string.Empty;
    public string ClientTaxId { get; init; } = string.Empty;
    public int InvoiceKind { get; init; }
    public decimal Total { get; init; }
    public decimal ReturnedTotal { get; init; }
}

public sealed record SalesReturnInvoiceLineDto
{
    public int Order { get; init; }
    public int ProductId { get; init; }
    public int UnitId { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public decimal SoldQuantity { get; init; }
    public decimal ReturnedQuantity { get; init; }
    public decimal AvailableQuantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal Discount { get; init; }
    public decimal Tax { get; init; }
    public decimal TaxRate { get; init; }
}

public sealed record SalesReturnInvoiceDto
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Ncf { get; init; } = string.Empty;
    public string ClientName { get; init; } = string.Empty;
    public string ClientTaxId { get; init; } = string.Empty;
    public string ClientAddress { get; init; } = string.Empty;
    public int ClientId { get; init; }
    public int InvoiceKind { get; init; }
    public int SalespersonId { get; init; }
    public decimal Total { get; init; }
    public decimal ReturnedTotal { get; init; }
    public decimal Balance { get; init; }
    public int Branch { get; init; }
    public int Warehouse { get; init; }
    public int Currency { get; init; }
    public decimal ExchangeRate { get; init; }
    public IReadOnlyList<SalesReturnInvoiceLineDto> Lines { get; init; } = [];
}

public sealed record SalesReturnCreatedDto
{
    public string Number { get; init; } = string.Empty;
    public string InvoiceNumber { get; init; } = string.Empty;
    public string Ncf { get; init; } = string.Empty;
    public decimal Subtotal { get; init; }
    public decimal Tax { get; init; }
    public decimal Total { get; init; }
    public string RefundMethod { get; init; } = string.Empty;
}

public sealed record SalesReturnSummaryDto
{
    public bool IsCanceled { get; init; }
    public DateTime? CancellationDate { get; init; }
    public string CancellationReason { get; init; } = string.Empty;
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string InvoiceNumber { get; init; } = string.Empty;
    public string Ncf { get; init; } = string.Empty;
    public string ClientName { get; init; } = string.Empty;
    public decimal Total { get; init; }
    public decimal Tax { get; init; }
    public int InvoiceKind { get; init; }
}

public sealed record SalesReturnPrintLineDto
{
    public string Description { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal Tax { get; init; }
    public decimal Amount { get; init; }
}

public sealed record SalesReturnPrintDto
{
    public bool IsCanceled { get; init; }
    public DateTime? CancellationDate { get; init; }
    public string CancellationReason { get; init; } = string.Empty;
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Ncf { get; init; } = string.Empty;
    public string InvoiceNumber { get; init; } = string.Empty;
    public string InvoiceNcf { get; init; } = string.Empty;
    public string ClientName { get; init; } = string.Empty;
    public string ClientTaxId { get; init; } = string.Empty;
    public string ClientAddress { get; init; } = string.Empty;
    public string Comment { get; init; } = string.Empty;
    public int InvoiceKind { get; init; }
    public decimal Subtotal { get; init; }
    public decimal Tax { get; init; }
    public decimal Total { get; init; }
    public decimal CashAmount { get; init; }
    public decimal VoucherAmount { get; init; }
    public decimal CreditAmount { get; init; }
    public IReadOnlyList<SalesReturnPrintLineDto> Lines { get; init; } = [];
}
