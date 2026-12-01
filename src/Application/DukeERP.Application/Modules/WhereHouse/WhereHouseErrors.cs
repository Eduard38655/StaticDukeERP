using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.WhereHouse;

public static class WhereHouseErrors
{
    public static Error DescriptionRequired { get; } = Error.Validation(
        "WhereHouse.DescriptionRequired",
        "La descripción del almacén es obligatoria.");

    public static Error DescriptionTooLong { get; } = Error.Validation(
        "WhereHouse.DescriptionTooLong",
        "La descripción del almacén no puede exceder 50 caracteres.");

    public static Error InvalidStatus { get; } = Error.Validation(
        "WhereHouse.InvalidStatus",
        "El estado nulo debe ser 0 o 1.");

    public static Error DuplicateDescription { get; } = Error.Conflict(
        "WhereHouse.DuplicateDescription",
        "Ya existe un almacén con esa descripción.");

    public static Error NotFound(int almacenId) => Error.NotFound(
        "WhereHouse.NotFound",
        $"No existe el almacén con código {almacenId}.");
}
