using System.Globalization;
using System.Security.Claims;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.BancosProcesos;
using DukeERP.Application.Modules.CxpProcesos;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Procesos de Bancos: 425 movimientos (pa_ban_registros), 426 solicitud de cheques
/// (pa_ban_solicitud_cheques_cxp / _egresos), 427 cheques (pa_ban_registros tipo 1 + bandbfchequesConceptos)
/// y 428 conciliación (pa_ban_conciliacion).
/// </summary>
[ApiController]
[Route("api/banks/procesos")]
[Produces("application/json")]
public sealed class BankProcessesController(IBankProcesses processes, ICxpProcesses cxp) : ControllerBase
{
    [RequireAccess(425, Capability.Crear)]
    [HttpPost("movimientos")]
    public async Task<IActionResult> CreateMovement([FromBody] MovimientoBancarioInput input, CancellationToken cancellationToken) =>
        input.Tipo == BancosProcesosRules.TipoCheque
            ? CxpProcesosRules.Invalido("Los cheques se emiten desde el proceso de cheques (427).").ToProblemResult(HttpContext)
            : await WithUser(user => processes.CreateMovementAsync(input, user, cancellationToken), created: true);

    [RequireAccess(425, Capability.Modificar, AlternativeCodes = new[] { 427 })]
    [HttpPut("movimientos/{number:int}")]
    public async Task<IActionResult> UpdateMovement(int number, [FromBody] MovimientoBancarioInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.UpdateMovementAsync(number, input, user, cancellationToken));

    [RequireAccess(425, Capability.Cancelar, AlternativeCodes = new[] { 427 })]
    [HttpPost("movimientos/{number:int}/cancel")]
    public async Task<IActionResult> CancelMovement(int number, [FromBody] CancelacionInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.CancelMovementAsync(number, input, user, cancellationToken));

    [RequireAccess(427, Capability.Crear)]
    [HttpPost("cheques")]
    public async Task<IActionResult> CreateCheck([FromBody] MovimientoBancarioInput input, CancellationToken cancellationToken) =>
        input.Tipo != BancosProcesosRules.TipoCheque
            ? CxpProcesosRules.Invalido("El cheque debe usar el tipo de movimiento 1 (cheques).").ToProblemResult(HttpContext)
            : await WithUser(user => processes.CreateMovementAsync(input, user, cancellationToken), created: true);

    [RequireAccess(426, Capability.Crear, AlternativeCodes = new[] { 69, 71 })]
    [HttpPost("solicitudes")]
    public async Task<IActionResult> CreateCheckRequest([FromBody] SolicitudChequeInput input, CancellationToken cancellationToken) =>
        await WithUser(user => cxp.CreateCheckRequestAsync(input, user, cancellationToken), created: true);

    [RequireAccess(426, Capability.Modificar)]
    [HttpPut("solicitudes/{number}")]
    public async Task<IActionResult> UpdateCheckRequest(string number, [FromBody] SolicitudChequeInput input, CancellationToken cancellationToken) =>
        await WithUser(user => cxp.UpdateCheckRequestAsync(number, input, user, cancellationToken));

    [RequireAccess(426, Capability.Cancelar)]
    [HttpPost("solicitudes/{number}/cancel")]
    public async Task<IActionResult> CancelCheckRequest(string number, [FromBody] CancelacionInput input, CancellationToken cancellationToken) =>
        await WithUser(user => cxp.CancelCheckRequestAsync(number, input, user, cancellationToken));

    [RequireAccess(428, AlternativeCodes = new[] { 478 })]
    [HttpGet("conciliacion/preparar")]
    public async Task<IActionResult> PrepareReconciliation([FromQuery] int cuenta, [FromQuery] DateTime fecha, CancellationToken cancellationToken)
    {
        var result = await processes.PrepareReconciliationAsync(cuenta, fecha, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(428, Capability.Crear)]
    [HttpPost("conciliacion")]
    public async Task<IActionResult> CreateReconciliation([FromBody] ConciliacionInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.CreateReconciliationAsync(input, user, cancellationToken), created: true);

    private async Task<IActionResult> WithUser(Func<int, Task<Result<DocumentoGuardado>>> action, bool created = false)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var user) || user <= 0)
            return Unauthorized();
        var result = await action(user);
        if (!result.IsSuccess) return result.Error.ToProblemResult(HttpContext);
        return created ? StatusCode(StatusCodes.Status201Created, result.Value) : Ok(result.Value);
    }
}
