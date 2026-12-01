using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.Accounting;

[ApiController]
[Route("api/accounting")]
[Produces("application/json")]
public sealed class AccountingReadController(IAccountingReadQueries queries) : ControllerBase
{
    [RequireAccess(600, Capability.Consultar)]
    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog([FromQuery] string? search, [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetCatalogAsync(search, includeInactive, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(601, Capability.Consultar)]
    [HttpGet("entry-type-catalog")]
    public async Task<IActionResult> GetEntryTypes([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var result = await queries.GetEntryTypesAsync(includeInactive, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(676, Capability.Consultar)]
    [HttpGet("journal-history")]
    public async Task<IActionResult> GetAll([FromQuery] AccountingHistoryFilter filter, CancellationToken cancellationToken)
    {
        var result = await queries.GetHistoryAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(676, Capability.Consultar)]
    [HttpGet("journal-entries/{number}")]
    public async Task<IActionResult> GetById(string number, CancellationToken cancellationToken)
    {
        var result = await queries.GetDetailAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(631, Capability.Consultar)]
    [HttpGet("fiscal-closes")]
    public async Task<IActionResult> GetCloses([FromQuery] AccountingCloseFilter filter, CancellationToken cancellationToken)
    {
        var result = await queries.GetClosesAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
