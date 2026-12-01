using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Cxp;
using DukeERP.Domain.Entities;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/cxp")]
public sealed class CxpController(ICxpQueries queries) : ControllerBase
{
    [RequireAccess(79, Capability.Consultar, AlternativeCodes = new[] { 68 })]
    [HttpGet("registros")]
    public async Task<IActionResult> GetAllCxpAsync(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await queries.GetAllCxpAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(79, Capability.Consultar, AlternativeCodes = new[] { 68 })]
    [HttpGet("get-registros-by-id/{numreg}")]
    public async Task<IActionResult> GetCxpByIdAsync(
        [FromRoute] string numreg,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetCxpByIdAsync(numreg, cancellationToken);
        return result is null
            ? NotFound(new { message = "No se encontró el registro de CxP.", success = false })
            : Ok(result);
    }

    [RequireAccess(67, Capability.Consultar)]
    [HttpGet("conceptos")]
    public async Task<IActionResult> GetCxpConceptosAsync(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await queries.GetCxpConceptosAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(67, Capability.Crear)]
    [HttpPost("conceptos")]
    public async Task<IActionResult> AddCxpConceptosAsync(
        [FromBody] CxpdbfconceptosDto concepto,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.AddCxpConceptosAsync(concepto, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }

    [RequireAccess(67, Capability.Modificar)]
    [HttpPut("conceptos/{id:int}")]
    public async Task<IActionResult> UpdateCxpConceptosAsync(
        [FromRoute] int id,
        [FromBody] CxpdbfconceptosDto concepto,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.UpdateCxpConceptosAsync(id, concepto, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }

    [RequireAccess(67, Capability.Cancelar)]
    [HttpDelete("conceptos/{id:int}")]
    public async Task<IActionResult> DeleteCxpConceptosAsync(
        [FromRoute] int id,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.DeleteCxpConceptosAsync(id, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }

    [RequireAccess(66, Capability.Consultar)]
    [HttpGet("gastos")]
    public async Task<IActionResult> GetCxpGastosAsync(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await queries.GetCxpGastosAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(66, Capability.Crear)]
    [HttpPost("gastos")]
    public async Task<IActionResult> AddCxpGastosAsync(
        [FromBody] CxpdbfgastosDto gasto,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.AddCxpGastosAsync(gasto, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }

    [RequireAccess(66, Capability.Modificar)]
    [HttpPut("gastos/{id:int}")]
    public async Task<IActionResult> UpdateCxpGastosAsync(
        [FromRoute] int id,
        [FromBody] CxpdbfgastosDto gasto,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.UpdateCxpGastosAsync(id, gasto, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }

    [RequireAccess(66, Capability.Cancelar)]
    [HttpDelete("gastos/{id:int}")]
    public async Task<IActionResult> DeleteCxpGastosAsync(
        [FromRoute] int id,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.DeleteCxpGastosAsync(id, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }

    // ncfdbftiposretencion no tiene programa legacy propio: 64 SUPLIDORES (donde se asigna) y, para consultar,
    // también 68/79 registro de facturas [inferido; ver specs/migration/usuarios-seguridad-spec.md].
    [RequireAccess(RetencionRules.ProgramaSuplidores, Capability.Consultar, AlternativeCodes = new[] { 68, 79 })]
    [HttpGet("retenciones")]
    public async Task<IActionResult> GetCxpRetencionesAsync(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await queries.GetCxpRetencionesAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(RetencionRules.ProgramaSuplidores, Capability.Crear)]
    [HttpPost("retenciones")]
    public async Task<IActionResult> AddCxpRetencionesAsync(
        [FromBody] NcfdbftiposretencionDto retencion,
        CancellationToken cancellationToken = default)
    {
        if (RetencionRules.Validar(retencion) is { } invalido) return invalido.ToProblemResult(HttpContext);
        var (Message, Success) = await queries.AddCxpRetencionesAsync(RetencionRules.Normalizar(retencion), cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }

    [RequireAccess(RetencionRules.ProgramaSuplidores, Capability.Modificar)]
    [HttpPut("retenciones/{id:int}")]
    public async Task<IActionResult> UpdateCxpRetencionesAsync(
        [FromRoute] int id,
        [FromBody] NcfdbftiposretencionDto retencion,
        CancellationToken cancellationToken = default)
    {
        if (RetencionRules.Validar(retencion) is { } invalido) return invalido.ToProblemResult(HttpContext);
        var (Message, Success) = await queries.UpdateCxpRetencionesAsync(id, RetencionRules.Normalizar(retencion), cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }

    [RequireAccess(RetencionRules.ProgramaSuplidores, Capability.Cancelar)]
    [HttpDelete("retenciones/{id:int}")]
    public async Task<IActionResult> DeleteCxpRetencionesAsync(
        [FromRoute] int id,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.DeleteCxpRetencionesAsync(id, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }

    [RequireAccess(82, Capability.Consultar, AlternativeCodes = new[] { 71 })]
    [HttpGet("egresos")]
    public async Task<IActionResult> GetCxpEgresosAsync(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await queries.GetCxpEgresosAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(79, Capability.Consultar, AlternativeCodes = new[] { 68 })]
    [HttpGet("facturas")]
    public async Task<IActionResult> GetCxpFacturasAsync(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await queries.GetCxpPagosRegistrosAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    /*Modulo Sucursales*/

    [NonAction]
    public async Task<IActionResult> GetCxpSucursalesAsync(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await queries.GetCxpSucursalesAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [NonAction]
    public async Task<IActionResult> UpdateCxpSucursalesAsync(
        [FromRoute] int id,
        [FromBody] InvdbfsucursalDto sucursal,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.UpdateCxpSucursalesAsync(id, sucursal, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }
    [NonAction]
    public async Task<IActionResult> AddCxpSucursalesAsync(
        [FromBody] InvdbfsucursalDto sucursal,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.AddCxpSucursalesAsync(sucursal, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }
    [NonAction]
    public async Task<IActionResult> DeleteCxpSucursalesAsync(
        [FromRoute] int id,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.DeleteCxpSucursalesAsync(id, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }



    [RequireAccess(476, Capability.Consultar, AlternativeCodes = new[] { 426, 69 })]
    [HttpGet("solicitudes")]
    public async Task<IActionResult> GetCxpSolicitudesAsync(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await queries.GetCxpSolicitudesAsync(
            search,
            page,
            pageSize,
            cancellationToken);
        return Ok(result);
    }

    [RequireAccess(82, Capability.Consultar, AlternativeCodes = new[] { 71, 426 })]
    [HttpGet("beneficiarios")]
    public async Task<IActionResult> GetCxpBeneficiariosAsync(
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetCxpBeneficiariosAsync(cancellationToken);
        return Ok(result);
    }


    //Obtener el los regisreos dependiendo del suplidor
    [RequireAccess(79, Capability.Consultar, AlternativeCodes = new[] { 69, 70, 426 })]
    [HttpGet("cxpregistrosbysupli/{supcod:int}")]
    public async Task<IActionResult> GetCxpBySupId([FromRoute]
    int supcod, CancellationToken cancellationToken = default)
    {
        var result = await queries.GetCxpBySupId(supcod, cancellationToken);
        return Ok(result);
    }


    /*Moduo cmpras*/
    [RequireAccess(79, Capability.Consultar)]
    [HttpGet("compras")]
    public async Task<IActionResult> GetCxpComprasAsync(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await queries.GetCxpComprasAsync(
            search,
            page,
            pageSize,
            cancellationToken);
        return Ok(result);
    }

    [RequireAccess(68, Capability.Cancelar)]
    [HttpDelete("compras/{numfac}")]
    public async Task<IActionResult> DeleteCxpComprasAsync(
        [FromRoute] string numfac,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.DeleteCxpComprasAsync(numfac, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }


    [RequireAccess(68, Capability.Modificar)]
    [HttpPut("compras/{numfac}")]
    public async Task<IActionResult> UpdateCxpComprasAsync(
        [FromRoute] string numfac,
        [FromBody] InvdbfCompraCompletaDto compra,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.UpdateCxpComprasAsync(
            numfac,
            compra,
            cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }

    [RequireAccess(68, Capability.Crear)]
    [HttpPost("compras-new")]
    public async Task<IActionResult> AddCxpComprasAsync(
        [FromBody] InvdbfCompraCompletaDto compra,
        CancellationToken cancellationToken = default)
    {
        var (Message, Success) = await queries.AddCxpComprasAsync(compra, cancellationToken);
        return Success
            ? Ok(new { message = Message, success = true })
            : BadRequest(new { message = Message, success = false });
    }
    [RequireAccess(79, Capability.Consultar)]
    [HttpGet("compras-by-ids/{numfac}")]
    public async Task<IActionResult> GetCxpComprasByIdsAsync(
        [FromRoute] string numfac,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetCxpComprasByIdsAsync(numfac, cancellationToken);
        return result is null
            ? NotFound(new { message = "No se encontró la compra.", success = false })
            : Ok(result);
    }

    [RequireAccess(79, Capability.Consultar)]
    [HttpGet("compras-by-registro/{numreg}")]
    public async Task<IActionResult> GetCxpCompraByRegistroAsync(
        [FromRoute] string numreg,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetCxpCompraByRegistroAsync(numreg, cancellationToken);
        return result is null
            ? NotFound(new { message = "No se encontró una compra asociada al registro de CxP.", success = false })
            : Ok(result);
    }

    #region Notas de credito /debito

    [RequireAccess(81, Capability.Consultar, AlternativeCodes = new[] { 70 })]
    [HttpGet("notas-debito-credito")]
    public async Task<IActionResult> GetCxpDebCreAsync(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await queries.GetCxpDebCreAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(81, Capability.Consultar, AlternativeCodes = new[] { 70 })]
    [HttpGet("notas-debito-credito/{numreg}/detalles")]
    public async Task<IActionResult> GetCxpNotaDetallesAsync(
        [FromRoute] string numreg,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetCxpNotaDetallesAsync(numreg, cancellationToken);
        return Ok(result);
    }

    #endregion

    #region Section for Pagos Adelantados

    [RequireAccess(80, Capability.Consultar, AlternativeCodes = new[] { 69 })]
    [HttpGet("pagos-adelantados")]
    public async Task<IActionResult> GetCxpPagosDepositosAsync(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await queries.GetCxpPagosDepositosAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(80, Capability.Consultar, AlternativeCodes = new[] { 69 })]
    [HttpGet("pagos-adelantados/{numpag}/detalles")]
    public async Task<IActionResult> GetCxpPagoDepositoDetallesAsync(
        [FromRoute] string numpag,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetCxpPagoDepositoDetallesAsync(numpag, cancellationToken);
        return Ok(result);
    }
    #endregion
}
