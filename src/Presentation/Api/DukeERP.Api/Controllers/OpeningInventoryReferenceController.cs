using System.Globalization;
using System.Security.Claims;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.OpeningInventory;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/inventory/opening-balances")]
public sealed class OpeningInventoryReferenceController(IOpeningReferenceActions actions) : ControllerBase
{
    [RequireAccess(15, Capability.Consultar)]
    [HttpGet("{number}/reference-review")]
    public async Task<IActionResult> GetReview(string number, CancellationToken cancellationToken)
    {
        var result = await actions.GetReviewAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(15, Capability.Modificar)]
    [HttpPut("{number}/reference")]
    public async Task<IActionResult> Update(string number, [FromBody] UpdateOpeningReferenceCommand command, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var actor) || actor <= 0)
            return Error.Unauthorized("OpeningReference.ActorRequired", "Se requiere un usuario autenticado válido.").ToProblemResult(HttpContext);
        var result = await actions.UpdateAsync(number, command, actor, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
