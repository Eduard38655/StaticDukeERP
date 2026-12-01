using System.Globalization;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.InventoryProcesses;

public enum ProcedureParameterKind { Text, Date, Whole, Tiny, Xml }

public sealed record ProcedureParameter(string Name, object? Value, ProcedureParameterKind Kind, int Size = 0)
{
    public static ProcedureParameter Text(string name, string value, int size) => new(name, value, ProcedureParameterKind.Text, size);
    public static ProcedureParameter Date(string name, DateOnly value) => new(name, value.ToDateTime(TimeOnly.MinValue), ProcedureParameterKind.Date);
    public static ProcedureParameter WholeNumber(string name, int value) => new(name, value, ProcedureParameterKind.Whole);
    public static ProcedureParameter TinyInt(string name, int value) => new(name, (byte)value, ProcedureParameterKind.Tiny);
    public static ProcedureParameter Xml(string name, string value) => new(name, value, ProcedureParameterKind.Xml);
}

/// <summary>
/// Llamada a un procedimiento legacy existente. Se ejecuta tal cual dentro de una transacción con bloqueo de aplicación.
/// La verificación opcional (SELECT COUNT) debe devolver exactamente 1 para confirmar la operación.
/// </summary>
public sealed record ProcedureCall(
    string Procedure,
    IReadOnlyList<ProcedureParameter> Parameters,
    string LockResource,
    string? VerificationSql = null,
    object? VerificationParameters = null);

/// <summary>Resultado normalizado de los procedimientos legacy (Retorno / cErrorMessage / cErrorNumber).</summary>
public sealed record ProcedureOutcome(string? Number, string? Message, bool TechnicalFailure, bool Verified = true);

public interface IProcedureExecutor
{
    Task<ProcedureOutcome> ExecuteAsync(ProcedureCall call, CancellationToken cancellationToken = default);
}

public sealed record ProcessActor(int UserId, int Branch);

public sealed record CancelDocumentCommand
{
    public DateOnly Date { get; init; }
    public string Reason { get; init; } = "";
    public int CancellationTypeId { get; init; }
}

public sealed record DocumentCanceled(string Number, DateOnly Date, string Reason);

public sealed record CatalogOption(int Id, string Name);

public static class ProcessRules
{
    public const decimal MaximumAmount = 9_999_999_999_999.99m;

    public static decimal Round(decimal value, int decimals = 2) => Math.Round(value, decimals, MidpointRounding.AwayFromZero);

    public static bool HasScale(decimal value, int decimals) => Round(value, decimals) == value;

    public static string Number(decimal value) => value.ToString("0.######", CultureInfo.InvariantCulture);

    public static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static bool ValidText(string? value, int maxLength, bool required = false) =>
        value is not null && value.Length <= maxLength && (!required || !string.IsNullOrWhiteSpace(value))
        && value.All(character => character is '\t' or '\n' or '\r' || !char.IsControl(character));

    public static bool ValidNumber(string? number) => !string.IsNullOrWhiteSpace(number) && number.Trim().Length <= 10;

    public static Result<ProcessActor> ResolveActor(IOperationalContextAccessor accessor)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        var context = accessor.GetContext();
        if (!context.IsSuccess || context.Value is null || !context.Value.Validado
            || !int.TryParse(context.Value.Usuario, NumberStyles.None, CultureInfo.InvariantCulture, out var user) || user is <= 0 or > short.MaxValue
            || !int.TryParse(context.Value.Sucursal, NumberStyles.None, CultureInfo.InvariantCulture, out var branch) || branch is <= 0 or > byte.MaxValue)
            return Result<ProcessActor>.Failure(Error.Validation("InventoryProcesses.InvalidContext",
                "El usuario y la sucursal del contexto operativo no son válidos."));
        return Result<ProcessActor>.Success(new ProcessActor(user, branch));
    }

    /// <summary>Convierte el resultado del procedimiento legacy en Result, sin exponer detalles técnicos SQL.</summary>
    public static Result<string> Interpret(ProcedureOutcome outcome, string prefix, string? expectedNumber = null)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.TechnicalFailure)
            return Result<string>.Failure(Error.Failure($"{prefix}.ProcedureFailed",
                "El procedimiento legacy no pudo completar la operación; no se guardaron cambios."));
        if (string.IsNullOrWhiteSpace(outcome.Number) || outcome.Number.Trim() is "0" or "-1"
            || (expectedNumber is not null && !string.Equals(outcome.Number.Trim(), expectedNumber, StringComparison.OrdinalIgnoreCase)))
            return Result<string>.Failure(Error.Conflict($"{prefix}.Rejected",
                string.IsNullOrWhiteSpace(outcome.Message) ? "El sistema rechazó la operación." : outcome.Message.Trim()));
        if (!outcome.Verified)
            return Result<string>.Failure(Error.Failure($"{prefix}.InconsistentResult",
                "El resultado del procedimiento no pudo verificarse; la operación se revirtió."));
        return Result<string>.Success(outcome.Number.Trim());
    }

    public static bool ValidCancellation(string? number, CancelDocumentCommand? command) =>
        command is not null && ValidNumber(number) && command.Date >= new DateOnly(1753, 1, 1)
        && ValidText(command.Reason, 100, required: true) && command.CancellationTypeId is >= 0 and <= 255;
}
