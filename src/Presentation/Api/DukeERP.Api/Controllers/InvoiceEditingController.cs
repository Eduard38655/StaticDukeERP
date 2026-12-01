using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Invoices;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Facturación (programa 7): facturar una cotización o un pedido y modificar una factura emitida.
/// Cargar el origen y convertir exigen crear en 7; cargar y guardar una modificación exigen modificar en 7.
/// </summary>
[ApiController]
[Route("api/invoices")]
public sealed class InvoiceEditingController(IInvoiceEditing editing) : ControllerBase
{
    [RequireAccess(7, Capability.Crear)]
    [HttpGet("sources/{type}/{number}")]
    public async Task<IActionResult> GetSource(string type, string number, CancellationToken cancellationToken)
    {
        var result = await editing.GetSourceAsync(type, number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(7, Capability.Crear)]
    [HttpPost("conversions")]
    public async Task<IActionResult> Convert([FromBody] ConvertToInvoiceCommand command, CancellationToken cancellationToken)
    {
        var result = await editing.ConvertAsync(command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? Created($"/api/invoices/{Uri.EscapeDataString(result.Value.Number)}", result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(7, Capability.Modificar)]
    [HttpGet("{number}/editable")]
    public async Task<IActionResult> GetEditable(string number, CancellationToken cancellationToken)
    {
        var result = await editing.GetEditableAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(7, Capability.Modificar)]
    [HttpPut("{number}")]
    public async Task<IActionResult> Update(string number, [FromBody] ModifyInvoiceCommand command, CancellationToken cancellationToken)
    {
        var result = await editing.ModifyAsync(number, command, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
