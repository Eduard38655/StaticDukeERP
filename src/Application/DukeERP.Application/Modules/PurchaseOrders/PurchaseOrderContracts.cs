using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.PurchaseOrders;

public sealed record PurchaseOrderReviewState(
    string Number, int? BranchId, int RawStatus, int? OrderStatus, string? LinkedPurchase,
    string? Processed, bool HasReceivedLines, string Fingerprint, bool CanCancel, string? Reason);

public sealed record CancelPurchaseOrderCommand
{
    public DateOnly Date { get; init; }
    public string Reason { get; init; } = "";
    public string ExpectedFingerprint { get; init; } = "";
    public int ExpectedBranchId { get; init; }
}

public sealed record PurchaseOrderCanceled(
    string Number, DateOnly Date, string Reason, int RawStatus, PurchaseOrderReviewState ReviewState);

public interface IPurchaseOrderActions
{
    Task<Result<PurchaseOrderReviewState>> GetReviewStateAsync(string number, CancellationToken cancellationToken = default);
    Task<Result<PurchaseOrderCanceled>> CancelAsync(string number, CancelPurchaseOrderCommand command,
        int authenticatedActor, CancellationToken cancellationToken = default);
}
