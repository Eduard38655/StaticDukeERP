using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.SalesReturns;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/sales-returns")]
public sealed class SalesReturnsController(ISalesReturnService service) : ControllerBase
{
    [RequireAccess(8, Capability.Consultar)]
    [HttpGet("invoices")]
    public async Task<IActionResult> GetInvoices(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await service.GetInvoicesAsync(search, page, pageSize, cancellationToken));

    [RequireAccess(8, Capability.Consultar)]
    [HttpGet("invoices/{number}")]
    public async Task<IActionResult> GetInvoice(string number, CancellationToken cancellationToken = default)
    {
        var invoice = await service.GetInvoiceAsync(number, cancellationToken);
        return invoice is null
            ? SalesReturnErrors.InvoiceNotFound(number).ToProblemResult(HttpContext)
            : Ok(invoice);
    }

    [RequireAccess(8, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateSalesReturnCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? CreatedAtAction(nameof(GetForPrint), new { number = result.Value.Number }, result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(115, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetReturns(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await service.GetReturnsAsync(search, page, pageSize, cancellationToken));

    [RequireAccess(115, Capability.Imprimir)]
    [HttpGet("{number}/print")]
    public async Task<IActionResult> GetForPrint(string number, CancellationToken cancellationToken = default)
    {
        var salesReturn = await service.GetForPrintAsync(number, cancellationToken);
        return salesReturn is null
            ? SalesReturnErrors.ReturnNotFound(number).ToProblemResult(HttpContext)
            : Ok(salesReturn);
    }

    [RequireAccess(115, Capability.Cancelar)]
    [HttpPost("{number}/cancel")]
    public async Task<IActionResult> Cancel(
        string number,
        [FromBody] CancelSalesReturnCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.CancelAsync(number, command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? Ok(result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }
}
