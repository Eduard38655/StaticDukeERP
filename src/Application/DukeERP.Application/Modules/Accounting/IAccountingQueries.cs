using DukeERP.Domain.Modules.Accounting;

namespace DukeERP.Application.Modules.Accounting;

public interface IAccountingQueries
{
    Task<IReadOnlyList<Account>> GetAccountsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JournalEntryType>> GetEntryTypesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AccountingPeriod>> GetPeriodsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JournalEntryWithLines>> GetJournalEntriesWithLinesAsync(
        DateTime desde,
        DateTime hasta,
        CancellationToken cancellationToken = default);

    Task<PeriodLookupStatus> GetPeriodStatusAsync(DateTime fecha, CancellationToken cancellationToken = default);

    Task<bool> PeriodExistsAsync(int anio, CancellationToken cancellationToken = default);

    Task<bool> HasFiscalCloseAsync(int anio, CancellationToken cancellationToken = default);
}
