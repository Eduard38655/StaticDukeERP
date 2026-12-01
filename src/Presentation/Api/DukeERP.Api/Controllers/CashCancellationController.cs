using System.Globalization;
using System.Security.Claims;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.CashReconciliations;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/cash-reconciliations")]
public sealed class CashCancellationController(ICashCancellationService service) : ControllerBase
{
    [RequireAccess(101)]
    [HttpGet("{number}/review-state")]
    public async Task<IActionResult> GetReview(string number, CancellationToken cancellationToken)
    {
        var result = await service.GetReviewAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(101, Capability.Cancelar)]
    [HttpPost("{number}/cancel")]
    public async Task<IActionResult> Cancel(string number, [FromBody] CashCancelCommand command, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var actorId) || actorId <= 0)
            return Unauthorized();
        var result = await service.CancelAsync(number, command, actorId, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
