using DukeERP.Api.Common;
using DukeERP.Api.Modules.ContabilidadFiscal;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.NCF;
using DukeERP.Domain.Entities;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class NcfController(INCFQueries queries, IFiscalSequenceService sequences) : ControllerBase
{
    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("tax/sequences")]
    public async Task<IActionResult> GetSequences(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetAllData(search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);
        return Ok(result);
    }

    [RequireAccess(800, Capability.Crear)]
    [HttpPost("tax/sequences")]
    public async Task<IActionResult> CreateSequence(
        [FromBody] CreateFiscalSequenceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (ActorClaims.Actor(User) is not { } actor) return Unauthorized();
        var result = await sequences.CreateAsync(new CreateFiscalSequenceCommand(request.FechaSolicitud, request.NumeroSolicitud ?? "",
            request.NumeroAutorizacion ?? "", request.TipoNcf ?? "", request.Serie ?? "", request.Inicio, request.Fin,
            request.FechaVencimiento, actor), cancellationToken);
        return result.IsSuccess ? Ok(new { idRegistro = result.Value }) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(800, Capability.Modificar)]
    [HttpPut("tax/sequences/{id:int}")]
    public async Task<IActionResult> UpdateSequence(
        [FromRoute] int id,
        [FromBody] UpdateFiscalSequenceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (ActorClaims.Actor(User) is not { } actor) return Unauthorized();
        var result = await sequences.UpdateAsync(new UpdateFiscalSequenceCommand(id, request.NumeroSolicitud ?? "",
            request.NumeroAutorizacion ?? "", request.Fin, request.FechaVencimiento, actor), cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("ncf/saltos")]
    public async Task<IActionResult> GetSkips(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetAllDataSaltos(search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);
        return Ok(result);
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("ncf/saltos/{id}")]
    public async Task<IActionResult> GetSkipById(
        [FromRoute] string id,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetDataSalstosByIdAsync(id, cancellationToken);
        return result is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "No se encontró el NCF.")
            : Ok(result);
    }

    [RequireAccess(800, Capability.Crear)]
    [HttpPost("ncf/saltos")]
    public async Task<IActionResult> CreateSkip(
        [FromBody] GendbfNcfSaltosDto dto,
        CancellationToken cancellationToken = default)
    {
        var (_, success, message) = await queries.CreateDataSaltosAsync(dto, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(800, Capability.Modificar)]
    [HttpPut("ncf/saltos/{id}")]
    public async Task<IActionResult> UpdateSkip(
        [FromRoute] string id,
        [FromBody] GendbfNcfSaltosDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(id, dto.Ncf, StringComparison.Ordinal))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "El NCF de la ruta no coincide con el cuerpo.");
        }

        var (success, message) = await queries.UpdateDataSaltosAsync(dto, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(800, Capability.Cancelar)]
    [HttpDelete("ncf/saltos/{id}")]
    public async Task<IActionResult> DeleteSkip(
        [FromRoute] string id,
        CancellationToken cancellationToken = default)
    {
        var (success, message) = await queries.DeleteDataSaltosAsync(id, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("ncf/tipos")]
    public async Task<IActionResult> GetTypes(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetAllDataTipos(search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);
        return Ok(result);
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("ncf/tipos/{id}")]
    public async Task<IActionResult> GetTypeById(
        [FromRoute] string id,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetDataTiposByIdAsync(id, cancellationToken);
        return result is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "No se encontró el tipo de NCF.")
            : Ok(result);
    }

    [RequireAccess(800, Capability.Crear)]
    [HttpPost("ncf/tipos")]
    public async Task<IActionResult> CreateType(
        [FromBody] NcfEncfTiposDto dto,
        CancellationToken cancellationToken = default)
    {
        var (_, success, message) = await queries.CreateDataTiposAsync(dto, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(800, Capability.Modificar)]
    [HttpPut("ncf/tipos/{id}")]
    public async Task<IActionResult> UpdateType(
        [FromRoute] string id,
        [FromBody] NcfEncfTiposDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(id, dto.TipoNcf, StringComparison.Ordinal))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "El tipo de la ruta no coincide con el cuerpo.");
        }

        var (success, message) = await queries.UpdateDataTiposAsync(dto, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(800, Capability.Cancelar)]
    [HttpDelete("ncf/tipos/{id}")]
    public async Task<IActionResult> DeleteType(
        [FromRoute] string id,
        CancellationToken cancellationToken = default)
    {
        var (success, message) = await queries.DeleteDataTiposAsync(id, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("ncf/tipos-retencion")]
    public async Task<IActionResult> GetRetentionTypes(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetAllDataRetencion(search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);
        return Ok(result);
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("ncf/tipos-retencion/{id:int}")]
    public async Task<IActionResult> GetRetentionTypeById(
        [FromRoute] int id,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetDataRetencionByIdAsync(id, cancellationToken);
        return result is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "No se encontró el tipo de retención.")
            : Ok(result);
    }

    [RequireAccess(800, Capability.Crear)]
    [HttpPost("ncf/tipos-retencion")]
    public async Task<IActionResult> CreateRetentionType(
        [FromBody] NcfTiposRetencionDto dto,
        CancellationToken cancellationToken = default)
    {
        var (_, success, message) = await queries.CreateDataRetencionAsync(dto, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(800, Capability.Modificar)]
    [HttpPut("ncf/tipos-retencion/{id:int}")]
    public async Task<IActionResult> UpdateRetentionType(
        [FromRoute] int id,
        [FromBody] NcfTiposRetencionDto dto,
        CancellationToken cancellationToken = default)
    {
        if (id != dto.Codtip)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "El código de la ruta no coincide con el cuerpo.");
        }

        var (success, message) = await queries.UpdateDataRetencionAsync(dto, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(800, Capability.Cancelar)]
    [HttpDelete("ncf/tipos-retencion/{id:int}")]
    public async Task<IActionResult> DeleteRetentionType(
        [FromRoute] int id,
        CancellationToken cancellationToken = default)
    {
        var (success, message) = await queries.DeleteDataRetencionAsync(id, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("ncf/registros")]
    public async Task<IActionResult> GetRecords(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetAllDataNcf(search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);
        return Ok(result);
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("ncf/registros/{id:int}")]
    public async Task<IActionResult> GetRecordById(
        [FromRoute] int id,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.GetDataNcfByIdAsync(id, cancellationToken);
        return result is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "No se encontró el registro NCF.")
            : Ok(result);
    }

    [RequireAccess(800, Capability.Crear)]
    [HttpPost("ncf/registros")]
    public async Task<IActionResult> CreateRecord(
        [FromBody] GendbfNcfDto dto,
        CancellationToken cancellationToken = default)
    {
        var (_, success, message) = await queries.CreateDataNcfAsync(dto, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(800, Capability.Modificar)]
    [HttpPut("ncf/registros/{id:int}")]
    public async Task<IActionResult> UpdateRecord(
        [FromRoute] int id,
        [FromBody] GendbfNcfDto dto,
        CancellationToken cancellationToken = default)
    {
        if (id != dto.Numero)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "El número de la ruta no coincide con el cuerpo.");
        }

        var (success, message) = await queries.UpdateDataNcfAsync(dto, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(800, Capability.Cancelar)]
    [HttpDelete("ncf/registros/{id:int}")]
    public async Task<IActionResult> DeleteRecord(
        [FromRoute] int id,
        CancellationToken cancellationToken = default)
    {
        var (success, message) = await queries.DeleteDataNcfAsync(id, cancellationToken);
        return OperationResult(success, message);
    }

    [RequireAccess(875, Capability.Consultar, AlternativeCodes = new[] { 825 })]
    [HttpGet("tax/reports/606")]
    public async Task<IActionResult> GetReport606(
        [FromQuery] string period,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (NormalizePeriod(period) is null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "El período debe tener formato AAAAMM.");
        }

        var result = await queries.GetAllNcf606(NormalizePeriod(period)!, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);
        return Ok(new
        {
            items = result.Items.Select(item => new { encabezado = item.Header, detalle = item.Detail }),
            result.Page,
            result.PageSize,
            result.TotalItems,
            result.TotalPages
        });
    }

    [RequireAccess(876, Capability.Consultar, AlternativeCodes = new[] { 826 })]
    [HttpGet("tax/reports/607")]
    public async Task<IActionResult> GetReport607(
        [FromQuery] string period,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (NormalizePeriod(period) is null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "El período debe tener formato AAAAMM.");
        }

        var result = await queries.GetAllNcf607(NormalizePeriod(period)!, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);
        return Ok(new
        {
            items = result.Items.Select(item => new { encabezado = item.Header, detalle = item.Detail }),
            result.Page,
            result.PageSize,
            result.TotalItems,
            result.TotalPages
        });
    }

    [RequireAccess(877, Capability.Consultar, AlternativeCodes = new[] { 827 })]
    [HttpGet("tax/reports/608")]
    public async Task<IActionResult> GetReport608(
        [FromQuery] string period,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (NormalizePeriod(period) is null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "El período debe tener formato AAAAMM.");
        }

        var result = await queries.GetAllNcf608(NormalizePeriod(period)!, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);
        return Ok(new
        {
            items = result.Items.Select(item => new { encabezado = item.Header, detalle = item.Detail }),
            result.Page,
            result.PageSize,
            result.TotalItems,
            result.TotalPages
        });
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("tax/electronic-documents")]
    public async Task<IActionResult> GetElectronicDocuments(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (startDate is not null && endDate is not null && startDate.Value.Date > endDate.Value.Date)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "El rango de fechas no es válido.",
                detail: "La fecha inicial no puede ser posterior a la fecha final.");
        }

        var result = await queries.GetElectronicFiscalDocumentsAsync(
            startDate,
            endDate,
            search,
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);
        return Ok(result);
    }

    [RequireAccess(800, Capability.Consultar)]
    [HttpGet("tax/electronic-documents/{trackId}")]
    public async Task<IActionResult> GetElectronicDocumentByTrackId(
        [FromRoute] string trackId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(trackId))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Se requiere el Track ID.");
        }

        var document = await queries.GetElectronicFiscalDocumentByTrackIdAsync(trackId, cancellationToken);
        return document is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "No se encontró el documento electrónico.")
            : Ok(document);
    }

    /// <summary>Acepta AAAAMM o AAAA-MM; perenv es char(6)/char(7) y SQL ignora el espacio final al comparar.</summary>
    internal static string? NormalizePeriod(string? period)
    {
        var text = period?.Trim().Replace("-", "", StringComparison.Ordinal);
        return text is { Length: 6 } && text.All(char.IsAsciiDigit)
            && int.Parse(text[4..], System.Globalization.CultureInfo.InvariantCulture) is >= 1 and <= 12 ? text : null;
    }

    private IActionResult OperationResult(bool success, string message) =>
        success
            ? Ok(new { success, message })
            : Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "No se pudo completar la operación NCF.",
                detail: message);
}
