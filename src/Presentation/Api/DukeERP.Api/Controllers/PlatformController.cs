using DukeERP.Application.Modules.Users;
using System.Globalization;
using System.Security.Claims;
using DukeERP.Api.Modules.Security;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.Platform;

[ApiController]
[Route("api/platform")]
[Produces("application/json")]
public sealed class PlatformController(
    IOperationalContextAccessor contextAccessor,
    IPlatformQueries queries, IAuthenticationRepository authenticationRepository) : ControllerBase
{
    [RequireAccess(0, Capability.Consultar)]
    [HttpGet("context", Name = "GetPlatformContext")]
    public async Task<IActionResult> Context(CancellationToken cancellationToken)
    {
        var raw = contextAccessor.GetContext();
        if (raw.IsFailure) return raw.Error.ToProblemResult(HttpContext);
        var result = await queries.ValidateContextAsync(raw.Value!, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(17, Capability.Consultar)]
    [HttpGet("configuration", Name = "GetPlatformConfiguration")]
    public async Task<IActionResult> Configuration(CancellationToken cancellationToken)
    {
        var result = await queries.GetConfigurationAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(0, Capability.Consultar)]
    [HttpGet("permissions", Name = "GetPlatformPermissions")]
    public async Task<IActionResult> Permissions(CancellationToken cancellationToken)
    {
        var employeeCode = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);
        var permissions = await authenticationRepository.GetPermissionsAsync(employeeCode, cancellationToken);
        return Ok(permissions.Select(grant => new { codigo = grant.Code, programa = grant.Description,
            consultar = grant.Consult, crear = grant.Create, modificar = grant.Modify, cancelar = grant.Cancel, imprimir = grant.Print }));
    }

    // Sin programa legacy de auditoría en invdbfprogramas: se usa 17 (CONFIGURACION GENERAL).
    [RequireAccess(17, Capability.Consultar)]
    [HttpGet("audit", Name = "GetPlatformAudit")]
    public async Task<IActionResult> Audit([FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, CancellationToken cancellationToken)
    {
        var result = await queries.GetAuditAsync(desde, hasta, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(17, Capability.Consultar)]
    [HttpGet("messages", Name = "GetPlatformMessages")]
    public async Task<IActionResult> Messages(CancellationToken cancellationToken)
    {
        var result = await queries.GetMessagesAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
