using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.InventoryAdjustments;

public static class AdjustmentErrors
{
    public static Error InvalidRequest { get; } = Error.Validation("Adjustment.InvalidRequest", "Revisa fecha, tipo, almacén, comentario (100 caracteres), referencia (15) y renglones. Las cantidades y precios admiten dos decimales y el total debe ser positivo.");
    public static Error InvalidContext { get; } = Error.Validation("Adjustment.InvalidContext", "El contexto de usuario o sucursal no es válido para el procedimiento legacy.");
    public static Error InvalidCatalog { get; } = Error.Validation("Adjustment.InvalidCatalog", "El producto, tipo, almacén o unidad no está activo. Solo se admiten unidades con factor 1.");
    public static Error InsufficientStock { get; } = Error.Conflict("Adjustment.InsufficientStock", "La cantidad supera la existencia disponible en el almacén.");
    public static Error StockNeedsReview { get; } = Error.Conflict("Adjustment.StockNeedsReview", "El último movimiento está anulado o pendiente de recálculo; revisa el inventario antes de procesar.");
    public static Error AlreadyCanceled { get; } = Error.Conflict("Adjustment.AlreadyCanceled", "Este ajuste ya está cancelado.");
    public static Error CancellationDisabled { get; } = Error.Unavailable("Adjustment.CancellationDisabled", "La cancelación estará disponible después de aplicar y verificar la corrección SQL.");
    public static Error NotFound(string number) => Error.NotFound("Adjustment.NotFound", $"No existe el ajuste {number}.");
    public static Error ProcedureFailed(string message) => Error.Conflict("Adjustment.ProcedureFailed", message);
}
