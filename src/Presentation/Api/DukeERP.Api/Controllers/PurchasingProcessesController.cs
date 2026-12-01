using DukeERP.Api.Common;
using DukeERP.Api.Modules.InventoryProcesses.Contracts;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Procesos de compras: 12 Orden de compras (consulta 102), 13 Compras (consulta 37), 14 Devoluciones de compras
/// (consulta 38). Los lookups operativos también se autorizan con 15 Inventario inicial.
/// </summary>
[ApiController]
[Route("api/purchasing")]
public sealed class PurchasingProcessesController(PurchasingProcessService service, DocumentCancellationService cancellations) : ControllerBase
{
    [RequireAccess(12, AlternativeCodes = new[] { 13, 14, 15, 102, 37, 38 })]
    [HttpGet("lookups/suppliers")]
    public async Task<IActionResult> GetSuppliers([FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await service.SearchSuppliersAsync(search, cancellationToken));

    [RequireAccess(12, AlternativeCodes = new[] { 13, 14, 15, 102, 37, 38 })]
    [HttpGet("lookups/products")]
    public async Task<IActionResult> GetProducts([FromQuery] string? search, [FromQuery] int? warehouseId, CancellationToken cancellationToken) =>
        Ok(await service.SearchProductsAsync(search, warehouseId, cancellationToken));

    [RequireAccess(12, AlternativeCodes = new[] { 13, 14, 15, 102, 37, 38 })]
    [HttpGet("lookups/products/{productId:int}/units")]
    public async Task<IActionResult> GetUnits(int productId, CancellationToken cancellationToken) =>
        Ok(await service.GetUnitsAsync(productId, cancellationToken));

    [RequireAccess(12, AlternativeCodes = new[] { 13, 14, 15, 102, 37, 38 })]
    [HttpGet("lookups/warehouses")]
    public async Task<IActionResult> GetWarehouses(CancellationToken cancellationToken) =>
        Ok(await service.GetWarehousesAsync(cancellationToken));

    [RequireAccess(12, AlternativeCodes = new[] { 13, 14, 102, 37, 38 })]
    [HttpPost("quote")]
    public async Task<IActionResult> Quote([FromBody] PurchaseQuoteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await service.QuoteAsync(request.TaxMode, request.Freight, request.Lines, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(12, AlternativeCodes = new[] { 102 })]
    [HttpGet("orders/{number}/editable")]
    public async Task<IActionResult> GetEditableOrder(string number, CancellationToken cancellationToken)
    {
        var result = await service.GetEditableOrderAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(12, Capability.Crear)]
    [HttpPost("orders")]
    public async Task<IActionResult> CreateOrder([FromBody] PurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CreateOrderAsync(command, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(12, Capability.Modificar)]
    [HttpPut("orders/{number}")]
    public async Task<IActionResult> UpdateOrder(string number, [FromBody] PurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await service.UpdateOrderAsync(number, command, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(13, Capability.Crear)]
    [HttpPost("receipts")]
    public async Task<IActionResult> CreatePurchase([FromBody] PurchaseCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CreatePurchaseAsync(command, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(13, Capability.Cancelar, AlternativeCodes = new[] { 37 })]
    [HttpPost("receipts/{number}/cancel")]
    public async Task<IActionResult> CancelPurchase(string number, [FromBody] CancelDocumentCommand command, CancellationToken cancellationToken)
    {
        var result = await cancellations.CancelAsync(CancellableDocument.Purchase, number, command, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(14, AlternativeCodes = new[] { 38 })]
    [HttpGet("receipts/{number}/returnable")]
    public async Task<IActionResult> GetReturnable(string number, CancellationToken cancellationToken)
    {
        var result = await service.GetReturnableAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(14, Capability.Crear)]
    [HttpPost("returns")]
    public async Task<IActionResult> CreateReturn([FromBody] PurchaseReturnCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CreateReturnAsync(command, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(14, Capability.Cancelar, AlternativeCodes = new[] { 38 })]
    [HttpPost("returns/{number}/cancel")]
    public async Task<IActionResult> CancelReturn(string number, [FromBody] CancelDocumentCommand command, CancellationToken cancellationToken)
    {
        var result = await cancellations.CancelAsync(CancellableDocument.PurchaseReturn, number, command, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
