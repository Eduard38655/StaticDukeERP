using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.CashReconciliations;

public sealed record CashCancelCommand(DateOnly Date, string Reason, string ExpectedFingerprint, int ExpectedBranchId);
public sealed record CashAffectedDocuments(string Source, int Count);
public sealed record CashCancellationReview(string Number, int? BranchId, int RawStatus, string Fingerprint,
    bool CanCancel, string? Reason, IReadOnlyList<CashAffectedDocuments> AffectedDocuments);
public sealed record CashCancellationResult(string Number, DateOnly Date, string Reason, int RawStatus, CashCancellationReview ReviewState);
public sealed record CashCancellationMember(string Source, string Number, int? BranchId, int? RawStatus, long IdentityCount = 1);
public sealed record CashCancellationHeader(int Number, DateTime Date, int? BranchId, int RawStatus,
    DateTime CancellationDate, int CanceledBy, string CancellationReason, string Snapshot);
public sealed record CashCancellationSnapshot(IReadOnlyList<CashCancellationHeader> Headers, IReadOnlyList<CashCancellationMember> Members);

public interface ICashCancellationSession : IAsyncDisposable
{
    Task<CashCancellationSnapshot> ReadAsync(int number, CancellationToken cancellationToken);
    Task<bool> ExecuteAsync(int number, CashCancelCommand command, int actorId, CancellationToken cancellationToken);
    Task<bool> VerifyClearedAsync(CashCancellationSnapshot before, CancellationToken cancellationToken);
    Task CommitAsync(CancellationToken cancellationToken);
}

public interface ICashCancellationStore
{
    Task<ICashCancellationSession> OpenAsync(bool forUpdate, CancellationToken cancellationToken);
}

public interface ICashCancellationService
{
    Task<Result<CashCancellationReview>> GetReviewAsync(string number, CancellationToken cancellationToken = default);
    Task<Result<CashCancellationResult>> CancelAsync(string number, CashCancelCommand command, int actorId, CancellationToken cancellationToken = default);
}

public sealed class CashCancellationService(ICashCancellationStore store) : ICashCancellationService
{
    public async Task<Result<CashCancellationReview>> GetReviewAsync(string number, CancellationToken cancellationToken = default)
    {
        if (!TryNumber(number, out var id)) return Result<CashCancellationReview>.Failure(Invalid());
        await using var session = await store.OpenAsync(false, cancellationToken);
        var snapshot = await session.ReadAsync(id, cancellationToken);
        var error = IdentityError(snapshot);
        if (error is not null) return Result<CashCancellationReview>.Failure(error);
        var review = Review(snapshot);
        await session.CommitAsync(cancellationToken);
        return Result<CashCancellationReview>.Success(review);
    }

    public async Task<Result<CashCancellationResult>> CancelAsync(string number, CashCancelCommand command, int actorId,
        CancellationToken cancellationToken = default)
    {
        if (actorId <= 0) return Result<CashCancellationResult>.Failure(Error.Unauthorized("CashCancellation.InvalidActor", "La sesión no identifica un usuario válido."));
        if (!TryNumber(number, out var id) || command is null || command.Date < new DateOnly(1753, 1, 1)
            || string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length > 100
            || command.ExpectedBranchId is <= 0 or > short.MaxValue || command.ExpectedFingerprint is null
            || command.ExpectedFingerprint.Length != 64 || !command.ExpectedFingerprint.All(Uri.IsHexDigit))
            return Result<CashCancellationResult>.Failure(Invalid());

        await using var session = await store.OpenAsync(true, cancellationToken);
        var before = await session.ReadAsync(id, cancellationToken);
        var identityError = IdentityError(before);
        if (identityError is not null) return Result<CashCancellationResult>.Failure(identityError);
        var header = before.Headers[0];
        var review = Review(before);
        if (!review.CanCancel) return Result<CashCancellationResult>.Failure(Conflict("NotCancelable", review.Reason!));
        if (header.BranchId != command.ExpectedBranchId) return Result<CashCancellationResult>.Failure(Conflict("BranchChanged", "La sucursal del cuadre cambió. Revise el documento."));
        if (!string.Equals(review.Fingerprint, command.ExpectedFingerprint, StringComparison.OrdinalIgnoreCase))
            return Result<CashCancellationResult>.Failure(Conflict("StaleReview", "El cuadre o sus documentos asociados cambiaron. Revise el estado actualizado."));
        if (command.Date < DateOnly.FromDateTime(header.Date)) return Result<CashCancellationResult>.Failure(Invalid());

        var normalized = command with { Reason = command.Reason.Trim() };
        if (!await session.ExecuteAsync(id, normalized, actorId, cancellationToken))
            return Result<CashCancellationResult>.Failure(Conflict("CancellationRejected", "El procedimiento no confirmó la anulación. Consulte el estado antes de intentarlo de nuevo."));
        var after = await session.ReadAsync(id, cancellationToken);
        if (after.Headers.Count != 1 || after.Members.Count != 0 || after.Headers[0].Number != id
            || after.Headers[0].RawStatus != 1 || after.Headers[0].CanceledBy != actorId
            || DateOnly.FromDateTime(after.Headers[0].CancellationDate) != normalized.Date
            || after.Headers[0].CancellationReason.Trim() != normalized.Reason
            || CanonicalHeader(header.Snapshot, true) != CanonicalHeader(after.Headers[0].Snapshot, true)
            || !await session.VerifyClearedAsync(before, cancellationToken))
            return Result<CashCancellationResult>.Failure(Error.Failure("CashCancellation.InconsistentCancellation", "No se pudo comprobar el resultado de la anulación."));
        var result = new CashCancellationResult(id.ToString(CultureInfo.InvariantCulture), normalized.Date, normalized.Reason, 1, Review(after));
        await session.CommitAsync(cancellationToken);
        return Result<CashCancellationResult>.Success(result);
    }

