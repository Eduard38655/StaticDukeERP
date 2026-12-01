using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.SalesReturns;

public static class SalesReturnErrors
{
    public static readonly Error InvalidCancellation = Error.Validation(
        "SalesReturn.InvalidCancellation",
        "Indica una fecha válida y un motivo de anulación de hasta 70 caracteres.");

    public static readonly Error AlreadyCanceled = Error.Conflict(
        "SalesReturn.AlreadyCanceled",
        "Esta devolución ya está anulada.");

    public static readonly Error CannotCancel = Error.Conflict(
        "SalesReturn.CannotCancel",
        "Los renglones de la devolución no coinciden con la factura o sus cantidades acumuladas. Requiere revisión antes de anular.");

    public static readonly Error QuantityPrecision = Error.Validation(
        "SalesReturn.QuantityPrecision",
        "Las cantidades a devolver admiten hasta dos decimales.");

    public static Error InvoiceNotFound(string number) => Error.NotFound(
        "SalesReturn.InvoiceNotFound",
        $"No se encontró la factura {number}.");

    public static Error ReturnNotFound(string number) => Error.NotFound(
        "SalesReturn.NotFound",
        $"No se encontró la devolución {number}.");

    public static readonly Error InvalidInvoice = Error.Validation(
        "SalesReturn.InvalidInvoice",
        "Selecciona una factura válida y activa.");

    public static readonly Error LinesRequired = Error.Validation(
        "SalesReturn.LinesRequired",
        "Agrega al menos un artículo con cantidad a devolver.");

    public static readonly Error InvalidLines = Error.Validation(
        "SalesReturn.InvalidLines",
        "Las cantidades deben ser positivas y cada artículo puede aparecer una sola vez.");

    public static readonly Error QuantityUnavailable = Error.Conflict(
        "SalesReturn.QuantityUnavailable",
        "La cantidad solicitada supera lo que queda disponible para devolver en la factura.");

    public static readonly Error InvalidRefundMethod = Error.Validation(
        "SalesReturn.InvalidRefundMethod",
        "La forma de acreditación no corresponde al tipo de factura.");

    public static readonly Error AccountingNotBalanced = Error.Validation(
        "SalesReturn.AccountingNotBalanced",
        "El asiento contable debe tener débitos y créditos iguales y mayores que cero.");

    public static readonly Error AccountingAccountInvalid = Error.Validation(
        "SalesReturn.AccountingAccountInvalid",
        "Una o más cuentas del asiento no existen o están inactivas.");

    public static readonly Error InvalidContext = Error.Validation(
        "SalesReturn.InvalidContext",
        "El usuario o la sucursal del contexto operativo no son válidos.");

    public static Error ProcedureFailed(string message) => Error.Failure(
        "SalesReturn.ProcedureFailed",
        string.IsNullOrWhiteSpace(message) ? "No se pudo procesar la devolución." : message);
}
