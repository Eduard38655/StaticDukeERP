using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>Reportes 652 Balanza, 653 Mayor general, 654 Diario (paginado, sin tope) y 655 Actividad de cuentas.</summary>
[ApiController]
[Route("api/accounting/reports")]
[Produces("application/json")]
public sealed class AccountingLedgerReportsController(IAccountingLedgerQueries queries) : ControllerBase
{
    [RequireAccess(654, Capability.Imprimir)]
    [HttpGet("journal-pages")]
    public async Task<IActionResult> GetJournalPage([FromQuery] AccountingHistoryFilter filter, CancellationToken cancellationToken)
    {
        var result = await queries.GetJournalPageAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(652, Capability.Imprimir)]
    [HttpGet("trial-balance")]
    public async Task<IActionResult> GetTrialBalance([FromQuery] AccountingLedgerFilter filter, CancellationToken cancellationToken)
    {
        var result = await queries.GetTrialBalanceAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(653, Capability.Imprimir)]
    [HttpGet("general-ledger")]
    public async Task<IActionResult> GetGeneralLedger([FromQuery] AccountingLedgerFilter filter, CancellationToken cancellationToken)
    {
        var result = await queries.GetGeneralLedgerAsync(filter with { Summary = false }, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(655, Capability.Imprimir)]
    [HttpGet("account-activity")]
    public async Task<IActionResult> GetAccountActivity([FromQuery] AccountingLedgerFilter filter, CancellationToken cancellationToken)
    {
        var result = await queries.GetGeneralLedgerAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
