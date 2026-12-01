using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>Anulación de facturas (consulta 100 / proceso 7) con dbo.pa_inv_factura_cancelacion tal cual.</summary>
[ApiController]
[Route("api/invoices")]
public sealed class InvoiceCancellationController(DocumentCancellationService cancellations) : ControllerBase
{
    [RequireAccess(100, Capability.Cancelar, AlternativeCodes = new[] { 7 })]
    [HttpPost("{number}/cancel")]
    public async Task<IActionResult> Cancel(string number, [FromBody] CancelDocumentCommand command, CancellationToken cancellationToken)
    {
        var result = await cancellations.CancelAsync(CancellableDocument.Invoice, number, command, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
