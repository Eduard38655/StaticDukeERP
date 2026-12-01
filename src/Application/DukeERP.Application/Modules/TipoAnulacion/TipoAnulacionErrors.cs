using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.TipoAnulacion;

public static class TipoAnulacionErrors
{
    public static Error DescriptionRequired { get; } = Error.Validation(
        "TipoAnulacion.DescriptionRequired",
        "La descripción del tipo de anulación es obligatoria.");

    public static Error DescriptionTooLong { get; } = Error.Validation(
        "TipoAnulacion.DescriptionTooLong",
        "La descripción del tipo de anulación no puede exceder 100 caracteres.");

    public static Error InvalidStatus { get; } = Error.Validation(
        "TipoAnulacion.InvalidStatus",
        "El estado nulo debe ser 0 o 1.");

    public static Error DuplicateDescription { get; } = Error.Conflict(
        "TipoAnulacion.DuplicateDescription",
        "Ya existe un tipo de anulación con esa descripción.");

    public static Error NotFound(int codigo) => Error.NotFound(
        "TipoAnulacion.NotFound",
        $"No existe el tipo de anulación con código {codigo}.");
}
