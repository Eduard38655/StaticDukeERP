using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.SalesOrders;

public static class SalesOrderErrors
{
    public static readonly Error CustomerRequired = Error.Validation(
        "SalesOrder.CustomerRequired",
        "Selecciona el cliente del pedido.");

    public static readonly Error ConditionRequired = Error.Validation(
        "SalesOrder.ConditionRequired",
        "Selecciona la condición de pago del pedido.");

    public static readonly Error LinesRequired = Error.Validation(
        "SalesOrder.LinesRequired",
        "Agrega al menos un producto al pedido.");

    public static readonly Error InvalidLine = Error.Validation(
        "SalesOrder.InvalidLine",
        "Cada producto debe aparecer una sola vez, con cantidad mayor que cero, precio válido y descuento entre 0 y 100. Cantidad, precio y descuento admiten hasta dos decimales.");

    public static readonly Error InvalidHeader = Error.Validation(
        "SalesOrder.InvalidHeader",
        "La referencia admite hasta 15 caracteres, el nombre hasta 100 y el comentario hasta 200.");

    public static readonly Error InvalidReference = Error.Validation(
        "SalesOrder.InvalidReference",
        "El cliente, la condición o algún producto seleccionado ya no está disponible.");

    public static readonly Error SalespersonMissing = Error.Validation(
        "SalesOrder.SalespersonMissing",
        "El cliente seleccionado no tiene un vendedor asignado. Asígnale uno en el registro de clientes.");

    public static readonly Error ReasonRequired = Error.Validation(
        "SalesOrder.ReasonRequired",
        "Escribe el motivo de la anulación (hasta 100 caracteres).");

    public static readonly Error UserRequired = Error.Validation(
        "SalesOrder.UserRequired",
        "No se pudo identificar el usuario que realiza la operación.");

    public static Error NotEditable(string number) => Error.Conflict(
        "SalesOrder.NotEditable",
        $"El pedido {number} ya fue procesado o anulado y no se puede modificar.");

    public static Error NotFound(string number) => Error.NotFound(
        "SalesOrder.NotFound",
        $"No se encontró el pedido {number}.");

    public static Error ProcedureFailed(string message) => Error.Failure(
        "SalesOrder.ProcedureFailed",
        string.IsNullOrWhiteSpace(message) ? "No se pudo procesar el pedido." : message);
}
