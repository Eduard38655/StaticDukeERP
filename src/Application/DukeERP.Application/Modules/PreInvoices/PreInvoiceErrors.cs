using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.PreInvoices;

public static class PreInvoiceErrors
{
    public static readonly Error InvalidCreator = Error.Validation(
        "PreInvoice.InvalidCreator",
        "No se pudo identificar el usuario que crea la pre-factura.");

    public static readonly Error WebTrackingUnavailable = Error.Unavailable(
        "PreInvoice.WebTrackingUnavailable",
        "El registro de prefacturas web no está disponible. Aplica el script de instalación antes de guardar.");

    public static readonly Error VehicleRequired = Error.Validation(
        "PreInvoice.VehicleRequired",
        "Selecciona un vehículo para crear la pre-factura.");

    public static readonly Error LinesRequired = Error.Validation(
        "PreInvoice.LinesRequired",
        "Agrega al menos un producto a la pre-factura.");

    public static readonly Error InvalidLine = Error.Validation(
        "PreInvoice.InvalidLine",
        "Cada producto debe tener una cantidad y un precio válidos, con descuento entre 0 y 100.");

    public static readonly Error InvalidMileage = Error.Validation(
        "PreInvoice.InvalidMileage",
        "El kilometraje no puede ser negativo.");

    public static readonly Error InvalidChangeSchedule = Error.Validation(
        "PreInvoice.InvalidChangeSchedule",
        "Selecciona «Cambios cada» y «Tiempo» de la lista.");

    public static readonly Error InvalidReference = Error.Validation(
        "PreInvoice.InvalidReference",
        "El vehículo, cliente, producto o empleado seleccionado ya no está disponible.");

    public static Error NotEditable(int number) => Error.Conflict(
        "PreInvoice.NotEditable",
        $"La pre-factura {number} ya fue facturada, cerrada o anulada y no se puede editar.");

    public static readonly Error InvalidUser = Error.Validation(
        "PreInvoice.InvalidUser", "No se pudo identificar el usuario que cierra la pre-factura.");

    public static Error DuplicateNumber(int number) => Error.Conflict(
        "PreInvoice.DuplicateNumber", $"El número {number} está duplicado. Revisa los registros antes de continuar.");

    public static Error CannotClose(int number) => Error.Conflict(
        "PreInvoice.CannotClose", $"La pre-factura {number} ya fue facturada o anulada y no se puede cerrar.");

    public static Error NotFound(int number) => Error.NotFound(
        "PreInvoice.NotFound",
        $"No se encontró la pre-factura {number}.");

    public static Error HistoryInvoiceNotFound(string invoiceNumber) => Error.NotFound(
        "PreInvoice.HistoryInvoiceNotFound",
        $"No se encontró la factura {invoiceNumber} en el historial.");
}
