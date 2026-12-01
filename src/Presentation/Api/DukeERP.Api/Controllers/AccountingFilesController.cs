using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.Accounting;

[ApiController]
[Route("api/accounting")]
[Produces("application/json")]
public sealed class AccountingFilesController(IAccountingFileQueries queries) : ControllerBase
{
    [RequireAccess(18, Capability.Consultar)]
    [HttpGet("account-configurations")]
    public async Task<IActionResult> GetAccountConfigurations([FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetAccountConfigurationsAsync(includeInactive, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
