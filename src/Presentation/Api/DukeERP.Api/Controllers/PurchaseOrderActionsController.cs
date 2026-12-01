using System.Globalization;
using System.Security.Claims;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.PurchaseOrders;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/purchasing/orders")]
public sealed class PurchaseOrderActionsController(IPurchaseOrderActions actions) : ControllerBase
{
    [RequireAccess(12, Capability.Consultar, AlternativeCodes = new[] { 102 })]
    [HttpGet("{number}/review-state")]
    public async Task<IActionResult> GetReviewState(string number, CancellationToken cancellationToken)
    {
        var result = await actions.GetReviewStateAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(12, Capability.Cancelar, AlternativeCodes = new[] { 102 })]
    [HttpPost("{number}/cancel")]
    public async Task<IActionResult> Cancel(string number, [FromBody] CancelPurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var actor) || actor <= 0)
            return Error.Unauthorized("PurchaseOrders.ActorRequired", "Se requiere un usuario autenticado válido.").ToProblemResult(HttpContext);
        var result = await actions.CancelAsync(number, command, actor, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
