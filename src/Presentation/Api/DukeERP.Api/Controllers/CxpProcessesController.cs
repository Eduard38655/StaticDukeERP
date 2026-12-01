using System.Globalization;
using System.Security.Claims;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.CxpProcesos;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Procesos de Cuentas por pagar sobre los procedimientos legacy: 68 registro de facturas
/// (pa_cxp_registros_facturas / pa_cxp_registros_cancelacion), 69 pagos (pa_cxp_pagos, pa_cxp_pagos_adelantados,
/// pa_cxp_aplicar_depositos), 70 notas de débito/crédito (pa_cxp_debcre) y 71 recibos de egresos (pa_cxp_egresos).
/// Las consultas usan 79-82 como alternativa a su proceso.
/// </summary>
[ApiController]
[Route("api/cxp/procesos")]
[Produces("application/json")]
public sealed class CxpProcessesController(ICxpProcesses processes) : ControllerBase
{
    [RequireAccess(68, AlternativeCodes = new[] { 69, 70, 71, 72, 79, 80, 81, 82, 426 })]
    [HttpGet("contexto")]
    public async Task<IActionResult> GetContext(CancellationToken cancellationToken) =>
        Respond(await processes.GetContextAsync(cancellationToken));

    [RequireAccess(68, AlternativeCodes = new[] { 69, 70, 71, 425, 426, 427 })]
    [HttpGet("cuentas-contables")]
    public async Task<IActionResult> SearchAccounts([FromQuery] string? search, CancellationToken cancellationToken) =>
        Respond(await processes.SearchAccountsAsync(search, cancellationToken));

    [RequireAccess(68, AlternativeCodes = new[] { 69, 70, 79, 80, 81, 426 })]
    [HttpGet("suplidores/{supplierId:int}")]
    public async Task<IActionResult> GetSupplier(int supplierId, [FromQuery] int moneda = 1, CancellationToken cancellationToken = default) =>
        Respond(await processes.GetSupplierAsync(supplierId, moneda, cancellationToken));

    [RequireAccess(69, AlternativeCodes = new[] { 70, 426, 80 })]
    [HttpGet("suplidores/{supplierId:int}/facturas-pendientes")]
    public async Task<IActionResult> GetPendingInvoices(int supplierId, [FromQuery] int moneda = 1, CancellationToken cancellationToken = default) =>
        Respond(await processes.GetPendingInvoicesAsync(supplierId, moneda, cancellationToken));

    [RequireAccess(70, AlternativeCodes = new[] { 81 })]
    [HttpGet("suplidores/{supplierId:int}/facturas")]
    public async Task<IActionResult> GetSupplierInvoices(int supplierId, [FromQuery] int moneda = 1, CancellationToken cancellationToken = default) =>
        Respond(await processes.GetSupplierInvoicesAsync(supplierId, moneda, cancellationToken));

    [RequireAccess(69, AlternativeCodes = new[] { 80 })]
    [HttpGet("suplidores/{supplierId:int}/adelantos")]
    public async Task<IActionResult> GetPendingAdvances(int supplierId, [FromQuery] int moneda = 1, CancellationToken cancellationToken = default) =>
        Respond(await processes.GetPendingAdvancesAsync(supplierId, moneda, cancellationToken));

    [RequireAccess(79, AlternativeCodes = new[] { 68 })]
    [HttpGet("registros/{number}")]
    public async Task<IActionResult> GetRecord(string number, CancellationToken cancellationToken) =>
        Respond(await processes.GetRecordAsync(number, cancellationToken));

    [RequireAccess(68, Capability.Crear)]
    [HttpPost("registros")]
    public async Task<IActionResult> CreateRecord([FromBody] RegistroFacturaInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.CreateRecordAsync(input, user, cancellationToken), created: true);

    [RequireAccess(68, Capability.Modificar)]
    [HttpPut("registros/{number}")]
    public async Task<IActionResult> UpdateRecord(string number, [FromBody] RegistroFacturaInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.UpdateRecordAsync(number, input, user, cancellationToken));

