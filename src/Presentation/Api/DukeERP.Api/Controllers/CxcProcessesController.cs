using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Cxc;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.Cxc;

/// <summary>
/// Procesos y consultas de cuentas por cobrar. Códigos de nomdbfpermisos (proceso / consulta):
/// registros de facturas 45/59, recibos de ingresos 46/60, notas de débito/crédito 47/61, otros ingresos 48/62,
/// cheques devueltos 49/63, cheques futuros 104/109 y cobros por adelantado 106/110. Crear y anular exigen el código
/// de proceso; ver e imprimir un documento acepta la consulta o el proceso.
/// </summary>
[ApiController]
[Route("api/cxc/processes")]
[Produces("application/json")]
public sealed class CxcProcessesController(ICxcProcesses processes) : ControllerBase
{
    [RequireAccess(45, AlternativeCodes = new[] { 46, 47, 48, 49, 104, 106, 59, 60, 61, 62, 63, 109, 110 })]
    [HttpGet("catalogs")]
    public async Task<IActionResult> GetCatalogs(CancellationToken cancellationToken) =>
        Reply(await processes.GetCatalogsAsync(cancellationToken));

    [RequireAccess(46, AlternativeCodes = new[] { 47, 104, 106 })]
    [HttpGet("customers/{customerId:int}/pending-invoices")]
    public async Task<IActionResult> GetPendingInvoices(int customerId, [FromQuery] int? currency, CancellationToken cancellationToken) =>
        Reply(await processes.GetPendingInvoicesAsync(customerId, currency, cancellationToken));

    [RequireAccess(106, AlternativeCodes = new[] { 110 })]
    [HttpGet("customers/{customerId:int}/advances")]
    public async Task<IActionResult> GetOpenAdvances(int customerId, CancellationToken cancellationToken) =>
        Reply(await processes.GetOpenAdvancesAsync(customerId, cancellationToken));

    // ---- 45 Registros de facturas ----
    [RequireAccess(45, Capability.Crear)]
    [HttpPost("invoice-records/preview")]
    public Task<IActionResult> PreviewInvoiceRecord([FromBody] CxcInvoiceRecordCommand command, CancellationToken cancellationToken) =>
        Preview(CxcDocumentKinds.InvoiceRecords, command, cancellationToken);

    [RequireAccess(45, Capability.Crear)]
    [HttpPost("invoice-records")]
    public Task<IActionResult> CreateInvoiceRecord([FromBody] CxcInvoiceRecordCommand command, CancellationToken cancellationToken) =>
        Create(CxcDocumentKinds.InvoiceRecords, command, cancellationToken);

    [RequireAccess(59, AlternativeCodes = new[] { 45 })]
    [HttpGet("invoice-records/{number}")]
    public Task<IActionResult> GetInvoiceRecord(string number, CancellationToken cancellationToken) =>
        Detail(CxcDocumentKinds.InvoiceRecords, number, cancellationToken);

    [RequireAccess(45, Capability.Cancelar)]
    [HttpPost("invoice-records/{number}/cancel")]
    public Task<IActionResult> CancelInvoiceRecord(string number, [FromBody] CxcCancelCommand command, CancellationToken cancellationToken) =>
        Cancel(CxcDocumentKinds.InvoiceRecords, number, command, cancellationToken);

    // ---- 46 Recibos de ingresos ----
    [RequireAccess(46, Capability.Crear)]
    [HttpPost("collections/preview")]
    public Task<IActionResult> PreviewCollection([FromBody] CxcCollectionCommand command, CancellationToken cancellationToken) =>
        Preview(CxcDocumentKinds.Collections, command, cancellationToken);

    [RequireAccess(46, Capability.Crear)]
    [HttpPost("collections")]
    public Task<IActionResult> CreateCollection([FromBody] CxcCollectionCommand command, CancellationToken cancellationToken) =>
        Create(CxcDocumentKinds.Collections, command, cancellationToken);

