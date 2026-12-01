using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.OpeningInventory;

public sealed record OpeningReferenceReview(string Number, string? Reference, string Fingerprint, bool CanEdit, string? Reason);
public sealed record UpdateOpeningReferenceCommand(string Reference, string ExpectedFingerprint);

public interface IOpeningReferenceActions
{
    Task<Result<OpeningReferenceReview>> GetReviewAsync(string number, CancellationToken cancellationToken = default);
    Task<Result<OpeningReferenceReview>> UpdateAsync(string number, UpdateOpeningReferenceCommand command,
        int authenticatedActor, CancellationToken cancellationToken = default);
}
