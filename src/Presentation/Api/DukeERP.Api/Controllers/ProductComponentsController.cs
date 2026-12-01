using DukeERP.Api.Common;
using DukeERP.Api.Modules.Catalogos.Contracts;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>Programa 6 COMPONENTES POR PRODUCTO (dbo.invdbfcomponentes).</summary>
[ApiController]
[Route("api/catalogos/componentes")]
public sealed class ProductComponentsController(ComponenteService service) : ControllerBase
{
    [RequireAccess(6)]
    [HttpGet("{producto:int}")]
    public async Task<IActionResult> GetByProduct(int producto, CancellationToken cancellationToken) =>
        Ok(await service.ListarAsync(producto, cancellationToken));

    [RequireAccess(6)]
    [HttpGet("productos")]
    public async Task<IActionResult> SearchProducts([FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await service.BuscarProductosAsync(search, cancellationToken));

    [RequireAccess(6, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ComponenteRequest request, CancellationToken cancellationToken)
    {
        var result = await service.GuardarAsync(request.Producto, request.Componente, request.Cantidad, crear: true, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [RequireAccess(6, Capability.Modificar)]
    [HttpPut("{producto:int}/{componente:int}")]
    public async Task<IActionResult> Update(int producto, int componente, [FromBody] CantidadComponenteRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.GuardarAsync(producto, componente, request.Cantidad, crear: false, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(6, Capability.Cancelar)]
    [HttpDelete("{producto:int}/{componente:int}")]
    public async Task<IActionResult> Delete(int producto, int componente, CancellationToken cancellationToken)
    {
        var result = await service.EliminarAsync(producto, componente, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : NoContent();
    }
}
