using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.Accounting;

[ApiController]
[Route("api/accounting/reports")]
[Produces("application/json")]
public sealed class AccountingReportsController(IAccountingReadQueries queries, IAccountingReports reports) : ControllerBase
{
    [RequireAccess(651, Capability.Imprimir)]
    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog([FromQuery] string? search, [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetCatalogAsync(search, includeInactive, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(654, Capability.Imprimir)]
    [HttpGet("journal")]
    public async Task<IActionResult> GetJournal([FromQuery] AccountingHistoryFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetJournalAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
