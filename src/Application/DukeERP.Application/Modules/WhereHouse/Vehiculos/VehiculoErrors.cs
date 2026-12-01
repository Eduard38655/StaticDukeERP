using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.WhereHouse.Vehiculos;

public static class VehiculoErrors
{
    public static Error PlateRequired { get; } = Error.Validation(
        "Vehiculo.PlateRequired", "La placa del vehículo es obligatoria.");

    public static Error PlateTooLong { get; } = Error.Validation(
        "Vehiculo.PlateTooLong", "La placa no puede exceder 10 caracteres.");

    public static Error DescriptionTooLong { get; } = Error.Validation(
        "Vehiculo.DescriptionTooLong", "La descripción no puede exceder 140 caracteres.");

    public static Error InvalidReference { get; } = Error.Validation(
        "Vehiculo.InvalidReference", "La marca, modelo, color o cliente seleccionado no es válido.");

    public static Error InvalidYear { get; } = Error.Validation(
        "Vehiculo.InvalidYear", "El año del vehículo debe estar entre 1900 y 2100.");

    public static Error InvalidStatus { get; } = Error.Validation(
        "Vehiculo.InvalidStatus", "El estado nulo debe ser 0 o 1.");

    public static Error InvalidNumber { get; } = Error.Validation(
        "Vehiculo.InvalidNumber", "Los kilómetros, tiempos y alertas no pueden ser negativos.");

    public static Error InvalidChangeSchedule { get; } = Error.Validation(
        "Vehiculo.InvalidChangeSchedule", "Selecciona «Cambios cada» y «Tiempo» de la lista.");

    public static Error DuplicatePlate { get; } = Error.Conflict(
        "Vehiculo.DuplicatePlate", "Ya existe un vehículo activo con esa placa.");

    public static Error NotFound(int vehicleId) => Error.NotFound(
        "Vehiculo.NotFound", $"No existe el vehículo con código {vehicleId}.");

    public static Error MaintenanceInvalidYearRange { get; } = Error.Validation(
        "MantenimientoVehiculo.InvalidYearRange", "El año inicial no puede ser mayor que el año final.");

    public static Error MaintenanceInvalidQuantity { get; } = Error.Validation(
        "MantenimientoVehiculo.InvalidQuantity", "La cantidad debe ser mayor que cero.");

    public static Error MaintenanceInvalidCategory { get; } = Error.Validation(
        "MantenimientoVehiculo.InvalidCategory", "La categoría de mantenimiento no es válida.");

    public static Error MaintenanceReferenceNotFound { get; } = Error.NotFound(
        "MantenimientoVehiculo.ReferenceNotFound", "El modelo, producto o departamento no existe o está inactivo.");

    public static Error MaintenanceDuplicate { get; } = Error.Conflict(
        "MantenimientoVehiculo.Duplicate", "Ya existe esa compatibilidad para el modelo, años y producto indicados.");

    public static Error MaintenanceNotFound { get; } = Error.NotFound(
        "MantenimientoVehiculo.NotFound", "No existe la compatibilidad indicada.");

    public static Error CycleDescriptionRequired { get; } = Error.Validation(
        "CicloCambio.DescriptionRequired", "La descripción del ciclo es obligatoria.");

    public static Error CycleDescriptionTooLong { get; } = Error.Validation(
        "CicloCambio.DescriptionTooLong", "La descripción del ciclo no puede exceder 140 caracteres.");

    public static Error CycleInvalidNumber { get; } = Error.Validation(
        "CicloCambio.InvalidNumber", "Los kilómetros, millas y tiempo no pueden ser negativos.");

    public static Error CycleInvalidStatus { get; } = Error.Validation(
        "CicloCambio.InvalidStatus", "El estado nulo debe ser 0 o 1.");

    public static Error CycleDuplicateDescription { get; } = Error.Conflict(
        "CicloCambio.DuplicateDescription", "Ya existe un ciclo con esa descripción.");

    public static Error CycleNotFound(int cycleId) => Error.NotFound(
        "CicloCambio.NotFound", $"No existe el ciclo de cambio con código {cycleId}.");
}
