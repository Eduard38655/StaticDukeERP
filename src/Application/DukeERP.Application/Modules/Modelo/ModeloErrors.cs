using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.Modelo;

public static class ModeloErrors
{
    public static Error BrandRequired { get; } = Error.Validation(
        "Modelo.BrandRequired",
        "La marca del modelo es obligatoria.");

    public static Error BrandNotFound(int brandId) => Error.Validation(
        "Modelo.BrandNotFound",
        $"No existe una marca de vehículo activa con código {brandId}.");

    public static Error DescriptionRequired { get; } = Error.Validation(
        "Modelo.DescriptionRequired",
        "La descripción del modelo es obligatoria.");

    public static Error DescriptionTooLong { get; } = Error.Validation(
        "Modelo.DescriptionTooLong",
        "La descripción del modelo no puede exceder 100 caracteres.");

    public static Error InvalidStatus { get; } = Error.Validation(
        "Modelo.InvalidStatus",
        "El estado nulo debe ser 0 o 1.");

    public static Error DuplicateDescription { get; } = Error.Conflict(
        "Modelo.DuplicateDescription",
        "Ya existe un modelo con esa descripción para la marca seleccionada.");

    public static Error NotFound(int modelId) => Error.NotFound(
        "Modelo.NotFound",
        $"No existe el modelo con código {modelId}.");
}
