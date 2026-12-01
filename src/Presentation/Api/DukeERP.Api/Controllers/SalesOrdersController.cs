using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.SalesOrders;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/sales-orders")]
public sealed class SalesOrdersController(ISalesOrderService service) : ControllerBase
{
    [RequireAccess(116, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int? customerId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await service.GetPagedAsync(
            search,
            customerId,
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);
        return Ok(result);
    }

    [RequireAccess(11, Capability.Consultar)]
    [HttpGet("next-number")]
    public async Task<IActionResult> GetNextNumber(CancellationToken cancellationToken = default)
    {
        var number = await service.GetNextNumberAsync(cancellationToken);
        return Ok(new { number });
    }

    [RequireAccess(11, Capability.Consultar)]
    [HttpGet("formats")]
    public async Task<IActionResult> GetFormats(CancellationToken cancellationToken = default)
    {
        var formats = await service.GetFormatsAsync(cancellationToken);
        return Ok(formats);
    }

    [RequireAccess(11, Capability.Consultar)]
    [HttpGet("customers")]
    public async Task<IActionResult> GetCustomers(
        [FromQuery] string? search,
        [FromQuery] string? searchBy,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var result = await service.SearchCustomersAsync(
            search,
            searchBy,
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);
        return Ok(result);
    }

    [RequireAccess(116, Capability.Consultar)]
    [HttpGet("{number}")]
    public async Task<IActionResult> GetById(string number, CancellationToken cancellationToken = default)
    {
        var order = await service.GetByNumberAsync(number, cancellationToken);
        return order is null
            ? SalesOrderErrors.NotFound(number).ToProblemResult(HttpContext)
            : Ok(order);
    }

    [RequireAccess(11, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] SaveSalesOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? CreatedAtAction(nameof(GetById), new { number = result.Value.Number }, result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(11, Capability.Modificar)]
    [HttpPut("{number}")]
    public async Task<IActionResult> Update(
        string number,
        [FromBody] SaveSalesOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.UpdateAsync(number, command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? Ok(result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(116, Capability.Cancelar)]
    [HttpPost("{number}/cancel")]
    public async Task<IActionResult> Cancel(
        string number,
        [FromBody] CancelSalesOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.CancelAsync(number, command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? Ok(result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }
    [RequireAccess(116, Capability.Imprimir)]
    [HttpGet("{number}/print")]
    public Task<IActionResult> GetForPrint(string number, CancellationToken cancellationToken) => GetById(number, cancellationToken);

}
