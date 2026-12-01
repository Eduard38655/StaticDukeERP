using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.Color;

public static class ColorErrors
{
    public static Error DescriptionRequired { get; } = Error.Validation(
        "Color.DescriptionRequired",
        "La descripción del color es obligatoria.");

    public static Error DescriptionTooLong { get; } = Error.Validation(
        "Color.DescriptionTooLong",
        "La descripción del color no puede exceder 100 caracteres.");

    public static Error InvalidStatus { get; } = Error.Validation(
        "Color.InvalidStatus",
        "El estado nulo debe ser 0 o 1.");

    public static Error DuplicateDescription { get; } = Error.Conflict(
        "Color.DuplicateDescription",
        "Ya existe un color con esa descripción.");

    public static Error NotFound(int colorId) => Error.NotFound(
        "Color.NotFound",
        $"No existe el color con código {colorId}.");
}
