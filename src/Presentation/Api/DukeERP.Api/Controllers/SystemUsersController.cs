using System.Globalization;
using System.Security.Claims;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Api.Modules.Users.Contracts;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Usuarios del sistema (programa 16 PERMISOS A USUARIOS): cuentas web de dbo.nomdbfautenticacion por empleado.
/// Consultar lista y auditoría; Crear da de alta una cuenta; Modificar restablece clave, bloquea, desbloquea
/// y revoca sesiones. El actor sale siempre de la cookie de sesión.
/// </summary>
[ApiController]
[Route("api/system-users")]
public sealed class SystemUsersController(UsuariosSistemaService service) : ControllerBase
{
    private static readonly Dictionary<string, EstadoUsuarioFiltro> Estados = new(StringComparer.OrdinalIgnoreCase)
    {
        ["todos"] = EstadoUsuarioFiltro.Todos,
        ["con-cuenta"] = EstadoUsuarioFiltro.ConCuenta,
        ["sin-cuenta"] = EstadoUsuarioFiltro.SinCuenta,
        ["bloqueados"] = EstadoUsuarioFiltro.Bloqueados,
        ["cambio-pendiente"] = EstadoUsuarioFiltro.CambioPendiente
    };

    [RequireAccess(UsuariosSistemaService.CodigoPrograma)]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] string? estado,
        CancellationToken cancellationToken)
    {
        if (!Estados.TryGetValue(string.IsNullOrWhiteSpace(estado) ? "todos" : estado.Trim(), out var filtro))
            return Error.Validation("Usuarios.EstadoInvalido", "El estado de filtro no es válido.").ToProblemResult(HttpContext);
        return Ok(await service.ListarAsync(search, filtro, cancellationToken));
    }

    [RequireAccess(UsuariosSistemaService.CodigoPrograma)]
    [HttpGet("{codigo:int}")]
    public async Task<IActionResult> GetById(int codigo, CancellationToken cancellationToken) =>
        Responder(await service.ObtenerAsync(codigo, cancellationToken));

    [RequireAccess(UsuariosSistemaService.CodigoPrograma)]
    [HttpGet("audit")]
    public async Task<IActionResult> GetAudit([FromQuery] int? codigo, [FromQuery] string? evento,
        [FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var result = await service.ListarAuditoriaAsync(codigo, evento, Utc(desde), Utc(hasta), page, pageSize, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(UsuariosSistemaService.CodigoPrograma, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CrearUsuarioSistemaRequest request, CancellationToken cancellationToken)
    {
        var result = await service.CrearAsync(request.Codigo, request.Usuario, request.ClaveTemporal, request.Confirmacion,
            Actor(), Direccion(), cancellationToken);
        return result.IsFailure
            ? result.Error.ToProblemResult(HttpContext)
            : CreatedAtAction(nameof(GetById), new { codigo = request.Codigo }, result.Value);
    }

    [RequireAccess(UsuariosSistemaService.CodigoPrograma, Capability.Modificar)]
    [HttpPost("{codigo:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int codigo, [FromBody] RestablecerClaveRequest request,
        CancellationToken cancellationToken) =>
        Responder(await service.RestablecerClaveAsync(codigo, request.ClaveTemporal, request.Confirmacion, Actor(),
            Direccion(), cancellationToken));

    [RequireAccess(UsuariosSistemaService.CodigoPrograma, Capability.Modificar)]
    [HttpPost("{codigo:int}/lock")]
    public async Task<IActionResult> Lock(int codigo, CancellationToken cancellationToken) =>
        Responder(await service.CambiarBloqueoAsync(codigo, true, Actor(), Direccion(), cancellationToken));

    [RequireAccess(UsuariosSistemaService.CodigoPrograma, Capability.Modificar)]
    [HttpPost("{codigo:int}/unlock")]
    public async Task<IActionResult> Unlock(int codigo, CancellationToken cancellationToken) =>
        Responder(await service.CambiarBloqueoAsync(codigo, false, Actor(), Direccion(), cancellationToken));

    [RequireAccess(UsuariosSistemaService.CodigoPrograma, Capability.Modificar)]
    [HttpPost("{codigo:int}/revoke-sessions")]
    public async Task<IActionResult> RevokeSessions(int codigo, CancellationToken cancellationToken) =>
        Responder(await service.RevocarSesionesAsync(codigo, Actor(), Direccion(), cancellationToken));

    private IActionResult Responder(Result<UsuarioSistema> result) =>
        result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);

    private int Actor() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);

    private string? Direccion() => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Fechas sin zona se interpretan como UTC (el cliente envía instantes ISO con Z).</summary>
    private static DateTime? Utc(DateTime? valor) => valor switch
    {
        null => null,
        { Kind: DateTimeKind.Local } fecha => fecha.ToUniversalTime(),
        { Kind: DateTimeKind.Unspecified } fecha => DateTime.SpecifyKind(fecha, DateTimeKind.Utc),
        _ => valor
    };
}
