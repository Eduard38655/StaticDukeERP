using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;

namespace DukeERP.Application.Modules.Accounting;

public interface IAccountingCommands
{
    Task<Result<string>> CreateJournalEntryAsync(CreateJournalEntryCommand command, CancellationToken cancellationToken = default);

    Task<Result<FiscalClose>> CreateFiscalCloseAsync(CreateFiscalCloseCommand command, CancellationToken cancellationToken = default);
}
