using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;

namespace DukeERP.Application.Modules.Platform;

public interface IOperationalContextAccessor
{
    Result<OperationalContext> GetContext();
}
