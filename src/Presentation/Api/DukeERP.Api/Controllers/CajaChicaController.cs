using System.Globalization;
using System.Security.Claims;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.CajaChica;
using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Proceso legacy 72 «GASTOS MENORES (CAJA CHICA)» (cxpproMENORES). El legacy vigente usa las tablas cajdbf* y
/// los procedimientos pa_caj_* (cxpdbfmenores no tiene procedimiento ni datos). El usuario sale siempre de la sesión.
/// </summary>
[ApiController]
[Route("api/petty-cash")]
public sealed class CajaChicaController(ICajaChicaQueries queries) : ControllerBase
{
    [RequireAccess(72, Capability.Consultar)]
    [HttpGet("expenses")]
    public async Task<ActionResult<PagedResult<GastoCajaChica>>> GetExpenses(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetGastosAsync(
            search,
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);
        return Ok(result);
    }

    [RequireAccess(72, Capability.Consultar)]
    [HttpGet("expenses/pending-replenishment")]
    public async Task<ActionResult<PagedResult<GastoElegibleCajaChica>>> GetPendingReplenishmentExpenses(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetGastosElegiblesAsync(
            search,
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);
        return Ok(result);
    }

    [RequireAccess(72, Capability.Crear)]
    [HttpPost("expenses")]
    public async Task<IActionResult> CreateExpense(
        [FromBody] GastoCajaChicaCommand gasto,
        CancellationToken cancellationToken = default)
    {
        if (UsuarioActual() is not { } usuario) return Unauthorized();
        var result = await queries.CrearGastoAsync(gasto with { Codusu = usuario }, cancellationToken);
        return result.Success
            ? Ok(new { message = result.Message, success = true })
            : BadRequest(new { message = result.Message, success = false });
    }

    [RequireAccess(72, Capability.Modificar)]
    [HttpPut("expenses/{numero}")]
    public async Task<IActionResult> UpdateExpense(
        [FromRoute] string numero,
        [FromBody] GastoCajaChicaCommand gasto,
        CancellationToken cancellationToken = default)
    {
        if (UsuarioActual() is not { } usuario) return Unauthorized();
        var result = await queries.ActualizarGastoAsync(numero, gasto with { Codusu = usuario }, cancellationToken);
        return result.Success
            ? Ok(new { message = result.Message, success = true })
            : BadRequest(new { message = result.Message, success = false });
    }

    [RequireAccess(72, Capability.Cancelar)]
    [HttpPost("expenses/{numero}/cancel")]
    public async Task<IActionResult> CancelExpense(
        [FromRoute] string numero,
        [FromBody] CancelarGastoRequest request,
        CancellationToken cancellationToken = default)
    {
        if (UsuarioActual() is not { } usuario) return Unauthorized();
        var result = await queries.CancelarGastoAsync(
            numero,
            usuario,
            request.Motivo,
            cancellationToken);
        return result.Success
            ? Ok(new { message = result.Message, success = true })
            : Conflict(new { message = result.Message, success = false });
    }

    [RequireAccess(72, Capability.Consultar)]
    [HttpGet("replenishments")]
    public async Task<ActionResult<PagedResult<ReposicionCajaChica>>> GetReplenishments(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetReposicionesAsync(
            search,
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);
        return Ok(result);
    }

    [RequireAccess(72, Capability.Crear)]
    [HttpPost("replenishments")]
    public async Task<IActionResult> CreateReplenishment(
        [FromBody] ReposicionCajaChicaCommand reposicion,
        CancellationToken cancellationToken = default)
    {
        if (UsuarioActual() is not { } usuario) return Unauthorized();
        var result = await queries.CrearReposicionAsync(reposicion with { Codusu = usuario }, cancellationToken);
        return result.Success
            ? Ok(new { message = result.Message, success = true })
            : BadRequest(new { message = result.Message, success = false });
    }

    private int? UsuarioActual() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var usuario) && usuario > 0
            ? usuario
            : null;
}

/// <summary>El usuario del cuerpo se ignora: la cancelación usa el usuario autenticado.</summary>
public sealed record CancelarGastoRequest(int Usuario, string Motivo);
