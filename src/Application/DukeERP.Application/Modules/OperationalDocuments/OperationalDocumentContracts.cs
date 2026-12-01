using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.OperationalDocuments;

public enum OperationalDocumentKind
{
    PurchaseOrder,
    PurchaseReceipt,
    PurchaseReturn,
    OpeningInventory,
    CashReconciliation
}

public sealed record OperationalDocumentFilter
{
    public string? Search { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public int? RawStatus { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;

    public Error? Validate() => Search?.Length > 100 || Page is < 1 or > 1_000_000
        || PageSize is < 1 or > 100 || From > To || To == DateOnly.MaxValue
        || From < new DateOnly(1753, 1, 1) || To < new DateOnly(1753, 1, 1)
        ? Error.Validation("OperationalDocuments.InvalidFilter", "Revise las fechas, la búsqueda (máximo 100 caracteres) y la paginación (1 a 100 filas).")
        : null;
}

public sealed record OperationalDocumentSummary(
    string Number, DateTime Date, string? Reference, string? PartyName, decimal? Total,
    int RawStatus, int? BranchId, int? WarehouseId, int? CurrencyId);

public sealed record OperationalDocumentField(string Key, string Label, string? Value);

public sealed record OperationalDocumentLine(
    int Position, int? ProductId, string Description, string? UnitName, decimal? Quantity,
    decimal? UnitPrice, decimal? Discount, decimal? Tax, decimal? Amount,
    decimal? PreviousQuantity, string? Reference, decimal? ConversionFactor, decimal? PreviousConversionFactor,
    DateTime? Date, int? RawStatus);

public sealed record OperationalDocumentDetail(
    OperationalDocumentSummary Header, IReadOnlyList<OperationalDocumentField> Fields,
    IReadOnlyList<OperationalDocumentLine> Lines, string ReadOnlyReason);

public interface IOperationalDocumentQueries
{
    Task<Result<PagedResult<OperationalDocumentSummary>>> GetAllAsync(
        OperationalDocumentKind kind, OperationalDocumentFilter filter, CancellationToken cancellationToken = default);
    Task<Result<OperationalDocumentDetail>> GetByIdAsync(
        OperationalDocumentKind kind, string number, CancellationToken cancellationToken = default);
}
