using System.Text;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.ContabilidadFiscal;
using DukeERP.Api.Modules.Ecf;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Ecf;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Facturación electrónica e-CF (DGII). Consulta, generación y firma local son de solo lectura; envío, consulta de
/// estado y aprobación comercial requieren Ecf:Habilitado=true y responden 409 «e-CF deshabilitado» si está apagado.
/// Código legacy 800 (SECUENCIA NCF / catálogos e-CF) [I]: el legacy no tiene programa propio para e-CF.
/// </summary>
[ApiController]
[Route("api/tax/ecf")]
public sealed class ElectronicInvoicingController(IEcfService service) : ControllerBase
{
    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("configuration")]
    public async Task<IActionResult> GetConfiguration(CancellationToken cancellationToken = default) =>
        Ok(await service.GetConfiguracionAsync(cancellationToken));

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("documents")]
    public async Task<IActionResult> GetAll(
        [FromQuery] DateTime? desde,
        [FromQuery] DateTime? hasta,
        [FromQuery] string? ncf,
        [FromQuery] string? tipo,
        [FromQuery] string? estatus,
        [FromQuery] string? origen,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        if (desde is null || hasta is null)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Ecf.Invalido", detail: "Indique la fecha inicial y final.");
        EcfOrigen? filtroOrigen = null;
        if (!string.IsNullOrWhiteSpace(origen))
        {
            filtroOrigen = EcfOrigenes.DesdeRuta(origen);
            if (filtroOrigen is null) return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Ecf.Invalido", detail: "Origen no admitido.");
        }

        var result = await service.ListAsync(new EcfConsultaFiltro(desde.Value, hasta.Value, ncf, tipo, estatus, filtroOrigen, page, pageSize),
            cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : Fallo(result.Error);
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("documents/{origen}/{documento}")]
    public async Task<IActionResult> GetById(string origen, string documento, CancellationToken cancellationToken = default)
    {
        if (EcfOrigenes.DesdeRuta(origen) is not { } valor) return OrigenInvalido();
        var result = await service.GetDetalleAsync(valor, documento, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : Fallo(result.Error);
    }

    /// <summary>XML e-CF generado (sin firma) con los hallazgos de la validación estructural.</summary>
    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("documents/{origen}/{documento}/xml")]
    public async Task<IActionResult> GetXml(string origen, string documento, CancellationToken cancellationToken = default)
    {
        if (EcfOrigenes.DesdeRuta(origen) is not { } valor) return OrigenInvalido();
        var result = await service.GenerarAsync(valor, documento, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : Fallo(result.Error);
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("documents/{origen}/{documento}/xml/download")]
    public async Task<IActionResult> Download(string origen, string documento, [FromQuery] bool resumen = false,
        CancellationToken cancellationToken = default)
    {
        if (EcfOrigenes.DesdeRuta(origen) is not { } valor) return OrigenInvalido();
        var result = await service.GenerarAsync(valor, documento, cancellationToken);
        if (!result.IsSuccess) return Fallo(result.Error);
        var xml = resumen ? result.Value!.XmlResumen : result.Value!.Xml;
        if (xml is null) return Problem(statusCode: StatusCodes.Status404NotFound, title: "Ecf.SinResumen", detail: "Este comprobante no lleva resumen RFCE.");
        return Archivo(xml, $"{result.Value.Ncf}{(resumen ? "-RFCE" : "")}-sin-firma.xml");
    }

    /// <summary>Último XML firmado que el sistema anterior guardó (gendbfencf_respuesta.xml), para contraste.</summary>
    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("documents/{origen}/{documento}/legacy-xml")]
    public async Task<IActionResult> DownloadLegacy(string origen, string documento, CancellationToken cancellationToken = default)
    {
        if (EcfOrigenes.DesdeRuta(origen) is not { } valor) return OrigenInvalido();
        var result = await service.GetXmlLegacyAsync(valor, documento, cancellationToken);
        return result.IsSuccess ? Archivo(result.Value!, $"{documento.Trim()}-legacy.xml") : Fallo(result.Error);
    }

    /// <summary>Firma en memoria con el certificado configurado; no guarda ni envía nada.</summary>
    [RequireAccess(800, Capability.Crear)]
    [HttpPost("documents/{origen}/{documento}/sign")]
    public async Task<IActionResult> Sign(string origen, string documento, CancellationToken cancellationToken = default)
    {
        if (EcfOrigenes.DesdeRuta(origen) is not { } valor) return OrigenInvalido();
        var result = await service.FirmarAsync(valor, documento, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : Fallo(result.Error);
    }

    /// <summary>Envío o reintento ante la DGII (deshabilitado por defecto).</summary>
    [RequireAccess(800, Capability.Modificar)]
    [HttpPost("documents/{origen}/{documento}/send")]
    public async Task<IActionResult> Send(string origen, string documento, CancellationToken cancellationToken = default)
    {
        if (EcfOrigenes.DesdeRuta(origen) is not { } valor) return OrigenInvalido();
        var result = await service.EnviarAsync(valor, documento, ActorClaims.Actor(User) ?? 0, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : Fallo(result.Error);
    }

    [RequireAccess(800, Capability.Modificar)]
    [HttpPost("documents/{origen}/{documento}/status")]
    public async Task<IActionResult> RefreshStatus(string origen, string documento, CancellationToken cancellationToken = default)
    {
        if (EcfOrigenes.DesdeRuta(origen) is not { } valor) return OrigenInvalido();
        var result = await service.ConsultarEstadoAsync(valor, documento, ActorClaims.Actor(User) ?? 0, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : Fallo(result.Error);
    }

    [RequireAccess(800, Capability.Modificar)]
    [HttpPost("documents/{origen}/{documento}/commercial-approval")]
    public async Task<IActionResult> CommercialApproval(string origen, string documento, [FromBody] EcfAprobacionRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (EcfOrigenes.DesdeRuta(origen) is not { } valor) return OrigenInvalido();
        var result = await service.AprobacionComercialAsync(valor, documento, request?.Aprobado ?? true, request?.Motivo,
            ActorClaims.Actor(User) ?? 0, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : Fallo(result.Error);
    }

    private FileContentResult Archivo(string xml, string nombre)
    {
        var contenido = xml.StartsWith("<?xml", StringComparison.Ordinal) ? xml : "<?xml version=\"1.0\" encoding=\"utf-8\"?>" + xml;
        return File(new UTF8Encoding(false).GetBytes(contenido), "application/xml", nombre);
    }

    private ObjectResult OrigenInvalido() =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "Ecf.OrigenNoAdmitido", detail: "Origen de comprobante no admitido.");

    private IActionResult Fallo(Error error)
    {
        if (error.Code != EcfService.Deshabilitado.Code) return error.ToProblemResult(HttpContext);
        var problem = new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "e-CF deshabilitado", Detail = error.Description };
        problem.Extensions["code"] = error.Code;
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem) { StatusCode = StatusCodes.Status409Conflict };
    }
}
