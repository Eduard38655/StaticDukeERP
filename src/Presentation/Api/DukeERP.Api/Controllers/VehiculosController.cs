using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;
using DukeERP.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/vehiculos")]
public sealed class VehiculosController(IVehiculoQueries queries) : ControllerBase
{
    [RequireAccess(120, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default) =>
        Ok(await queries.GetAllAsync(search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken));

    [RequireAccess(120, Capability.Consultar)]
    [HttpGet("{vehicleId:int}")]
    public async Task<IActionResult> GetById(int vehicleId, CancellationToken cancellationToken = default)
    {
        var vehicle = await queries.GetByIdAsync(vehicleId, cancellationToken);
        return vehicle is null ? VehiculoErrors.NotFound(vehicleId).ToProblemResult(HttpContext) : Ok(vehicle);
    }

    [RequireAccess(120, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] VehiculoRequest request, CancellationToken cancellationToken = default)
    {
        var result = await queries.CreateAsync(request.ToEntity(), cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : CreatedAtAction(nameof(GetById), new { vehicleId = result.Value!.CodVeh }, result.Value);
    }

    [RequireAccess(120, Capability.Modificar)]
    [HttpPut("{vehicleId:int}")]
    public async Task<IActionResult> Update(int vehicleId, [FromBody] VehiculoRequest request, CancellationToken cancellationToken = default)
    {
        var result = await queries.UpdateAsync(vehicleId, request.ToEntity(), cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(120, Capability.Cancelar)]
    [HttpDelete("{vehicleId:int}")]
    public async Task<IActionResult> Delete(int vehicleId, CancellationToken cancellationToken = default)
    {
        var result = await queries.DeleteAsync(vehicleId, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : NoContent();
    }
}

public sealed record VehiculoRequest(
    string PlaVeh,
    int CodMar,
    int CodMod,
    int CodCol,
    int AnoVeh,
    int CodCli,
    int Nulo,
    string DesVeh,
    int KmsCam,
    int TieCam,
    int? TipCam,
    int? Alerta)
{
    public Vehiculo ToEntity() => new()
    {
        PlaVeh = PlaVeh,
        CodMar = CodMar,
        CodMod = CodMod,
        CodCol = CodCol,
        AnoVeh = AnoVeh,
        CodCli = CodCli,
        Nulo = Nulo,
        DesVeh = DesVeh,
        KmsCam = KmsCam,
        TieCam = TieCam,
        TipCam = TipCam,
        Alerta = Alerta
    };
}