    private static bool TryNumber(string? value, out int number) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0;

    private static Error? IdentityError(CashCancellationSnapshot snapshot) => snapshot.Headers.Count switch
    {
        0 => Error.NotFound("CashCancellation.NotFound", "No existe este cuadre."),
        > 1 => Conflict("AmbiguousNumber", "El número no identifica un único cuadre."),
        _ => null
    };

    private static CashCancellationReview Review(CashCancellationSnapshot snapshot)
    {
        var header = snapshot.Headers[0];
        var members = snapshot.Members.OrderBy(item => item.Source, StringComparer.Ordinal).ThenBy(item => item.Number, StringComparer.Ordinal)
            .ThenBy(item => item.BranchId).ThenBy(item => item.RawStatus).ToArray();
        var reason = header.RawStatus != 0 ? "El cuadre está anulado o tiene un estado no admitido."
            : header.BranchId is null or <= 0 ? "El cuadre no tiene una sucursal válida."
            : members.Any(item => item.BranchId != header.BranchId || string.IsNullOrWhiteSpace(item.Number))
                ? "Hay documentos asociados sin identidad válida o de otra sucursal."
            : members.Any(item => item.IdentityCount != 1) || members.GroupBy(item => (item.Source, item.Number)).Any(group => group.Count() != 1)
                ? "Hay identidades duplicadas entre los documentos asociados."
            : null;
        var payload = JsonSerializer.Serialize(new { Header = CanonicalHeader(header.Snapshot, false), Members = members });
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        return new(header.Number.ToString(CultureInfo.InvariantCulture), header.BranchId, header.RawStatus,
            fingerprint, reason is null, reason, members.GroupBy(item => item.Source).Select(group => new CashAffectedDocuments(SourceLabel(group.Key), group.Count())).ToArray());
    }

    private static string CanonicalHeader(string snapshot, bool omitCancellation)
    {
        using var document = JsonDocument.Parse(snapshot);
        var fields = document.RootElement.EnumerateObject()
            .Where(field => !omitCancellation || !new[] { "nulo", "feccan", "usucan", "notcan" }.Contains(field.Name, StringComparer.OrdinalIgnoreCase))
            .OrderBy(field => field.Name, StringComparer.Ordinal).ToDictionary(field => field.Name, field => field.Value.Clone());
        return JsonSerializer.Serialize(fields);
    }

    private static Error Invalid() => Error.Validation("CashCancellation.InvalidCancellation", "Revise el número, la fecha, el motivo (máximo 100 caracteres) y el estado revisado del cuadre.");
    private static Error Conflict(string code, string message) => Error.Conflict("CashCancellation." + code, message);
    private static string SourceLabel(string source) => source switch
    {
        "duke.dbo.invdbfventas" => "Ventas · empresa principal",
        "duke2.dbo.invdbfventas" => "Ventas · empresa secundaria",
        "duke.dbo.cxcdbfingresos" => "Ingresos · empresa principal",
        "duke2.dbo.cxcdbfingresos" => "Ingresos · empresa secundaria",
        _ => "Documentos asociados"
    };
}
