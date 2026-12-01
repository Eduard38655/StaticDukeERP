using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;

namespace DukeERP.Application.Modules.Accounting;

public sealed record UpdateJournalEntryCommand(
    string Numero,
    DateTime Fecha,
    string? Referencia,
    string Concepto,
    string? Concepto2,
    string? Concepto3,
    string? NumeroNcf,
    int CodigoUsuario,
    IReadOnlyList<JournalEntryLine> Lineas);

public sealed record CancelJournalEntryCommand(string Numero, string Motivo, int CodigoUsuario);

/// <summary>Estado guardado del asiento, releído bajo bloqueo justo antes de escribir.</summary>
public sealed record JournalEntryEditState(
    string Numero,
    DateTime Fecha,
    string Tipo,
    int Nulo,
    int Estreg,
    string Notpag,
    int IdentityCount,
    int? TipoPermiteModificar,
    PeriodLookupStatus PeriodoOriginal,
    PeriodLookupStatus PeriodoDestino);

/// <summary>
/// Puerto de escritura de 626. La infraestructura bloquea, relee el estado, ejecuta la guarda
/// recibida (reglas de Application) y solo entonces escribe.
/// </summary>
public interface IJournalEntryEditor
{
    Task<Result<string>> UpdateAsync(UpdateJournalEntryCommand command, Func<JournalEntryEditState, Result> guard,
        CancellationToken cancellationToken = default);

    Task<Result> CancelAsync(CancelJournalEntryCommand command, Func<JournalEntryEditState, Result> guard,
        CancellationToken cancellationToken = default);
}

public interface IJournalEntryOperations
{
    Task<Result<string>> UpdateAsync(UpdateJournalEntryCommand command, CancellationToken cancellationToken = default);
    Task<Result> CancelAsync(CancelJournalEntryCommand command, CancellationToken cancellationToken = default);
}

public sealed class JournalEntryOperationsService(IJournalEntryEditor editor) : IJournalEntryOperations
{
    public const int CancellationReasonMaxLength = 70;

    public async Task<Result<string>> UpdateAsync(UpdateJournalEntryCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (NumberError(command.Numero) is { } numberError) return Result<string>.Failure(numberError);
        if (command.CodigoUsuario <= 0) return Result<string>.Failure(ActorError());
        if (command.Fecha.Year < 1753) return Result<string>.Failure(Error.Validation("Accounting.InvalidDate", "La fecha del asiento no es válida."));
        var texts = JournalEntryRules.ValidateHeaderTexts(command.Referencia, command.Concepto, command.Concepto2, command.Concepto3, command.NumeroNcf);
        if (texts.IsFailure) return Result<string>.Failure(texts.Error);
        var lines = JournalEntryRules.ValidateLines(command.Lineas);
        if (lines.IsFailure) return Result<string>.Failure(lines.Error);
        return await editor.UpdateAsync(command with { Numero = command.Numero.Trim() }, GuardEditable, cancellationToken);
    }

    public async Task<Result> CancelAsync(CancelJournalEntryCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (NumberError(command.Numero) is { } numberError) return Result.Failure(numberError);
        if (command.CodigoUsuario <= 0) return Result.Failure(ActorError());
        if (string.IsNullOrWhiteSpace(command.Motivo) || command.Motivo.Trim().Length > CancellationReasonMaxLength)
        {
            return Result.Failure(Error.Validation("Accounting.CancellationReason",
                "Indique el motivo de la anulación (máximo 70 caracteres)."));
        }

        return await editor.CancelAsync(command with { Numero = command.Numero.Trim(), Motivo = command.Motivo.Trim() },
            GuardEditable, cancellationToken);
    }

    /// <summary>
    /// Reglas aplicadas sobre el estado releído bajo bloqueo:
    /// - identidad única (no hay índice único en condbfregistros);
    /// - no anulado: pa_con_registros MODIFICAR restablece nulo=0 y reactivaría un documento anulado;
    /// - el tipo debe tener marcada la casilla "Poder modificar y cancelar registro" (condbftipos.ver=1, inferido);
    /// - los períodos de la fecha guardada y de la nueva fecha deben estar activos.
    /// </summary>
    public static Result GuardEditable(JournalEntryEditState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IdentityCount == 0) return Result.Failure(Error.NotFound("Accounting.NotFound", "No se encontró el asiento."));
        if (state.IdentityCount > 1)
        {
            return Result.Failure(Error.Conflict("Accounting.AmbiguousIdentity",
                "Hay más de un asiento con ese número. No se puede modificar sin ambigüedad."));
        }

        if (state.Nulo != 0)
        {
            return Result.Failure(Error.Conflict("Accounting.JournalEntryCancelled", "El asiento está anulado y no admite cambios."));
        }

        if (state.TipoPermiteModificar != 1)
        {
            return Result.Failure(Error.Conflict("Accounting.EntryTypeLocked",
                "El tipo de transacción del asiento no permite modificar ni cancelar registros."));
        }

        if (JournalEntryRules.PeriodError(state.PeriodoOriginal, "guardada del asiento") is { } original) return Result.Failure(original);
        if (JournalEntryRules.PeriodError(state.PeriodoDestino, "indicada") is { } destino) return Result.Failure(destino);
        return Result.Success();
    }

    private static Error? NumberError(string? numero) => string.IsNullOrWhiteSpace(numero) || numero.Trim().Length > 10
        ? Error.Validation("Accounting.InvalidNumber", "El número de asiento no es válido.")
        : null;

    private static Error ActorError() => Error.Unauthorized("Accounting.ActorRequired", "No se pudo identificar al usuario autenticado.");
}
