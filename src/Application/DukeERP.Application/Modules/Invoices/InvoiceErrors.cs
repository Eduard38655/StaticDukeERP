using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.Invoices;

public static class InvoiceErrors
{
    public static readonly Error CustomerRequired = Error.Validation("Invoice.CustomerRequired", "Selecciona un cliente activo para facturar.");
    public static readonly Error InvalidOperator = Error.Validation("Invoice.InvalidOperator", "La sesión debe tener usuario y sucursal válidos.");
    public static readonly Error InsufficientStock = Error.Conflict("Invoice.InsufficientStock", "La cantidad solicitada supera la existencia disponible de un producto.");
    public static readonly Error InsufficientCredit = Error.Validation("Invoice.InsufficientCredit", "El crédito disponible no cubre el total. Revisa el límite del cliente o factura de contado.");
    public static readonly Error PartialCreditPayment = Error.Validation("Invoice.PartialCreditPayment", "La factura a crédito se registra completa en CxC; no admite pagos iniciales en este proceso.");
    public static readonly Error InvalidTotal = Error.Validation("Invoice.InvalidTotal", "El total debe ser mayor que cero y los importes deben caber en los campos de la factura.");
    public static readonly Error InvalidComment = Error.Validation("Invoice.InvalidComment", "El comentario no puede superar 200 caracteres.");

    public static readonly Error PreInvoiceRequired = Error.Validation(
        "Invoice.PreInvoiceRequired",
        "Selecciona la pre-factura que se va a convertir en factura.");

    public static Error PreInvoiceNotFound(int number) => Error.NotFound(
        "Invoice.PreInvoiceNotFound",
        $"No se encontró la pre-factura {number}.");

    public static Error PreInvoiceNotEditable(int number) => Error.Conflict(
        "Invoice.PreInvoiceNotEditable",
        $"La pre-factura {number} ya fue facturada o anulada.");

    public static Error PreInvoiceRequiresConversion(int number) => Error.Conflict(
        "Invoice.PreInvoiceRequiresConversion", $"La pre-factura {number} está cerrada. Usa Convertir a factura para conservar sus datos guardados.");

    public static readonly Error SalespersonRequired = Error.Validation(
        "Invoice.SalespersonRequired",
        "Selecciona el vendedor que atiende la factura.");

    public static readonly Error SalespersonInvalid = Error.Validation(
        "Invoice.SalespersonInvalid",
        "El vendedor seleccionado no existe o está inactivo.");

    public static readonly Error NcfTypeRequired = Error.Validation(
        "Invoice.NcfTypeRequired",
        "Selecciona el tipo de comprobante fiscal (e-NCF).");

    public static readonly Error NcfTypeInvalid = Error.Validation(
        "Invoice.NcfTypeInvalid",
        "El tipo de comprobante fiscal seleccionado no es válido para ventas.");

    public static readonly Error RncRequiredForCreditFiscal = Error.Validation(
        "Invoice.RncRequiredForCreditFiscal",
        "El cliente debe tener un RNC/Cédula válido para este tipo de comprobante.");

    public static readonly Error RncNotFoundInDgii = Error.Validation(
        "Invoice.RncNotFoundInDgii",
        "El RNC/Cédula del cliente no existe en el padrón de la DGII.");

    public static readonly Error InvalidInvoiceKind = Error.Validation(
        "Invoice.InvalidInvoiceKind",
        "El tipo de factura debe ser contado o crédito.");

    public static readonly Error DueDateRequired = Error.Validation(
        "Invoice.DueDateRequired",
        "Especifica la fecha de vencimiento para una factura a crédito.");

    public static readonly Error PaymentsRequired = Error.Validation(
        "Invoice.PaymentsRequired",
        "Especifica cómo se paga la factura de contado.");

    public static readonly Error PaymentMethodInvalid = Error.Validation(
        "Invoice.PaymentMethodInvalid",
        "La forma de pago debe ser Efectivo, Tarjeta o Cheque.");

    public static readonly Error PaymentsDoNotMatchTotal = Error.Validation(
        "Invoice.PaymentsDoNotMatchTotal",
        "La suma de los pagos no coincide con el total de la factura.");

    public static readonly Error CreditTypeMustBeCredit = Error.Validation(
        "Invoice.CreditTypeMustBeCredit",
        "El comprobante tipo 45 requiere una factura a crédito.");

    public static Error ProcedureFailed(string message) => Error.Failure(
        "Invoice.ProcedureFailed",
        string.IsNullOrWhiteSpace(message) ? "No se pudo generar la factura." : message);

    public static Error NotFound(string number) => Error.NotFound(
        "Invoice.NotFound",
        $"No se encontró la factura {number}.");

    public static readonly Error VehicleRequired = Error.Validation(
        "Invoice.VehicleRequired",
        "Selecciona un vehículo para facturar.");

    public static readonly Error LinesRequired = Error.Validation(
        "Invoice.LinesRequired",
        "Agrega al menos un producto a la factura.");

    public static readonly Error InvalidLine = Error.Validation(
        "Invoice.InvalidLine",
        "Cada producto debe tener una cantidad y un precio válidos, con descuento entre 0 y 100.");

    public static readonly Error InvalidMileage = Error.Validation(
        "Invoice.InvalidMileage",
        "El kilometraje no puede ser negativo.");

    public static readonly Error InvalidChangeSchedule = Error.Validation(
        "Invoice.InvalidChangeSchedule",
        "Selecciona «Cambios cada» y «Tiempo» de la lista.");

    public static readonly Error ProvisionalCustomerCredit = Error.Validation(
        "Invoice.ProvisionalCustomerCredit",
        "Selecciona un cliente identificado para facturar a credito.");

    public static readonly Error InvalidReference = Error.Validation(
        "Invoice.InvalidReference",
        "El vehículo, cliente, producto o empleado seleccionado ya no está disponible.");
}
