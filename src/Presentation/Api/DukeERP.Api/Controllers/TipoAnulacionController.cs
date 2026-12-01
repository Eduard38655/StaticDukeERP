using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.TipoAnulacion;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/tipos-anulacion")]
public sealed class TipoAnulacionController(ITipoAnulacionQueries queries) : ControllerBase
{
    [RequireAccess(129, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetAllAsync(
            search,
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);

        return Ok(result);
    }

    [RequireAccess(129, Capability.Consultar)]
    [HttpGet("{codigo:int}")]
    public async Task<IActionResult> GetById(
        [FromRoute] int codigo,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetByIdAsync(codigo, cancellationToken);
        return result is null
            ? TipoAnulacionErrors.NotFound(codigo).ToProblemResult(HttpContext)
            : Ok(result);
    }

    [RequireAccess(129, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateTipoAnulacionRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.CreateAsync(request.Destip, cancellationToken);
        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : CreatedAtAction(nameof(GetById), new { codigo = result.Value!.CodTip }, result.Value);
    }

    [RequireAccess(129, Capability.Modificar)]
    [HttpPut("{codigo:int}")]
    public async Task<IActionResult> Update(
        [FromRoute] int codigo,
        [FromBody] UpdateTipoAnulacionRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.UpdateAsync(
            codigo,
            request.Destip,
            request.Nulo,
            cancellationToken);

        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : Ok(result.Value);
    }

    [RequireAccess(129, Capability.Cancelar)]
    [HttpDelete("{codigo:int}")]
    public async Task<IActionResult> Delete(
        [FromRoute] int codigo,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.DeleteAsync(codigo, cancellationToken);
        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : NoContent();
    }
}

public sealed record CreateTipoAnulacionRequest(string Destip);

public sealed record UpdateTipoAnulacionRequest(string Destip, int Nulo);
