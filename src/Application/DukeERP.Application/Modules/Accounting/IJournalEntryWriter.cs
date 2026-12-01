using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Accounting;

public interface IJournalEntryWriter
{
    Task<Result<string>> ExecuteAsync(CreateJournalEntryCommand command, CancellationToken cancellationToken = default);
}
