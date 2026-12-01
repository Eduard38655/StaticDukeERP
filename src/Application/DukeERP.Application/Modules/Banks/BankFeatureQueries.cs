using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Entities;

namespace DukeERP.Application.Modules.Banks;

public sealed class BankFeatureFilter
{
    public DateTime? DateFrom { get; init; }
    public DateTime? DateTo { get; init; }
    public int? AccountId { get; init; }
    public int? BankId { get; init; }
    public int? CustomerId { get; init; }
    public int? RequesterId { get; init; }
    public int? Status { get; init; }
    public string? Search { get; init; }
    public decimal? MinAmount { get; init; }
    public decimal? MaxAmount { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
    public string? SortBy { get; init; }
    public string? SortDirection { get; init; }
}

public sealed record BankReconciliationMovement(
    int Numreg,
    DateTime Fecreg,
    int Codcue,
    string? Numcue,
    string? Descue,
    decimal? Numche,
    decimal Totdeb,
    decimal Totcre,
    int? Numcon,
    DateTime? Feccon,
    string? Estreg,
    string? Desreg,
    string? Codtra,
    bool IsReconciled);

public sealed record BankReconciliationTotals(
    int TotalItems,
    decimal TotalDebit,
    decimal TotalCredit,
    int ReconciledItems,
    int PendingItems);

public sealed record BankReconciliationPage(
    PagedResult<BankReconciliationMovement> Page,
    BankReconciliationTotals Totals);

public sealed record BankCheckRequestDetails(
    BandbfSolicitudDto Request,
    IReadOnlyList<BandbfdetsolicitudDto> Details);

public sealed record BankReconciliationDetails(
    BandbfConciliacionDto Reconciliation,
    IReadOnlyList<BandbfDetConciliacionDto> Details);