    [RequireAccess(60, AlternativeCodes = new[] { 46 })]
    [HttpGet("collections/{number}")]
    public Task<IActionResult> GetCollection(string number, CancellationToken cancellationToken) =>
        Detail(CxcDocumentKinds.Collections, number, cancellationToken);

    [RequireAccess(46, Capability.Cancelar)]
    [HttpPost("collections/{number}/cancel")]
    public Task<IActionResult> CancelCollection(string number, [FromBody] CxcCancelCommand command, CancellationToken cancellationToken) =>
        Cancel(CxcDocumentKinds.Collections, number, command, cancellationToken);

    // ---- 47 Notas de débito / crédito ----
    [RequireAccess(47, Capability.Crear)]
    [HttpPost("notes/preview")]
    public Task<IActionResult> PreviewNote([FromBody] CxcNoteCommand command, CancellationToken cancellationToken) =>
        Preview(CxcDocumentKinds.Notes, command, cancellationToken);

    [RequireAccess(47, Capability.Crear)]
    [HttpPost("notes")]
    public Task<IActionResult> CreateNote([FromBody] CxcNoteCommand command, CancellationToken cancellationToken) =>
        Create(CxcDocumentKinds.Notes, command, cancellationToken);

    [RequireAccess(61, AlternativeCodes = new[] { 47 })]
    [HttpGet("notes/{number}")]
    public Task<IActionResult> GetNote(string number, CancellationToken cancellationToken) =>
        Detail(CxcDocumentKinds.Notes, number, cancellationToken);

    [RequireAccess(47, Capability.Cancelar)]
    [HttpPost("notes/{number}/cancel")]
    public Task<IActionResult> CancelNote(string number, [FromBody] CxcCancelCommand command, CancellationToken cancellationToken) =>
        Cancel(CxcDocumentKinds.Notes, number, command, cancellationToken);

    // ---- 48 Otros ingresos ----
    [RequireAccess(48, Capability.Crear)]
    [HttpPost("other-income/preview")]
    public Task<IActionResult> PreviewOtherIncome([FromBody] CxcOtherIncomeCommand command, CancellationToken cancellationToken) =>
        Preview(CxcDocumentKinds.OtherIncome, command, cancellationToken);

    [RequireAccess(48, Capability.Crear)]
    [HttpPost("other-income")]
    public Task<IActionResult> CreateOtherIncome([FromBody] CxcOtherIncomeCommand command, CancellationToken cancellationToken) =>
        Create(CxcDocumentKinds.OtherIncome, command, cancellationToken);

    [RequireAccess(62, AlternativeCodes = new[] { 48 })]
    [HttpGet("other-income/{number}")]
    public Task<IActionResult> GetOtherIncome(string number, CancellationToken cancellationToken) =>
        Detail(CxcDocumentKinds.OtherIncome, number, cancellationToken);

    [RequireAccess(48, Capability.Cancelar)]
    [HttpPost("other-income/{number}/cancel")]
    public Task<IActionResult> CancelOtherIncome(string number, [FromBody] CxcCancelCommand command, CancellationToken cancellationToken) =>
        Cancel(CxcDocumentKinds.OtherIncome, number, command, cancellationToken);

    // ---- 49 Cheques devueltos ----
    [RequireAccess(49, Capability.Crear)]
    [HttpPost("returned-checks/preview")]
    public Task<IActionResult> PreviewReturnedCheck([FromBody] CxcReturnedCheckCommand command, CancellationToken cancellationToken) =>
        Preview(CxcDocumentKinds.ReturnedChecks, command, cancellationToken);

    [RequireAccess(49, Capability.Crear)]
    [HttpPost("returned-checks")]
    public Task<IActionResult> CreateReturnedCheck([FromBody] CxcReturnedCheckCommand command, CancellationToken cancellationToken) =>
        Create(CxcDocumentKinds.ReturnedChecks, command, cancellationToken);

    [RequireAccess(63, AlternativeCodes = new[] { 49 })]
    [HttpGet("returned-checks/{number}")]
    public Task<IActionResult> GetReturnedCheck(string number, CancellationToken cancellationToken) =>
        Detail(CxcDocumentKinds.ReturnedChecks, number, cancellationToken);

