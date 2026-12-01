using DukeERP.Api.Common;
using DukeERP.Api.Modules.ContabilidadFiscal;
using DukeERP.Api.Modules.ContabilidadVehiculos;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>633 Pase a contabilidad: reglas, vista previa del asiento del día y posteo vía pa_con_registros.</summary>
[ApiController]
[Route("api/accounting/postings")]
[Produces("application/json")]
public sealed class AccountingPostingController(IAccountingPosting posting) : ControllerBase
{
    [RequireAccess(633, Capability.Consultar)]
    [HttpGet("rules")]
    public async Task<IActionResult> GetRules(CancellationToken cancellationToken) =>
        Ok(await posting.GetRulesAsync(cancellationToken));

    [RequireAccess(633, Capability.Consultar)]
    [HttpGet("preview")]
    public async Task<IActionResult> GetPreview([FromQuery(Name = "class")] string? postingClass, [FromQuery] DateOnly date,
        CancellationToken cancellationToken)
    {
        var result = await posting.PreviewAsync(postingClass ?? "", date, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(633, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] PostDayRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (ActorClaims.Actor(User) is not { } actor) return Unauthorized();
        var result = await posting.PostAsync(new PostDayCommand(request.Clase ?? "", request.Fecha, actor, request.AceptarReglasInferidas,
            request.DocumentosEsperados, request.TotalEsperado), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
