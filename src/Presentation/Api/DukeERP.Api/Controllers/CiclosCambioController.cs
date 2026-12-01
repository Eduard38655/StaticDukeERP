using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/vehiculos/ciclos-cambio")]
public sealed class CiclosCambioController(ICicloCambioQueries queries) : ControllerBase
{
    [RequireAccess(125, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default) =>
        Ok(await queries.GetAllAsync(search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken));

    [RequireAccess(125, Capability.Consultar)]
    [HttpGet("{cycleId:int}")]
    public async Task<IActionResult> GetById(int cycleId, CancellationToken cancellationToken = default)
    {
        var cycle = await queries.GetByIdAsync(cycleId, cancellationToken);
        return cycle is null ? VehiculoErrors.CycleNotFound(cycleId).ToProblemResult(HttpContext) : Ok(cycle);
    }

    [RequireAccess(125, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CicloCambioRequest request, CancellationToken cancellationToken = default)
    {
        var result = await queries.CreateAsync(request.DesCam, request.KmsCam, request.MilCam, request.TieCam, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(125, Capability.Modificar)]
    [HttpPut("{cycleId:int}")]
    public async Task<IActionResult> Update(int cycleId, [FromBody] CicloCambioRequest request, CancellationToken cancellationToken = default)
    {
        var result = await queries.UpdateAsync(cycleId, request.DesCam, request.KmsCam, request.MilCam, request.TieCam, request.Nulo, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(125, Capability.Cancelar)]
    [HttpDelete("{cycleId:int}")]
    public async Task<IActionResult> Delete(int cycleId, CancellationToken cancellationToken = default)
    {
        var result = await queries.DeleteAsync(cycleId, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : NoContent();
    }
}

public sealed record CicloCambioRequest(string DesCam, int KmsCam, int MilCam, int TieCam, int Nulo = 0);
