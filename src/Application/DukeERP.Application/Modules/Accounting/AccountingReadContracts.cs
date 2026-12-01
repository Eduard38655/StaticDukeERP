using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Accounting;

public sealed record AccountingCatalogAccount(string Code, string Description, string ParentCode,
    decimal Type, decimal Nature, decimal Group, int Level, decimal InitialDebits, decimal InitialCredits,
    decimal RawStatus, DateTime CreatedAt);

public sealed record AccountingEntryType(string Code, string Description, decimal RawStatus,
    int LastSequence, int? Version, int? DisplayOrder);

public sealed record AccountingHistoryFilter
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public string? Number { get; init; }
    public string? Reference { get; init; }
    public string? Type { get; init; }
    public string Status { get; init; } = "all";
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;

    public Error? Validate() => From < new DateOnly(1753, 1, 1) || To >= DateOnly.MaxValue || From > To
        || To.DayNumber - From.DayNumber > 365 || Number?.Length > 10 || Reference?.Length > 15
        || Type?.Length > 2 || Status is not ("all" or "active" or "cancelled")
        || Page is < 1 or > 1_000_000 || PageSize is < 1 or > 100
        ? Error.Validation("Accounting.InvalidFilter", "Revise el rango (máximo 366 días), los filtros y la paginación (1 a 100 filas).")
        : null;
}

public sealed record AccountingCloseFilter
{
    public int? Year { get; init; }
    public bool IncludeCancelled { get; init; } = true;
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;

    public Error? Validate() => Year is < 1753 or > 9998 || Page is < 1 or > 1_000_000 || PageSize is < 1 or > 100
        ? Error.Validation("Accounting.InvalidFilter", "Revise el año y la paginación (1 a 100 filas).") : null;
}

public sealed record AccountingJournalHeader(string Number, DateTime Date, string Reference, string Type,
    string Concept, decimal Debits, decimal Credits, int RawCancellationStatus, int RawPostingStatus);

public sealed record AccountingJournalLine(int Id, int Order, string AccountCode, string? AccountDescription,
    decimal Debit, decimal Credit);

public sealed record AccountingJournalDetail(AccountingJournalHeader Header, string? Concept2, string? Concept3,
    string Ncf, int UserId, DateTime? CreatedAt, DateTime CancelledAt, int CancelledBy, string CancellationReason,
    string? TypeDescription, IReadOnlyList<AccountingJournalLine> Lines, decimal DetailDebits, decimal DetailCredits,
    IReadOnlyList<string> Warnings);

public sealed record AccountingStoredClose(int Id, int Year, int UserId, string EntryNumber,
    DateTime StartDate, DateTime EndDate, decimal TotalDebits, decimal TotalCredits, decimal FinalBalance,
    string ClosingAccount, DateTime CreatedAt, string Observations, int RawStatus,
    DateTime CancelledAt, int CancelledBy, string CancellationReason);

public interface IAccountingReadQueries
{
    Task<Result<IReadOnlyList<AccountingCatalogAccount>>> GetCatalogAsync(string? search, bool includeInactive, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<AccountingEntryType>>> GetEntryTypesAsync(bool includeInactive, CancellationToken cancellationToken = default);
    Task<Result<PagedResult<AccountingJournalHeader>>> GetHistoryAsync(AccountingHistoryFilter filter, CancellationToken cancellationToken = default);
    Task<Result<AccountingJournalDetail>> GetDetailAsync(string number, CancellationToken cancellationToken = default);
    Task<Result<PagedResult<AccountingStoredClose>>> GetClosesAsync(AccountingCloseFilter filter, CancellationToken cancellationToken = default);
}
