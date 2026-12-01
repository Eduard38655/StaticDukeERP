using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Application.Modules.InventoryTransfers;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Transferencias entre almacenes (INVPROTRANSFERENCIAS). El programa no tiene código en invdbfprogramas: inferido, se
/// autoriza con 9 Ajustes de inventario (proceso de movimiento) y 34 (consulta de ajustes), igual que los ajustes.
/// </summary>
[ApiController]
[Route("api/inventory/transfers")]
public sealed class InventoryTransfersController(InventoryTransferService service) : ControllerBase
{
    [RequireAccess(9, AlternativeCodes = new[] { 34 })]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] TransferFilter filter, CancellationToken cancellationToken)
    {
        var result = await service.GetAllAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(9, AlternativeCodes = new[] { 34 })]
    [HttpGet("{number}")]
    public async Task<IActionResult> GetById(string number, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(34, Capability.Imprimir, AlternativeCodes = new[] { 9 })]
    [HttpGet("{number}/print")]
    public async Task<IActionResult> Print(string number, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(9, Capability.Crear)]
    [HttpGet("lookups/warehouses")]
    public async Task<IActionResult> GetWarehouses(CancellationToken cancellationToken) =>
        Ok(await service.GetWarehousesAsync(cancellationToken));

    [RequireAccess(9, Capability.Crear)]
    [HttpGet("lookups/products")]
    public async Task<IActionResult> GetProducts([FromQuery] string? search, [FromQuery] int? warehouseId, CancellationToken cancellationToken) =>
        Ok(await service.SearchProductsAsync(search, warehouseId, cancellationToken));

    [RequireAccess(9, Capability.Crear)]
    [HttpGet("lookups/products/{productId:int}/units")]
    public async Task<IActionResult> GetUnits(int productId, CancellationToken cancellationToken) =>
        Ok(await service.GetUnitsAsync(productId, cancellationToken));

    [RequireAccess(9, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] TransferCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(34, Capability.Cancelar, AlternativeCodes = new[] { 9 })]
    [HttpPost("{number}/cancel")]
    public async Task<IActionResult> Cancel(string number, [FromBody] CancelDocumentCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CancelAsync(number, command, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
