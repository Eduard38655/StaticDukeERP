using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.Suplidores;

public static class SuplidorErrors
{
    public static Error NameRequired { get; } = Error.Validation(
        "Suplidor.NameRequired", "El nombre del suplidor es obligatorio.");

    public static Error FieldTooLong { get; } = Error.Validation(
        "Suplidor.FieldTooLong", "Uno o más campos exceden la longitud permitida.");

    public static Error InvalidEmail { get; } = Error.Validation(
        "Suplidor.InvalidEmail", "El correo electrónico del suplidor no es válido.");

    public static Error InvalidStatus { get; } = Error.Validation(
        "Suplidor.InvalidStatus", "El estado debe ser activo o inactivo.");

    public static Error InvalidReference { get; } = Error.Validation(
        "Suplidor.InvalidReference", "Una ciudad, tipo, concepto, gasto, retención o cuenta seleccionada no es válida.");

    public static Error DuplicateRnc { get; } = Error.Conflict(
        "Suplidor.DuplicateRnc", "Ya existe un suplidor activo con ese RNC o cédula.");

    public static Error NotFound(int supplierId) => Error.NotFound(
        "Suplidor.NotFound", $"No existe el suplidor con código {supplierId}.");
}
