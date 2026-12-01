using DukeERP.Api.Common;
using DukeERP.Api.Modules.ContabilidadFiscal;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>600 Catálogo, 601 Tipos, 602 Períodos, 629 Cierre de mes, 630 Asientos de cierre, 632 Balance inicial, 633 Pase.</summary>
[ApiController]
[Route("api/accounting")]
[Produces("application/json")]
public sealed class AccountingMaintenanceController(IAccountingMaintenance maintenance, IAccountingMaintenanceStore store) : ControllerBase
{
    [RequireAccess(600, Capability.Crear)]
    [HttpPost("accounts")]
    public async Task<IActionResult> CreateAccount([FromBody] AccountRequest request, CancellationToken cancellationToken) =>
        Done(await maintenance.CreateAccountAsync(request.ToCommand(request.Codigo), cancellationToken));

    [RequireAccess(600, Capability.Modificar)]
    [HttpPut("accounts/{code}")]
    public async Task<IActionResult> UpdateAccount(string code, [FromBody] AccountRequest request, CancellationToken cancellationToken) =>
        Done(await maintenance.UpdateAccountAsync(request.ToCommand(code), cancellationToken));

    [RequireAccess(600, Capability.Cancelar)]
    [HttpPost("accounts/{code}/cancel")]
    public async Task<IActionResult> CancelAccount(string code, CancellationToken cancellationToken) =>
        Done(await maintenance.CancelAccountAsync(code, cancellationToken));

    [RequireAccess(600, Capability.Modificar)]
    [HttpPost("accounts/update-levels")]
    public async Task<IActionResult> UpdateLevels(CancellationToken cancellationToken)
    {
        var result = await maintenance.UpdateLevelsAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(601, Capability.Crear)]
    [HttpPost("entry-types")]
    public async Task<IActionResult> CreateEntryType([FromBody] EntryTypeRequest request, CancellationToken cancellationToken) =>
        Done(await maintenance.CreateEntryTypeAsync(request.ToCommand(request.Codigo), cancellationToken));

    [RequireAccess(601, Capability.Modificar)]
    [HttpPut("entry-types/{code}")]
    public async Task<IActionResult> UpdateEntryType(string code, [FromBody] EntryTypeRequest request, CancellationToken cancellationToken) =>
        Done(await maintenance.UpdateEntryTypeAsync(request.ToCommand(code), cancellationToken));

    [RequireAccess(601, Capability.Cancelar)]
    [HttpPost("entry-types/{code}/cancel")]
    public async Task<IActionResult> CancelEntryType(string code, CancellationToken cancellationToken) =>
        Done(await maintenance.CancelEntryTypeAsync(code, cancellationToken));

    [RequireAccess(602, Capability.Consultar)]
    [HttpGet("period-months")]
    public async Task<IActionResult> GetPeriodMonths(CancellationToken cancellationToken) =>
        Ok(await store.GetPeriodMonthsAsync(cancellationToken));

    [RequireAccess(602, Capability.Crear)]
    [HttpPost("periods/preview")]
    public async Task<IActionResult> PreviewPeriod([FromBody] GeneratePeriodRequest request, CancellationToken cancellationToken)
    {
        var result = await maintenance.PreviewPeriodAsync(new GeneratePeriodCommand(request.Numero, request.FechaInicial), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(602, Capability.Crear)]
    [HttpPost("periods")]
    public async Task<IActionResult> GeneratePeriod([FromBody] GeneratePeriodRequest request, CancellationToken cancellationToken) =>
        Done(await maintenance.GeneratePeriodAsync(new GeneratePeriodCommand(request.Numero, request.FechaInicial), cancellationToken));

    [RequireAccess(602, Capability.Cancelar)]
    [HttpDelete("periods/{number:int}")]
    public async Task<IActionResult> DeletePeriod(int number, CancellationToken cancellationToken) =>
        Done(await maintenance.DeletePeriodAsync(number, cancellationToken));

    [RequireAccess(629, Capability.Crear)]
    [HttpPost("periods/{number:int}/months/{order:int}/close")]
    public async Task<IActionResult> CloseMonth(int number, int order, CancellationToken cancellationToken) =>
        Done(await maintenance.CloseMonthAsync(number, order, cancellationToken));

    [RequireAccess(629, Capability.Cancelar)]
    [HttpPost("periods/{number:int}/months/{order:int}/reopen")]
    public async Task<IActionResult> ReopenMonth(int number, int order, CancellationToken cancellationToken) =>
        Done(await maintenance.ReopenMonthAsync(number, order, cancellationToken));

    [RequireAccess(630, Capability.Consultar)]
    [HttpGet("closing-preview")]
    public async Task<IActionResult> GetClosingPreview([FromQuery] int period, CancellationToken cancellationToken)
    {
        var result = await maintenance.GetClosingPreviewAsync(period, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(632, Capability.Consultar)]
    [HttpGet("opening-balance")]
    public async Task<IActionResult> GetOpeningBalance(CancellationToken cancellationToken) =>
        Ok(await maintenance.GetOpeningBalanceAsync(cancellationToken));

    [RequireAccess(632, Capability.Crear)]
    [HttpPost("opening-balance")]
    public async Task<IActionResult> PostOpeningBalance([FromBody] OpeningBalanceRequest request, CancellationToken cancellationToken)
    {
        if (ActorClaims.Actor(User) is not { } actor) return Unauthorized();
        var result = await maintenance.PostOpeningBalanceAsync(new PostOpeningBalanceCommand(request.Fecha, request.Concepto ?? "", actor), cancellationToken);
        return result.IsSuccess ? Ok(new { numeroEntrada = result.Value }) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(633, Capability.Consultar)]
    [HttpGet("pending-postings")]
    public async Task<IActionResult> GetPendingPostings([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken cancellationToken)
    {
        var result = await maintenance.GetPendingPostingsAsync(from, to, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    private IActionResult Done(Result result) => result.IsSuccess ? NoContent() : result.Error.ToProblemResult(HttpContext);
}
