using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Facturacion;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Comisiones por cobros (FRX CXCREPCOMISIONES001/004/005). Sin programa propio: reporte RECIBOS DE INGRESOS de CxC (53),
/// con la consulta de recibos (60) como alternativa [inferido].
/// </summary>
[ApiController]
[Route("api/commissions")]
public sealed class CommissionsController(CommissionService service) : ControllerBase
{
    [RequireAccess(53, AlternativeCodes = new[] { 60 })]
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] int? sellerId,
        [FromQuery] string basis = "gross", [FromQuery] decimal[]? rates = null, CancellationToken cancellationToken = default)
    {
        var result = await service.ReportAsync(new CommissionQuery
        {
            From = from, To = to, SellerId = sellerId, Basis = basis, Rates = rates ?? []
        }, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
