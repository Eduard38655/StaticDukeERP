using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Accounting;

public sealed record AccountingAccountConfiguration(int Code, string Description, string InventoryAccountCode,
    string CostAccountCode, int RawStatus, string? InventoryAccountDescription, string? CostAccountDescription,
    IReadOnlyList<string> Warnings);

public interface IAccountingFileQueries
{
    Task<Result<IReadOnlyList<AccountingAccountConfiguration>>> GetAccountConfigurationsAsync(
        bool includeInactive, CancellationToken cancellationToken = default);
}
