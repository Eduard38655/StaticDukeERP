using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>36 Conduces (consulta y proceso: crear desde factura, anular e imprimir).</summary>
[ApiController]
[Route("api/delivery-notes")]
public sealed class DeliveryNotesController(DeliveryNoteService service, DocumentCancellationService cancellations) : ControllerBase
{
    [RequireAccess(36)]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] DeliveryNoteFilter filter, CancellationToken cancellationToken)
    {
        var result = await service.GetAllAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(36)]
    [HttpGet("{number}")]
    public async Task<IActionResult> GetById(string number, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(36, Capability.Imprimir)]
    [HttpGet("{number}/print")]
    public async Task<IActionResult> Print(string number, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(36, Capability.Crear)]
    [HttpGet("invoices/{invoiceNumber}")]
    public async Task<IActionResult> GetDeliverable(string invoiceNumber, CancellationToken cancellationToken)
    {
        var result = await service.GetDeliverableAsync(invoiceNumber, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(36, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] DeliveryNoteCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(36, Capability.Cancelar)]
    [HttpPost("{number}/cancel")]
    public async Task<IActionResult> Cancel(string number, [FromBody] CancelDocumentCommand command, CancellationToken cancellationToken)
    {
        var result = await cancellations.CancelAsync(CancellableDocument.DeliveryNote, number, command, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
