using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.Modelo;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/modelos")]
public sealed class ModeloController(IModeloQueries modeloQueries) : ControllerBase
{
    [RequireAccess(127, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var modelos = await modeloQueries.GetAllModelosAsync(
            search,
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);

        return Ok(modelos);
    }

    [RequireAccess(127, Capability.Consultar)]
    [HttpGet("marcas")]
    public async Task<IActionResult> GetMarcas(CancellationToken cancellationToken)
    {
        return Ok(await modeloQueries.GetMarcasAsync(cancellationToken));
    }

    [RequireAccess(127, Capability.Consultar)]
    [HttpGet("{modeloId:int}")]
    public async Task<IActionResult> GetById(
        [FromRoute] int modeloId,
        CancellationToken cancellationToken)
    {
        var modelo = await modeloQueries.GetModeloByIdAsync(modeloId, cancellationToken);
        return modelo is null
            ? ModeloErrors.NotFound(modeloId).ToProblemResult(HttpContext)
            : Ok(modelo);
    }

    [RequireAccess(127, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateModeloRequest request,
        CancellationToken cancellationToken)
    {
        var result = await modeloQueries.CreateModeloAsync(
            request.CodMar,
            request.DesMod,
            cancellationToken);

        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : CreatedAtAction(nameof(GetById), new { modeloId = result.Value!.CodMod }, result.Value);
    }

    [RequireAccess(127, Capability.Modificar)]
    [HttpPut("{modeloId:int}")]
    public async Task<IActionResult> Update(
        [FromRoute] int modeloId,
        [FromBody] UpdateModeloRequest request,
        CancellationToken cancellationToken)
    {
        var result = await modeloQueries.UpdateModeloAsync(
            modeloId,
            request.CodMar,
            request.DesMod,
            request.Nulo,
            cancellationToken);

        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : Ok(result.Value);
    }

    [RequireAccess(127, Capability.Cancelar)]
    [HttpDelete("{modeloId:int}")]
    public async Task<IActionResult> Delete(
        [FromRoute] int modeloId,
        CancellationToken cancellationToken)
    {
        var result = await modeloQueries.DeleteModeloAsync(modeloId, cancellationToken);
        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : NoContent();
    }
}

public sealed record CreateModeloRequest(int CodMar, string DesMod);

public sealed record UpdateModeloRequest(int CodMar, string DesMod, int Nulo);
