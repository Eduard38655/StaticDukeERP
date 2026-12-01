using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Invoices;

/// <summary>Documentos de origen que dbo.pa_inv_ventas_villa_lubri sabe marcar como facturados.</summary>
public static class InvoiceSourceTypes
{
    public const string Quote = "cotizacion";
    public const string SalesOrder = "pedido";

    public static bool IsValid(string? value) => value is Quote or SalesOrder;
}

public sealed record InvoiceDocumentLineDto(
    int ProductId,
    string Description,
    string Unit,
    bool Taxable,
    decimal Stock,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent);

/// <summary>Cotización o pedido cargado para facturarlo (programa 7).</summary>
public sealed record InvoiceSourceDto
{
    public string Type { get; init; } = string.Empty;
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public int SalespersonId { get; init; }

    /// <summary>0 = contado, 1 = crédito (tipcot/tipped).</summary>
    public int InvoiceKind { get; init; }

    public string Comment { get; init; } = string.Empty;
    public decimal Total { get; init; }
    public bool IsInvoiceable { get; init; }
    public string? Reason { get; init; }
    public IReadOnlyList<InvoiceDocumentLineDto> Lines { get; init; } = [];
}

/// <summary>Factura general a crear a partir de una cotización o un pedido; el procedimiento marca el origen.</summary>
public sealed record ConvertToInvoiceCommand
{
    public string SourceType { get; init; } = string.Empty;
    public string SourceNumber { get; init; } = string.Empty;
    public CreateGeneralInvoiceCommand? Invoice { get; init; }
}

/// <summary>Factura emitida cargada para modificarla con dbo.pa_inv_factura (Proceso = MODIFICAR).</summary>
public sealed record EditableInvoiceDto
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string Rnc { get; init; } = string.Empty;
    public string Ncf { get; init; } = string.Empty;

    /// <summary>Tipo e-NCF deducido del comprobante (31, 32, 44…); vacío para ventas sin NCF.</summary>
    public string NcfType { get; init; } = string.Empty;

    public int InvoiceKind { get; init; }
    public int SalespersonId { get; init; }
    public DateTime? DueDate { get; init; }
    public string Comment { get; init; } = string.Empty;
    public decimal Total { get; init; }
    public bool CustomerTaxExempt { get; init; }

    /// <summary>Crédito disponible contando que la CxC actual de esta factura se reemplaza.</summary>
    public decimal AvailableCredit { get; init; }

    public bool IsEditable { get; init; }
    public IReadOnlyList<string> Reasons { get; init; } = [];
    public IReadOnlyList<InvoiceDocumentLineDto> Lines { get; init; } = [];
}

/// <summary>
/// Cambios admitidos al modificar una factura: vendedor, vencimiento, comentario, pagos y productos.
/// Cliente, comprobante, condición, fecha y número se conservan (el SP no regenera NCF ni secuencia).
/// </summary>
public sealed record ModifyInvoiceCommand
{
    /// <summary>Total leído al cargar la factura; si cambió entretanto se rechaza (409).</summary>
    public decimal OriginalTotal { get; init; }

    public int SalespersonId { get; init; }
    public DateTime? DueDate { get; init; }
    public string Comment { get; init; } = string.Empty;
    public IReadOnlyList<InvoicePaymentInput> Payments { get; init; } = [];
    public IReadOnlyList<CreateInvoiceLineInput> Lines { get; init; } = [];
}

public interface IInvoiceEditing
{
    Task<Result<InvoiceSourceDto>> GetSourceAsync(string type, string number, CancellationToken cancellationToken = default);

    Task<Result<InvoiceCreatedDto>> ConvertAsync(ConvertToInvoiceCommand command, CancellationToken cancellationToken = default);

    Task<Result<EditableInvoiceDto>> GetEditableAsync(string number, CancellationToken cancellationToken = default);

    Task<Result<InvoiceCreatedDto>> ModifyAsync(string number, ModifyInvoiceCommand command, CancellationToken cancellationToken = default);
}

public static class InvoiceEditErrors
{
    public static readonly Error InvalidSourceType = Error.Validation("Invoice.InvalidSourceType", "El documento de origen debe ser una cotización o un pedido.");
    public static readonly Error InvalidNumber = Error.Validation("Invoice.InvalidNumber", "El número de documento no es válido.");
    public static readonly Error InvoiceRequired = Error.Validation("Invoice.InvoiceRequired", "Indique los datos de la factura.");
    public static readonly Error SourceCustomerMismatch = Error.Validation("Invoice.SourceCustomerMismatch", "La factura debe emitirse al mismo cliente del documento de origen.");
    public static readonly Error Changed = Error.Conflict("Invoice.Changed", "La factura cambió desde que se cargó. Vuelva a abrirla antes de modificarla.");
    public static readonly Error DuplicateNumber = Error.Conflict("Invoice.DuplicateNumber", "Existe más de un documento con ese número; no se puede procesar.");
    public static readonly Error DueDateBeforeInvoice = Error.Validation("Invoice.DueDateBeforeInvoice", "El vencimiento no puede ser anterior a la fecha de la factura.");

    public static Error SourceNotFound(string type, string number) => Error.NotFound("Invoice.SourceNotFound",
        $"No se encontró {(type == InvoiceSourceTypes.Quote ? "la cotización" : "el pedido")} {number}.");

    public static Error SourceNotInvoiceable(string reason) => Error.Conflict("Invoice.SourceNotInvoiceable", reason);

    public static Error NotEditable(string reason) => Error.Conflict("Invoice.NotEditable", reason);

    public static Error Rejected(string message) => Error.Conflict("Invoice.Rejected",
        string.IsNullOrWhiteSpace(message) ? "El procedimiento rechazó la operación." : message.Trim());

    public static readonly Error ProcedureFailed = Error.Failure("Invoice.ModifyFailed",
        "No se pudo modificar la factura. No se aplicó ningún cambio; revise la factura antes de reintentar.");
}
