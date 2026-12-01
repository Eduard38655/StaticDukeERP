using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.InventoryReports;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Reportes de conduces INVREPCONDUCES001-004. El programa de reportes no tiene código en invdbfprogramas: se autoriza
/// con 36 Conduces (inferido), y también con 21 Ventas para quien consulta los reportes de ventas.
/// </summary>
[ApiController]
[Route("api/inventory/reports")]
[Produces("application/json")]
public sealed class DeliveryNoteReportsController(DeliveryNoteReportService reports) : ControllerBase
{
    [RequireAccess(36, AlternativeCodes = new[] { 21 })]
    [HttpGet("delivery-notes")]
    public async Task<IActionResult> GetDeliveryNotes([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
