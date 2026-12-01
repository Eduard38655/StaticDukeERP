using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.MarcaVehiculo;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/marcas-vehiculos")]
public sealed class MarcaVehiculoController(IMarcaVehiculoQueries queries) : ControllerBase
{
    [RequireAccess(126, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        return Ok(await queries.GetAllAsync(search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken));
    }

    [RequireAccess(126, Capability.Consultar)]
    [HttpGet("{marcaId:int}")]
    public async Task<IActionResult> GetById(int marcaId, CancellationToken cancellationToken = default)
    {
        var marca = await queries.GetByIdAsync(marcaId, cancellationToken);
        return marca is null
            ? MarcaVehiculoErrors.NotFound(marcaId).ToProblemResult(HttpContext)
            : Ok(marca);
    }

    [RequireAccess(126, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateMarcaVehiculoRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.CreateAsync(request.DesMar, cancellationToken);
        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : CreatedAtAction(nameof(GetById), new { marcaId = result.Value!.CodMar }, result.Value);
    }

    [RequireAccess(126, Capability.Modificar)]
    [HttpPut("{marcaId:int}")]
    public async Task<IActionResult> Update(
        int marcaId,
        [FromBody] UpdateMarcaVehiculoRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.UpdateAsync(marcaId, request.DesMar, request.Nulo, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(126, Capability.Cancelar)]
    [HttpDelete("{marcaId:int}")]
    public async Task<IActionResult> Delete(int marcaId, CancellationToken cancellationToken = default)
    {
        var result = await queries.DeleteAsync(marcaId, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : NoContent();
    }
}

public sealed record CreateMarcaVehiculoRequest(string DesMar);

public sealed record UpdateMarcaVehiculoRequest(string DesMar, int Nulo);
