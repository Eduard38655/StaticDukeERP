using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.MarcaVehiculo;

public static class MarcaVehiculoErrors
{
    public static Error DescriptionRequired { get; } = Error.Validation(
        "MarcaVehiculo.DescriptionRequired",
        "La descripción de la marca de vehículo es obligatoria.");

    public static Error DescriptionTooLong { get; } = Error.Validation(
        "MarcaVehiculo.DescriptionTooLong",
        "La descripción no puede exceder 100 caracteres.");

    public static Error InvalidStatus { get; } = Error.Validation(
        "MarcaVehiculo.InvalidStatus",
        "El estado nulo debe ser 0 o 1.");

    public static Error DuplicateDescription { get; } = Error.Conflict(
        "MarcaVehiculo.DuplicateDescription",
        "Ya existe una marca de vehículo con esa descripción.");

    public static Error NotFound(int marcaId) => Error.NotFound(
        "MarcaVehiculo.NotFound",
        $"No existe la marca de vehículo con código {marcaId}.");
}
