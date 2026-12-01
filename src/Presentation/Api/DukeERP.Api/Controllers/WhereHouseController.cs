using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.WhereHouse;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Mantenimiento de almacenes (Duke_Comun). Sigue bloqueado con -1 a propósito: invdbfprogramas no tiene ningún programa de
/// almacenes (revisado 2026-11-05) y el legacy no lo expone en sus menús; asignarle un código ajeno abriría escrituras
/// sobre datos maestros compartidos sin un permiso legacy verificable. Habilitarlo requiere una decisión del usuario.
/// </summary>
[ApiController]
[Route("api/whereHouse")]
public sealed class WhereHouseController(IWhereHouseQuery whereHouseQuery) : ControllerBase
{

    [RequireAccess(-1, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var warehouses = await whereHouseQuery.GetAllWhereHousesAsync(
            search,
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);
        return Ok(warehouses);
    }

    [RequireAccess(-1, Capability.Consultar)]
    [HttpGet("{almacenId:int}")]
    public async Task<IActionResult> GetById(
        [FromRoute] int almacenId,
        CancellationToken cancellationToken)
    {
        var warehouse = await whereHouseQuery.GetWhereHouseByIdAsync(
            almacenId,
            cancellationToken);
        return warehouse is null
            ? WhereHouseErrors.NotFound(almacenId).ToProblemResult(HttpContext)
            : Ok(warehouse);
    }

    [RequireAccess(-1, Capability.Consultar)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateAlmacenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await whereHouseQuery.CreateWhereHouseAsync(
            request.DesAlm,
            cancellationToken);
        if (result.IsFailure)
        {
            return result.Error.ToProblemResult(HttpContext);
        }

        return CreatedAtAction(
            nameof(GetById),
            new { almacenId = result.Value!.CodAlm },
            result.Value);
    }

    [RequireAccess(-1, Capability.Consultar)]
    [HttpPut("{almacenId:int}")]
    public async Task<IActionResult> Update(
        [FromRoute] int almacenId,
        [FromBody] UpdateAlmacenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await whereHouseQuery.UpdateWhereHouseAsync(
            almacenId,
            request.DesAlm,
            request.Nulo,
            cancellationToken);
        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : Ok(result.Value);
    }

    [RequireAccess(-1, Capability.Consultar)]
    [HttpDelete("{almacenId:int}")]
    public async Task<IActionResult> Delete(
        [FromRoute] int almacenId,
        CancellationToken cancellationToken)
    {
        var result = await whereHouseQuery.DeleteWhereHouseAsync(
            almacenId,
            cancellationToken);
        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : NoContent();
    }
}

public sealed record CreateAlmacenRequest(string DesAlm);

public sealed record UpdateAlmacenRequest(string DesAlm, int Nulo);
