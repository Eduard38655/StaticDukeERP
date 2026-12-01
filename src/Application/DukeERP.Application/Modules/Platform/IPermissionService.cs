using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;

namespace DukeERP.Application.Modules.Platform;

public interface IPermissionService
{
    Task<Result<bool>> HasCapabilityAsync(
        string usuario,
        string programa,
        Capability capacidad,
        CancellationToken cancellationToken = default);
}
