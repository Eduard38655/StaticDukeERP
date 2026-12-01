using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.CxpReportes;
using DukeERP.Domain.Common.Results;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>Reportes legacy «Bancos → Reportes»: 429 movimientos, 451 solicitudes de cheques y 452 cheques.</summary>
[ApiController]
[Route("api/banks/reports")]
[Produces("application/json")]
public sealed class BankReportsController(ICxpBancosReports reports) : ControllerBase
{
    [RequireAccess(429)]
    [HttpGet("movements")]
    public async Task<IActionResult> Movements([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.BankMovementsAsync(filtro, cancellationToken));

    [RequireAccess(451)]
    [HttpGet("check-requests")]
    public async Task<IActionResult> CheckRequests([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.CheckRequestsAsync(filtro, cancellationToken));

    [RequireAccess(452)]
    [HttpGet("checks")]
    public async Task<IActionResult> Checks([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.ChecksAsync(filtro, cancellationToken));

    private IActionResult Respond(Result<ReporteTabular> result) =>
        result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
}
