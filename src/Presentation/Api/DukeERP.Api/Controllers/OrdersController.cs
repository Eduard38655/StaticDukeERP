using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Application.Modules.Orders;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Consulta de pre-facturas (invdbfprefactura) para /transacciones. La pre-factura no tiene programa en invdbfprogramas:
/// usa el código 0 (cualquier sesión válida), igual que PreInvoicesController sobre la misma tabla (verificado 2026-11-05).
/// Las excepciones no se capturan aquí: llegan a UseExceptionHandler, que responde ProblemDetails con traceId
/// (503 si la base no responde o vence el tiempo de espera; 500 en el resto). QA-UI-002, 2026-11-06.
/// </summary>
[ApiController]
[Route("api/orders")]
public sealed class OrdersController(IOrdersQueries queries) : ControllerBase
{
    [RequireAccess(0, Capability.Consultar)]
    [HttpGet("get-all-orders")]
    public async Task<IActionResult> GETAllPrefactura(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var orders = await queries.GETAllPrefactura(
            search,
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);

        return Ok(orders);
    }

    [RequireAccess(0, Capability.Consultar)]
    [HttpGet("get-order-by/{numfac:int}")]
    public async Task<IActionResult> PrefacturaDetallesById(
        [FromRoute] int numfac,
        CancellationToken cancellationToken = default)
    {
        var orders = await queries.PrefacturaDetallesById(
            numfac,
            cancellationToken);

        if (!orders.Success)
        {
            return NotFound(new
            {
                Success = orders.Success,
                Message = orders.Message
            });
        }

        return Ok(new
        {
            data = new
            {
                prefactura = orders.Prefactura,
                detalles = orders.Detalles,
                cliente = orders.Cliente,
                empleado = orders.Empleado
            },
            success = orders.Success,
            message = orders.Message
        });
    }

    [NonAction]
    public async Task<IActionResult> DeletebyId([FromRoute] int numfac, CancellationToken cancellationToken = default)
    {
        var orders = await queries.DeletebyId(numfac, cancellationToken);

        if (!orders.Success)
        {
            return NotFound(new
            {
                Success = orders.Success,
                Message = orders.Message
            });
        }

        return Ok(new
        {
            success = orders.Success,
            message = orders.Message
        });
    }
}
