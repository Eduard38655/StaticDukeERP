using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>SPEC 15: historial de uso por vehículo y por modelo/año (view_veh_historial_Uso) y alertas de cambio según ciclos.</summary>
[ApiController]
[Route("api/vehiculos")]
[Produces("application/json")]
public sealed class VehicleServiceController(IVehicleServices services) : ControllerBase
{
    [RequireAccess(120, Capability.Consultar)]
    [HttpGet("{vehicleId:int}/historial")]
    public async Task<IActionResult> GetHistory(int vehicleId, [FromQuery] int max = 50, CancellationToken cancellationToken = default)
    {
        var result = await services.GetHistoryAsync(vehicleId, max, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(120, Capability.Consultar, AlternativeCodes = new[] { 121, 122, 123 })]
    [HttpGet("historial-uso")]
    public async Task<IActionResult> GetModelUsage([FromQuery] int modelId, [FromQuery] int year, [FromQuery] int? departmentId,
        CancellationToken cancellationToken = default)
    {
        var result = await services.GetModelUsageAsync(modelId, year, departmentId, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(120, Capability.Consultar, AlternativeCodes = new[] { 125 })]
    [HttpGet("alertas")]
    public async Task<IActionResult> GetAlerts([FromQuery] int days = 15, [FromQuery] int overdueDays = 90, [FromQuery] int? cycleId = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await services.GetAlertsAsync(new MaintenanceAlertQuery(days, overdueDays, cycleId, search, page, pageSize),
            DateOnly.FromDateTime(DateTime.Today), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
