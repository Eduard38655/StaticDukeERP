using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.Quotes;

public static class QuoteErrors
{
    public static readonly Error CustomerRequired = Error.Validation(
        "Quote.CustomerRequired",
        "Selecciona el cliente de la cotización.");

    public static readonly Error ConditionRequired = Error.Validation(
        "Quote.ConditionRequired",
        "Selecciona la condición de pago de la cotización.");

    public static readonly Error LinesRequired = Error.Validation(
        "Quote.LinesRequired",
        "Agrega al menos un producto a la cotización.");

    public static readonly Error InvalidLine = Error.Validation(
        "Quote.InvalidLine",
        "Cada producto debe aparecer una sola vez, con cantidad mayor que cero, precio válido y descuento entre 0 y 100. Cantidad, precio y descuento admiten hasta dos decimales.");

    public static readonly Error InvalidHeader = Error.Validation(
        "Quote.InvalidHeader",
        "La referencia admite hasta 15 caracteres y el comentario hasta 200.");

    public static readonly Error InvalidReference = Error.Validation(
        "Quote.InvalidReference",
        "El cliente, la condición o algún producto seleccionado ya no está disponible.");

    public static readonly Error SalespersonMissing = Error.Validation(
        "Quote.SalespersonMissing",
        "El cliente seleccionado no tiene un vendedor asignado. Asígnale uno en el registro de clientes.");

    public static readonly Error ReasonRequired = Error.Validation(
        "Quote.ReasonRequired",
        "Escribe el motivo de la anulación (hasta 100 caracteres).");

    public static readonly Error UserRequired = Error.Validation(
        "Quote.UserRequired",
        "No se pudo identificar el usuario que realiza la operación.");

    public static Error NotEditable(string number) => Error.Conflict(
        "Quote.NotEditable",
        $"La cotización {number} ya fue facturada o anulada y no se puede modificar.");

    public static Error NotFound(string number) => Error.NotFound(
        "Quote.NotFound",
        $"No se encontró la cotización {number}.");

    public static Error ProcedureFailed(string message) => Error.Failure(
        "Quote.ProcedureFailed",
        string.IsNullOrWhiteSpace(message) ? "No se pudo procesar la cotización." : message);
}
