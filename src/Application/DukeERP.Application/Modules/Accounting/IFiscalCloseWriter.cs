using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;

namespace DukeERP.Application.Modules.Accounting;

public interface IFiscalCloseWriter
{
    Task<Result<FiscalClose>> ExecuteAsync(CreateFiscalCloseCommand command, CancellationToken cancellationToken = default);
}
