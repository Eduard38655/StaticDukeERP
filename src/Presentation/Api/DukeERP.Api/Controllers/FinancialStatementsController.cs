using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Estados financieros (sin programa propio en invdbfprogramas): se publican con los permisos de impresión de los
/// reportes contables 652/653/655 (inferido).
/// </summary>
[ApiController]
[Route("api/accounting/reports")]
[Produces("application/json")]
public sealed class FinancialStatementsController(IFinancialStatements statements) : ControllerBase
{
    [RequireAccess(652, Capability.Imprimir, AlternativeCodes = new[] { 653, 655 })]
    [HttpGet("income-statement")]
    public async Task<IActionResult> GetIncomeStatement([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] int level = 3,
        CancellationToken cancellationToken = default)
    {
        var result = await statements.GetIncomeStatementAsync(from, to, level, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(652, Capability.Imprimir, AlternativeCodes = new[] { 653, 655 })]
    [HttpGet("balance-sheet")]
    public async Task<IActionResult> GetBalanceSheet([FromQuery] DateOnly asOf, [FromQuery] int level = 3,
        CancellationToken cancellationToken = default)
    {
        var result = await statements.GetBalanceSheetAsync(asOf, level, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
