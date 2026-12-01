using DukeERP.Api.Common;
using DukeERP.Api.Modules.ContabilidadFiscal;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Modules.Accounting;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>626 Entrada de diario: modificar y anular asientos existentes.</summary>
[ApiController]
[Route("api/accounting/journal-entries")]
[Produces("application/json")]
public sealed class AccountingJournalOperationsController(IJournalEntryOperations operations) : ControllerBase
{
    [RequireAccess(626, Capability.Modificar)]
    [HttpPut("{number}")]
    public async Task<IActionResult> Update(string number, [FromBody] UpdateJournalEntryRequest request, CancellationToken cancellationToken)
    {
        if (ActorClaims.Actor(User) is not { } actor) return Unauthorized();
        var lines = (request.Lineas ?? []).Select(line => new JournalEntryLine(line.Cuenta, line.Debito, line.Credito, line.Orden)).ToArray();
        var result = await operations.UpdateAsync(new UpdateJournalEntryCommand(number, request.Fecha, request.Referencia,
            request.Concepto ?? "", request.Concepto2, request.Concepto3, request.NumeroNcf, actor, lines), cancellationToken);
        return result.IsSuccess ? Ok(new { numeroEntrada = result.Value }) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(626, Capability.Cancelar)]
    [HttpPost("{number}/cancel")]
    public async Task<IActionResult> Cancel(string number, [FromBody] CancelRequest request, CancellationToken cancellationToken)
    {
        if (ActorClaims.Actor(User) is not { } actor) return Unauthorized();
        var result = await operations.CancelAsync(new CancelJournalEntryCommand(number, request.Motivo ?? "", actor), cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error.ToProblemResult(HttpContext);
    }
}
