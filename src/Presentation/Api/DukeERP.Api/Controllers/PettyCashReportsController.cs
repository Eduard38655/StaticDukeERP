using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.CxpReportes;
using DukeERP.Domain.Common.Results;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Reportes de caja chica (C:\Sistema_SPS\Reports\CajaChica). El menú legacy no tiene programa propio de reportes de
/// caja chica: se autorizan con el código 72 «GASTOS MENORES (CAJA CHICA)».
/// </summary>
[ApiController]
[Route("api/petty-cash/reports")]
[Produces("application/json")]
public sealed class PettyCashReportsController(ICajaChicaReports reports) : ControllerBase
{
    /// <summary>cajrepgastos001 / cajrepgastos002 (modo listado | detallado).</summary>
    [RequireAccess(72)]
    [HttpGet("expenses")]
    public async Task<IActionResult> Expenses([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.ExpensesAsync(filtro, cancellationToken));

    /// <summary>cajrepregistros001–004 (modo listado | detallado | retenciones | gastos).</summary>
    [RequireAccess(72)]
    [HttpGet("invoices")]
    public async Task<IActionResult> Invoices([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.InvoicesAsync(filtro, cancellationToken));

    /// <summary>cajreprEPOSICION001 / cajreprEPOSICION002 (modo listado | detallado).</summary>
    [RequireAccess(72)]
    [HttpGet("replenishments")]
    public async Task<IActionResult> Replenishments([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.ReplenishmentsAsync(filtro, cancellationToken));

    /// <summary>cajrepdebcre01: notas de crédito de caja chica por rango o por número.</summary>
    [RequireAccess(72)]
    [HttpGet("credit-notes")]
    public async Task<IActionResult> CreditNotes([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.CreditNotesAsync(filtro, cancellationToken));

    private IActionResult Respond(Result<ReporteTabular> result) =>
        result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
}
