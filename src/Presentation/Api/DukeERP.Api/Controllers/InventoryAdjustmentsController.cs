using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.InventoryAdjustments;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/inventory/adjustments")]
public sealed class InventoryAdjustmentsController(IAdjustmentService service) : ControllerBase
{
    [RequireAccess(9, Capability.Consultar)]
    [HttpGet("options")]
    public async Task<IActionResult> GetOptions(CancellationToken cancellationToken) =>
        Ok(await service.GetOptionsAsync(cancellationToken));

    [RequireAccess(9, Capability.Consultar)]
    [HttpGet("products")]
    public async Task<IActionResult> GetProducts([FromQuery] string? search, [FromQuery] int warehouseId, CancellationToken cancellationToken) =>
        Ok(await service.GetProductsAsync(search, warehouseId, cancellationToken));

    [RequireAccess(9, Capability.Consultar)]
    [HttpGet("products/{id:int}/units")]
    public async Task<IActionResult> GetUnits(int id, CancellationToken cancellationToken) =>
        Ok(await service.GetUnitsAsync(id, cancellationToken));

    [RequireAccess(34, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] AdjustmentFilter filter, CancellationToken cancellationToken) =>
        Ok(await service.GetAllAsync(filter, cancellationToken));

    [RequireAccess(34, Capability.Consultar)]
    [HttpGet("{number}")]
    public async Task<IActionResult> GetById(string number, CancellationToken cancellationToken)
    {
        var document = await service.GetByIdAsync(number, cancellationToken);
        return document is null ? AdjustmentErrors.NotFound(number).ToProblemResult(HttpContext) : Ok(document);
    }

    [RequireAccess(9, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateAdjustmentCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? CreatedAtAction(nameof(GetById), new { number = result.Value.Number }, result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(34, Capability.Cancelar)]
    [HttpPost("{number}/cancel")]
    public async Task<IActionResult> Cancel(string number, [FromBody] CancelAdjustmentCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CancelAsync(number, command, cancellationToken);
        return result.IsSuccess && result.Value is not null ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
    [RequireAccess(34, Capability.Imprimir)]
    [HttpGet("{number}/print")]
    public Task<IActionResult> GetForPrint(string number, CancellationToken cancellationToken) => GetById(number, cancellationToken);

}
