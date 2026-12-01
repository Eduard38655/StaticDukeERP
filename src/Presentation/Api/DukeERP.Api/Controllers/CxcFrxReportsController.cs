using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Cxc;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.Cxc;

/// <summary>
/// Formatos FRX de «Ctas por Cobrar → Reportes» de la tercera ola (spec cxc-reportes-frx-spec.md). Reutiliza los códigos
/// de nomdbfpermisos del bloque de reportes: 50 clientes, 51 registros, 53 recibos (60/46 consulta/proceso),
/// 55 estado de cuenta, 56/52 balance a una fecha y 118 movimientos por facturas.
/// </summary>
[ApiController]
[Route("api/cxc/reports")]
[Produces("application/json")]
public sealed class CxcFrxReportsController(ICxcFrxQueries queries, ICxcFrxReports reports) : ControllerBase
{
    // Encabezado de empresa de etiquetas, cartas y relaciones (_NomEmp/_TelEmp): cualquier reporte CxC lo necesita.
    [RequireAccess(56, AlternativeCodes = new[] { 50, 51, 52, 53, 54, 55, 57, 63, 49, 118, 108, 110, 106, 107, 109, 104, 60, 59, 61, 62, 45, 46, 47, 48 })]
    [HttpGet("company")]
    public async Task<IActionResult> GetCompany(CancellationToken cancellationToken)
    {
        var result = await queries.GetCompanyAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    /// <summary>CXCREPCOBROS010 (detallado), 011 (antigüedad), 012/003 (comisión guardada), 013 (período) y 014 (vendedor).</summary>
    [RequireAccess(53, AlternativeCodes = new[] { 60, 46 })]
    [HttpGet("collection-details")]
    public async Task<IActionResult> GetCollectionDetails([FromQuery] CxcCollectionDetailsFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetCollectionDetailsAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    /// <summary>CXCREPHISTORIALCLIENTE003 (ventas), 004 (notas) y 006 (pedidos): seguimiento de un cliente.</summary>
    [RequireAccess(118, AlternativeCodes = new[] { 55 })]
    [HttpGet("customer-history")]
    public async Task<IActionResult> GetCustomerHistory([FromQuery] CxcCustomerHistoryFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetCustomerHistoryAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    /// <summary>CXCREPBALANCEFECHA013/014: documentos pendientes con los cobros, notas y anticipos que los rebajan.</summary>
    [RequireAccess(56, AlternativeCodes = new[] { 52 })]
    [HttpGet("balance-movements")]
    public async Task<IActionResult> GetBalanceMovements([FromQuery] CxcBalanceFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetBalanceMovementsAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    /// <summary>Balance con datos del maestro: CXCREPBALANCEFECHA010 (refcli) y 015 (límite, atraso), cartas 004/CARTA001.</summary>
    [RequireAccess(56, AlternativeCodes = new[] { 52, 55 })]
    [HttpGet("balance-profiles")]
    public async Task<IActionResult> GetBalanceProfiles([FromQuery] CxcBalanceFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetBalanceProfilesAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    /// <summary>Plantillas de clientes CXCREPCLIENTES004/008 y balance por cliente CXCREPCLIENTES005.</summary>
    [RequireAccess(50)]
    [HttpGet("customer-cards")]
    public async Task<IActionResult> GetCustomerCards([FromQuery] CxcCustomerDirectoryFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetCustomerCardsAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    /// <summary>CXCREPCXCDETALLE «Estado de cuentas por cobrar»: balance anterior, flujos del período y balance final.</summary>
    [RequireAccess(56, AlternativeCodes = new[] { 52 })]
    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary([FromQuery] CxcSummaryFilter filter, CancellationToken cancellationToken)
    {
        var result = await reports.GetSummaryAsync(filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