    [RequireAccess(68, Capability.Cancelar)]
    [HttpPost("registros/{number}/cancel")]
    public async Task<IActionResult> CancelRecord(string number, [FromBody] CancelacionInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.CancelRecordAsync(number, input, user, cancellationToken));

    [RequireAccess(80, AlternativeCodes = new[] { 69 })]
    [HttpGet("pagos")]
    public async Task<IActionResult> GetPayments([FromQuery] CxpPagoFiltro filter, CancellationToken cancellationToken)
    {
        if (filter.Desde is { } desde && filter.Hasta is { } hasta && desde > hasta)
            return CxpProcesosRules.Invalido("La fecha inicial no puede ser posterior a la final.").ToProblemResult(HttpContext);
        if (filter.Search?.Length > 100)
            return CxpProcesosRules.Invalido("La búsqueda es demasiado larga.").ToProblemResult(HttpContext);
        return Respond(await processes.GetPaymentsAsync(filter, cancellationToken));
    }

    [RequireAccess(80, AlternativeCodes = new[] { 69 })]
    [HttpGet("pagos/{number}")]
    public async Task<IActionResult> GetPayment(string number, CancellationToken cancellationToken) =>
        Respond(await processes.GetPaymentAsync(number, cancellationToken));

    [RequireAccess(69, Capability.Crear)]
    [HttpPost("pagos")]
    public async Task<IActionResult> CreatePayment([FromBody] PagoFacturasInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.CreatePaymentAsync(input, user, cancellationToken), created: true);

    [RequireAccess(69, Capability.Cancelar)]
    [HttpPost("pagos/{number}/cancel")]
    public async Task<IActionResult> CancelPayment(string number, [FromBody] CancelacionInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.CancelPaymentAsync(number, input, user, cancellationToken));

    [RequireAccess(69, Capability.Crear)]
    [HttpPost("pagos-adelantados")]
    public async Task<IActionResult> CreateAdvance([FromBody] PagoAdelantadoInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.CreateAdvanceAsync(input, user, cancellationToken), created: true);

    [RequireAccess(69, Capability.Crear)]
    [HttpPost("pagos-adelantados/aplicaciones")]
    public async Task<IActionResult> ApplyAdvances([FromBody] AplicacionAdelantosInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.ApplyAdvancesAsync(input, user, cancellationToken), created: true);

    [RequireAccess(70, Capability.Crear)]
    [HttpPost("notas")]
    public async Task<IActionResult> CreateNote([FromBody] NotaDebCreInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.CreateNoteAsync(input, user, cancellationToken), created: true);

    [RequireAccess(70, Capability.Cancelar)]
    [HttpPost("notas/{number}/cancel")]
    public async Task<IActionResult> CancelNote(string number, [FromBody] CancelacionInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.CancelNoteAsync(number, input, user, cancellationToken));

    [RequireAccess(71, Capability.Crear)]
    [HttpPost("egresos")]
    public async Task<IActionResult> CreateExpense([FromBody] EgresoInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.CreateExpenseAsync(input, user, cancellationToken), created: true);

    [RequireAccess(71, Capability.Modificar)]
    [HttpPut("egresos/{number}")]
    public async Task<IActionResult> UpdateExpense(string number, [FromBody] EgresoInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.UpdateExpenseAsync(number, input, user, cancellationToken));

    [RequireAccess(71, Capability.Cancelar)]
    [HttpPost("egresos/{number}/cancel")]
    public async Task<IActionResult> CancelExpense(string number, [FromBody] CancelacionInput input, CancellationToken cancellationToken) =>
        await WithUser(user => processes.CancelExpenseAsync(number, input, user, cancellationToken));

    private IActionResult Respond<T>(Result<T> result) =>
        result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);

    private async Task<IActionResult> WithUser(Func<int, Task<Result<DocumentoGuardado>>> action, bool created = false)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var user) || user <= 0)
            return Unauthorized();
        var result = await action(user);
        if (!result.IsSuccess) return result.Error.ToProblemResult(HttpContext);
        return created ? StatusCode(StatusCodes.Status201Created, result.Value) : Ok(result.Value);
    }
}
