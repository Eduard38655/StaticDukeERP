using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.CxpReportes;
using DukeERP.Domain.Common.Results;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Reportes legacy «Ctas por Pagar → Reportes» (119 suplidores, 73 registros de facturas, 74 facturas pendientes /
/// antigüedad / balance a fecha / estado de cuenta, 75 pagos, 76 notas) y listado de egresos (82 o 71).
/// </summary>
[ApiController]
[Route("api/cxp/reports")]
[Produces("application/json")]
public sealed class CxpReportsController(ICxpBancosReports reports) : ControllerBase
{
    [RequireAccess(119)]
    [HttpGet("suppliers")]
    public async Task<IActionResult> Suppliers([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.SuppliersAsync(filtro, cancellationToken));

    [RequireAccess(73)]
    [HttpGet("invoice-records")]
    public async Task<IActionResult> InvoiceRecords([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.InvoiceRecordsAsync(filtro, cancellationToken));

    [RequireAccess(74)]
    [HttpGet("pending")]
    public async Task<IActionResult> Pending([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.PendingAsync(filtro, cancellationToken));

    [RequireAccess(74, AlternativeCodes = new[] { 119 })]
    [HttpGet("statement")]
    public async Task<IActionResult> Statement([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.StatementAsync(filtro, cancellationToken));

    [RequireAccess(75)]
    [HttpGet("payments")]
    public async Task<IActionResult> Payments([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.PaymentsAsync(filtro, cancellationToken));

    [RequireAccess(76)]
    [HttpGet("notes")]
    public async Task<IActionResult> Notes([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.NotesAsync(filtro, cancellationToken));

    [RequireAccess(82, AlternativeCodes = new[] { 71 })]
    [HttpGet("expenses")]
    public async Task<IActionResult> Expenses([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.ExpensesAsync(filtro, cancellationToken));

    /// <summary>Historial de suplidor (cxprephistorialsuplidor001–004): modo estado | pendientes | pagos | registros.</summary>
    [RequireAccess(74, AlternativeCodes = new[] { 119, 79, 80 })]
    [HttpGet("supplier-history")]
    public async Task<IActionResult> SupplierHistory([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.SupplierHistoryAsync(filtro, cancellationToken));

    /// <summary>Movimientos por suplidor (cxprepmovimientos_suplidor001, pa_cxp_movimientos_suplidor).</summary>
    [RequireAccess(74, AlternativeCodes = new[] { 119 })]
    [HttpGet("supplier-movements")]
    public async Task<IActionResult> SupplierMovements([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.SupplierMovementsAsync(filtro, cancellationToken));

    /// <summary>Movimientos de una factura CxP (cxprepmovimientos001).</summary>
    [RequireAccess(74, AlternativeCodes = new[] { 79 })]
    [HttpGet("invoice-movements")]
    public async Task<IActionResult> InvoiceMovements([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.InvoiceMovementsAsync(filtro, cancellationToken));

    /// <summary>Gastos menores de cxpdbfmenores (cxprepmenores001 listado / cxprepmenores01 comprobante).</summary>
    [RequireAccess(72)]
    [HttpGet("minor-expenses")]
    public async Task<IActionResult> MinorExpenses([FromQuery] ReporteFiltro filtro, CancellationToken cancellationToken) =>
        Respond(await reports.MinorExpensesAsync(filtro, cancellationToken));

    private IActionResult Respond(Result<ReporteTabular> result) =>
        result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
}
