using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.Color;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/colores")]
public sealed class ColorController(IColorQueries colorQueries) : ControllerBase
{
    [RequireAccess(128, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var colors = await colorQueries.GetAllColorsAsync(
            search,
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);

        return Ok(colors);
    }

    [RequireAccess(128, Capability.Consultar)]
    [HttpGet("{colorId:int}")]
    public async Task<IActionResult> GetById(
        [FromRoute] int colorId,
        CancellationToken cancellationToken)
    {
        var color = await colorQueries.GetColorByIdAsync(colorId, cancellationToken);
        return color is null
            ? ColorErrors.NotFound(colorId).ToProblemResult(HttpContext)
            : Ok(color);
    }

    [RequireAccess(128, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateColorRequest request,
        CancellationToken cancellationToken)
    {
        var result = await colorQueries.CreateColorAsync(request.DesCol, cancellationToken);

        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : CreatedAtAction(nameof(GetById), new { colorId = result.Value!.CodCol }, result.Value);
    }

    [RequireAccess(128, Capability.Modificar)]
    [HttpPut("{colorId:int}")]
    public async Task<IActionResult> Update(
        [FromRoute] int colorId,
        [FromBody] UpdateColorRequest request,
        CancellationToken cancellationToken)
    {
        var result = await colorQueries.UpdateColorAsync(
            colorId,
            request.DesCol,
            request.Nulo,
            cancellationToken);

        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : Ok(result.Value);
    }

    [RequireAccess(128, Capability.Cancelar)]
    [HttpDelete("{colorId:int}")]
    public async Task<IActionResult> Delete(
        [FromRoute] int colorId,
        CancellationToken cancellationToken)
    {
        var result = await colorQueries.DeleteColorAsync(colorId, cancellationToken);
        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : NoContent();
    }
}

public sealed record CreateColorRequest(string DesCol);

public sealed record UpdateColorRequest(string DesCol, int Nulo);
