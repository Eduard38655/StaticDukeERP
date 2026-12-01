using DukeERP.Application.Modules.InventoryProcesses;

namespace DukeERP.Api.Modules.InventoryProcesses.Contracts;

public sealed record PurchaseQuoteRequest
{
    public int TaxMode { get; init; } = (int)PurchaseTaxMode.Added;
    public decimal Freight { get; init; }
    public IReadOnlyList<PurchaseLineInput> Lines { get; init; } = [];
}
