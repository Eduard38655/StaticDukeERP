using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Facturacion;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Listas de precios y precios especiales. El legacy no tiene programa propio en invdbfprogramas: se usan PRODUCTOS (1)
/// y CAMBIO DE PRECIO (704) [inferido]. Consultar con 1 o 704; crear/modificar/anular con el mismo permiso en 1 o 704.
/// </summary>
[ApiController]
[Route("api/price-lists")]
public sealed class PriceListsController(PriceListService service) : ControllerBase
{
    [RequireAccess(1, AlternativeCodes = new[] { 704 })]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] bool includeCanceled = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await service.ListAsync(search, includeCanceled, page, pageSize, cancellationToken));

    [RequireAccess(1, AlternativeCodes = new[] { 704 })]
    [HttpGet("{number:int}")]
    public async Task<IActionResult> GetById(int number, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(1, Capability.Crear, AlternativeCodes = new[] { 704 })]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SavePriceListCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess ? Created($"/api/price-lists/{result.Value}", new { number = result.Value }) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(1, Capability.Modificar, AlternativeCodes = new[] { 704 })]
    [HttpPut("{number:int}")]
    public async Task<IActionResult> Update(int number, [FromBody] SavePriceListCommand command, CancellationToken cancellationToken)
    {
        var result = await service.UpdateAsync(number, command, cancellationToken);
        return result.IsSuccess ? Ok(new { number = result.Value }) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(1, Capability.Cancelar, AlternativeCodes = new[] { 704 })]
    [HttpPost("{number:int}/cancel")]
    public async Task<IActionResult> Cancel(int number, CancellationToken cancellationToken)
    {
        var result = await service.CancelAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(new { number = result.Value }) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(1, AlternativeCodes = new[] { 704 })]
    [HttpGet("unit-prices")]
    public async Task<IActionResult> GetUnitPrices([FromQuery] string? search, [FromQuery] bool onlySpecial = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await service.ListUnitPricesAsync(search, onlySpecial, page, pageSize, cancellationToken));

    [RequireAccess(1, Capability.Modificar, AlternativeCodes = new[] { 704 })]
    [HttpPut("unit-prices")]
    public async Task<IActionResult> UpdateUnitPrices([FromBody] IReadOnlyList<SpecialPriceChange> changes, CancellationToken cancellationToken)
    {
        var result = await service.UpdateSpecialPricesAsync(changes, cancellationToken);
        return result.IsSuccess ? Ok(new { updated = result.Value }) : result.Error.ToProblemResult(HttpContext);
    }

    /// <summary>Precio sugerido para cliente/producto/unidad (cotización 10, pedido 11 o factura 7 también pueden consultarlo).</summary>
    [RequireAccess(1, AlternativeCodes = new[] { 704, 7, 10, 11 })]
    [HttpGet("resolve")]
    public async Task<IActionResult> Resolve([FromQuery] int customerId, [FromQuery] int productId, [FromQuery] int unitId,
        [FromQuery] int invoiceKind = 0, [FromQuery] int? listNumber = null, CancellationToken cancellationToken = default)
    {
        var result = await service.ResolveAsync(customerId, productId, unitId, invoiceKind, listNumber, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
