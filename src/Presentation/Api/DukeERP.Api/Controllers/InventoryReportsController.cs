using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.InventoryReports;
using DukeERP.Domain.Common.Results;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.InventoryReports;

/// <summary>
/// Reportes del menú legacy «Inventario → Reportes» (invrep). Códigos de dbo.invdbfprogramas: 19 productos, 20 etiquetas,
/// 21 ventas, 22 detalle de ventas, 23 devoluciones de ventas, 24 cuadre diario, 25 compras, 26 detalle de compras,
/// 27 devoluciones de compras, 28 órdenes de compras, 29 inventario a la fecha, 30 ajustes, 31 cotizaciones, 33 pedidos.
/// Se exige Consultar (perusu): casi ningún usuario tiene perimp en estos códigos (2 de 16).
/// Movimientos de productos no tiene código propio: se acepta inventario a la fecha (29) o productos (19).
/// </summary>
[ApiController]
[Route("api/inventory/reports")]
[Produces("application/json")]
public sealed class InventoryReportsController(IInventoryReportQueries queries, IInventoryReports reports) : ControllerBase
{
    private const int Productos = 19;

    [RequireAccess(Productos, AlternativeCodes = new[] { 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 33 })]
    [HttpGet("catalogs")]
    public async Task<IActionResult> GetCatalogs(CancellationToken cancellationToken) =>
        Ok(await queries.GetCatalogsAsync(cancellationToken));

    [RequireAccess(Productos, AlternativeCodes = new[] { 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 33 })]
    [HttpGet("products/search")]
    public async Task<IActionResult> SearchProducts([FromQuery] string? search, CancellationToken cancellationToken) =>
        Respond(await reports.SearchProductsAsync(search, cancellationToken));

    [RequireAccess(Productos, AlternativeCodes = new[] { 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 33 })]
    [HttpGet("customers/search")]
    public async Task<IActionResult> SearchCustomers([FromQuery] string? search, CancellationToken cancellationToken) =>
        Respond(await reports.SearchCustomersAsync(search, cancellationToken));

    [RequireAccess(19)]
    [HttpGet("products")]
    public async Task<IActionResult> GetProducts([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetProductsAsync(filter, cancellationToken));

    [RequireAccess(20)]
    [HttpGet("labels")]
    public async Task<IActionResult> GetLabels([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetLabelsAsync(filter, cancellationToken));

    [RequireAccess(21)]
    [HttpGet("sales")]
    public async Task<IActionResult> GetSales([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetSalesAsync(filter, cancellationToken));

    [RequireAccess(22)]
    [HttpGet("sales-detail")]
    public async Task<IActionResult> GetSalesDetail([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetSalesDetailAsync(filter, cancellationToken));

    [RequireAccess(23)]
    [HttpGet("sales-returns")]
    public async Task<IActionResult> GetSalesReturns([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetSalesReturnsAsync(filter, cancellationToken));

    [RequireAccess(24)]
    [HttpGet("daily-cash")]
    public async Task<IActionResult> GetDailyCash([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetDailyCashAsync(filter, cancellationToken));

    [RequireAccess(25)]
    [HttpGet("purchases")]
    public async Task<IActionResult> GetPurchases([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetPurchasesAsync(filter, cancellationToken));

    [RequireAccess(26)]
    [HttpGet("purchase-detail")]
    public async Task<IActionResult> GetPurchaseDetail([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetPurchaseDetailAsync(filter, cancellationToken));

    [RequireAccess(27)]
    [HttpGet("purchase-returns")]
    public async Task<IActionResult> GetPurchaseReturns([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetPurchaseReturnsAsync(filter, cancellationToken));

    [RequireAccess(28)]
    [HttpGet("purchase-orders")]
    public async Task<IActionResult> GetPurchaseOrders([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetPurchaseOrdersAsync(filter, cancellationToken));

    [RequireAccess(29)]
    [HttpGet("stock-as-of")]
    public async Task<IActionResult> GetStockAsOf([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetStockAsOfAsync(filter, cancellationToken));

    // INVREPMOVIMIENTOS001/002 no tienen código en invdbfprogramas; se agrupan con inventario a la fecha (29) o productos (19).
    [RequireAccess(29, AlternativeCodes = new[] { 19 })]
    [HttpGet("movements")]
    public async Task<IActionResult> GetMovements([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetMovementsAsync(filter, cancellationToken));

    [RequireAccess(30)]
    [HttpGet("adjustments")]
    public async Task<IActionResult> GetAdjustments([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetAdjustmentsAsync(filter, cancellationToken));

    [RequireAccess(31)]
    [HttpGet("quotes")]
    public async Task<IActionResult> GetQuotes([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetQuotesAsync(filter, cancellationToken));

    [RequireAccess(33)]
    [HttpGet("sales-orders")]
    public async Task<IActionResult> GetSalesOrders([FromQuery] InventoryReportFilter filter, CancellationToken cancellationToken) =>
        Respond(await reports.GetSalesOrdersAsync(filter, cancellationToken));

    private IActionResult Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
}
