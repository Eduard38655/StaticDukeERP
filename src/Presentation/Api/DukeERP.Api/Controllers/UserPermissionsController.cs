using System.Globalization;
using System.Security.Claims;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.Catalogos.Contracts;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Programa 16 PERMISOS A USUARIOS (dbo.nomdbfpermisos y nomdbfpermisos2 vía dbo.pa_gen_permisos_usuarios).
/// AccessMiddleware vuelve a leer los permisos en cada solicitud, así que los cambios aplican de inmediato.
/// </summary>
[ApiController]
[Route("api/permisos-usuarios")]
public sealed class UserPermissionsController(PermisosUsuarioService service) : ControllerBase
{
    [RequireAccess(16)]
    [HttpGet]
    public async Task<IActionResult> GetUsers([FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await service.ListarUsuariosAsync(search, cancellationToken));

    [RequireAccess(16)]
    [HttpGet("{codigo:int}")]
    public async Task<IActionResult> GetById(int codigo, CancellationToken cancellationToken)
    {
        var result = await service.ObtenerAsync(codigo, cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : Ok(result.Value);
    }

    [RequireAccess(16, Capability.Modificar)]
    [HttpPut("{codigo:int}")]
    public async Task<IActionResult> Update(int codigo, [FromBody] PermisosUsuarioRequest request, CancellationToken cancellationToken)
    {
        var actor = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);
        var result = await service.GuardarAsync(codigo, actor, request.Programas ?? [], request.Otros ?? [], cancellationToken);
        if (result.IsFailure) return result.Error.ToProblemResult(HttpContext);
        var actualizado = await service.ObtenerAsync(codigo, cancellationToken);
        return actualizado.IsFailure ? actualizado.Error.ToProblemResult(HttpContext) : Ok(actualizado.Value);
    }
}
