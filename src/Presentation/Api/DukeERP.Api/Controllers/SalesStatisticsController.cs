using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.InventoryProcesses;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>111 Estadísticas (programa legacy invconconduce) sobre view_inv_movimiento_ventas.</summary>
[ApiController]
[Route("api/sales-statistics")]
public sealed class SalesStatisticsController(SalesStatisticsService service) : ControllerBase
{
    [RequireAccess(111)]
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] SalesStatisticsFilter filter, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