    [RequireAccess(49, Capability.Cancelar)]
    [HttpPost("returned-checks/{number}/cancel")]
    public Task<IActionResult> CancelReturnedCheck(string number, [FromBody] CxcCancelCommand command, CancellationToken cancellationToken) =>
        Cancel(CxcDocumentKinds.ReturnedChecks, number, command, cancellationToken);

    // ---- 104 Cheques futuros ----
    [RequireAccess(104, Capability.Crear)]
    [HttpPost("future-checks/preview")]
    public Task<IActionResult> PreviewFutureCheck([FromBody] CxcFutureCheckCommand command, CancellationToken cancellationToken) =>
        Preview(CxcDocumentKinds.FutureChecks, command, cancellationToken);

    [RequireAccess(104, Capability.Crear)]
    [HttpPost("future-checks")]
    public Task<IActionResult> CreateFutureCheck([FromBody] CxcFutureCheckCommand command, CancellationToken cancellationToken) =>
        Create(CxcDocumentKinds.FutureChecks, command, cancellationToken);

    [RequireAccess(109, AlternativeCodes = new[] { 104 })]
    [HttpGet("future-checks/{number}")]
    public Task<IActionResult> GetFutureCheck(string number, CancellationToken cancellationToken) =>
        Detail(CxcDocumentKinds.FutureChecks, number, cancellationToken);

    [RequireAccess(104, Capability.Cancelar)]
    [HttpPost("future-checks/{number}/cancel")]
    public Task<IActionResult> CancelFutureCheck(string number, [FromBody] CxcCancelCommand command, CancellationToken cancellationToken) =>
        Cancel(CxcDocumentKinds.FutureChecks, number, command, cancellationToken);

    // ---- 106 Cobros por adelantado ----
    [RequireAccess(106, Capability.Crear)]
    [HttpPost("advances/preview")]
    public Task<IActionResult> PreviewAdvance([FromBody] CxcAdvanceCommand command, CancellationToken cancellationToken) =>
        Preview(CxcDocumentKinds.Advances, command, cancellationToken);

    [RequireAccess(106, Capability.Crear)]
    [HttpPost("advances")]
    public Task<IActionResult> CreateAdvance([FromBody] CxcAdvanceCommand command, CancellationToken cancellationToken) =>
        Create(CxcDocumentKinds.Advances, command, cancellationToken);

    [RequireAccess(106, Capability.Crear)]
    [HttpPost("advances/applications")]
    public async Task<IActionResult> ApplyAdvances([FromBody] CxcAdvanceApplicationCommand command, CancellationToken cancellationToken)
    {
        var result = await processes.ApplyAdvancesAsync(command, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(110, AlternativeCodes = new[] { 106 })]
    [HttpGet("advances/{number}")]
    public Task<IActionResult> GetAdvance(string number, CancellationToken cancellationToken) =>
        Detail(CxcDocumentKinds.Advances, number, cancellationToken);

    [RequireAccess(106, Capability.Cancelar)]
    [HttpPost("advances/{number}/cancel")]
    public Task<IActionResult> CancelAdvance(string number, [FromBody] CxcCancelCommand command, CancellationToken cancellationToken) =>
        Cancel(CxcDocumentKinds.Advances, number, command, cancellationToken);

    private async Task<IActionResult> Preview(string kind, object command, CancellationToken cancellationToken) =>
        Reply(await processes.PreviewAsync(kind, command, cancellationToken));

    private async Task<IActionResult> Create(string kind, object command, CancellationToken cancellationToken)
    {
        var result = await processes.CreateAsync(kind, command, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    private async Task<IActionResult> Detail(string kind, string number, CancellationToken cancellationToken) =>
        Reply(await processes.GetDocumentAsync(kind, number, cancellationToken));

    private async Task<IActionResult> Cancel(string kind, string number, CxcCancelCommand command, CancellationToken cancellationToken) =>
        Reply(await processes.CancelAsync(kind, number, command, cancellationToken));

    private IActionResult Reply<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
}
