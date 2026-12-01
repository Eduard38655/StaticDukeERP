using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Cxc;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.Cxc;

/// <summary>
/// Reportes de cuentas por cobrar (menú legacy «Ctas por Cobrar → Reportes»). Los códigos son los de nomdbfpermisos:
/// 51 registros de facturas, 52 facturas pendientes, 53 recibos de ingresos, 54 notas de débito/crédito,
/// 55 estado de cuentas, 56 balance a una fecha, 57 otros ingresos, 63 consulta (o 49 proceso) de
/// cheques devueltos, 118 movimientos por facturas, 108 cobros por adelantado (o 110/106) y 107 cheques futuros
/// (o 109/104). Depósitos por cobros no tiene código propio y usa el de recibos de ingresos (53 o 60).
/// </summary>
[ApiController]
[Route("api/cxc/reports")]
[Produces("application/json")]
public sealed class CxcReportsController(ICxcReportQueries queries, ICxcReports reports) : ControllerBase
{
    [RequireAccess(56, AlternativeCodes = new[] { 50, 51, 52, 53, 54, 55, 57, 63, 49, 118, 108, 110, 106, 107, 109, 104, 60, 59, 61, 62, 45, 46, 47, 48 })]
    [HttpGet("catalogs")]
    public async Task<IActionResult> GetCatalogs(CancellationToken cancellationToken)
    {
        var result = await queries.GetCatalogsAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(56, AlternativeCodes = new[] { 50, 51, 52, 53, 54, 55, 57, 63, 49, 118, 108, 110, 106, 107, 109, 104, 60, 59, 61, 62, 45, 46, 47, 48 })]
    [HttpGet("customers")]
    public async Task<IActionResult> GetCustomers([FromQuery] string? search, CancellationToken cancellationToken)
    {
        var result = await queries.SearchCustomersAsync(search, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(50)]
    [HttpGet("customer-directory")]
    public async Task<IActionResult> GetCustomerDirectory([FromQuery] CxcCustomerDirectoryFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetCustomerDirectoryAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    // Sin código propio en el bloque de reportes: seguimiento de cliente con estado de cuenta o movimientos.
    [RequireAccess(55, AlternativeCodes = new[] { 118 })]
    [HttpGet("payment-agreements")]
    public async Task<IActionResult> GetPaymentAgreements([FromQuery] CxcPaymentAgreementsFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetPaymentAgreementsAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(56, AlternativeCodes = new[] { 52 })]
    [HttpGet("balance")]
    public async Task<IActionResult> GetBalance([FromQuery] CxcBalanceFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetBalanceAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(55)]
    [HttpGet("statement")]
    public async Task<IActionResult> GetStatement([FromQuery] CxcStatementFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetStatementAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(118)]
    [HttpGet("movements")]
    public async Task<IActionResult> GetMovements([FromQuery] CxcMovementsFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetMovementsAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(51, AlternativeCodes = new[] { 59, 45 })]
    [HttpGet("invoice-records")]
    public async Task<IActionResult> GetInvoiceRecords([FromQuery] CxcInvoiceRecordsFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetInvoiceRecordsAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(53, AlternativeCodes = new[] { 60, 46 })]
    [HttpGet("collections")]
    public async Task<IActionResult> GetCollections([FromQuery] CxcCollectionsFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetCollectionsAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(54, AlternativeCodes = new[] { 61, 47 })]
    [HttpGet("notes")]
    public async Task<IActionResult> GetNotes([FromQuery] CxcNotesFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetNotesAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(57, AlternativeCodes = new[] { 62, 48 })]
    [HttpGet("other-income")]
    public async Task<IActionResult> GetOtherIncome([FromQuery] CxcOtherIncomeFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetOtherIncomeAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    // El bloque de reportes (50-57) no tiene código de cheques devueltos; se usan la consulta (63) y el proceso (49).
    [RequireAccess(63, AlternativeCodes = new[] { 49 })]
    [HttpGet("returned-checks")]
    public async Task<IActionResult> GetReturnedChecks([FromQuery] CxcReturnedChecksFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetReturnedChecksAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(108, AlternativeCodes = new[] { 110, 106 })]
    [HttpGet("advances")]
    public async Task<IActionResult> GetAdvances([FromQuery] CxcAdvancesFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetAdvancesAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(53, AlternativeCodes = new[] { 60 })]
    [HttpGet("deposits")]
    public async Task<IActionResult> GetDeposits([FromQuery] CxcDepositsFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetDepositsAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(107, AlternativeCodes = new[] { 109, 104 })]
    [HttpGet("future-checks")]
    public async Task<IActionResult> GetFutureChecks([FromQuery] CxcFutureChecksFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetFutureChecksAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
