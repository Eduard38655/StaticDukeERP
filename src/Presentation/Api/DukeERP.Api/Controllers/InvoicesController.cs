using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.Invoices;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/invoices")]
public sealed class InvoicesController(IInvoiceService service) : ControllerBase
{
    [RequireAccess(7, Capability.Crear)]
    [HttpPost("general")]
    public async Task<IActionResult> CreateGeneral(
        [FromBody] CreateGeneralInvoiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.CreateGeneralAsync(command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? CreatedAtAction(nameof(GetById), new { number = result.Value.Number }, result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(100, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetPaged(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await service.GetPagedAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(7, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateInvoiceDirectCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? CreatedAtAction(nameof(GetForPrint), new { number = result.Value.Number }, result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(7, Capability.Crear)]
    [HttpPost("from-pre-invoice")]
    public async Task<IActionResult> CreateFromPreInvoice(
        [FromBody] CreateInvoiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.CreateFromPreInvoiceAsync(command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? CreatedAtAction(nameof(GetForPrint), new { number = result.Value.Number }, result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(100, Capability.Consultar)]
    [HttpGet("{number}")]
    public async Task<IActionResult> GetById(string number, CancellationToken cancellationToken = default)
    {
        var invoice = await service.GetForPrintAsync(number, cancellationToken);
        return invoice is null
            ? InvoiceErrors.NotFound(number).ToProblemResult(HttpContext)
            : Ok(invoice);
    }

    [RequireAccess(100, Capability.Imprimir)]
    [HttpGet("{number}/print")]
    public async Task<IActionResult> GetForPrint(string number, CancellationToken cancellationToken = default)
    {
        var invoice = await service.GetForPrintAsync(number, cancellationToken);
        return invoice is null
            ? InvoiceErrors.NotFound(number).ToProblemResult(HttpContext)
            : Ok(invoice);
    }
}
