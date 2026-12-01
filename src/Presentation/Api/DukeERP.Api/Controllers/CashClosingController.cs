using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>101 Cuadre de caja (nuevo cuadre vía pa_inv_cuadre_caja) y 105 Cierre de facturación (pendientes de cierre).</summary>
[ApiController]
public sealed class CashClosingController(CashClosingService service) : ControllerBase
{
    [RequireAccess(101)]
    [HttpGet("api/cash-reconciliations/preview")]
    public async Task<IActionResult> Preview([FromQuery] DateOnly date, CancellationToken cancellationToken)
    {
        var result = await service.PreviewAsync(date, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(101, Capability.Crear)]
    [HttpPost("api/cash-reconciliations")]
    public async Task<IActionResult> Create([FromBody] CashCountCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(105)]
    [HttpGet("api/billing-close/pending")]
    public async Task<IActionResult> GetPending([FromQuery] DateOnly date, CancellationToken cancellationToken)
    {
        var result = await service.GetPendingAsync(date, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
