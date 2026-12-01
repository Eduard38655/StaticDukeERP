using DukeERP.Api.Common;
using DukeERP.Api.Modules.Catalogos.Contracts;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>Programa 17 CONFIGURACION GENERAL (dbo.invdbfconfiguracion vía dbo.pa_gen_configuracion).</summary>
[ApiController]
[Route("api/configuracion")]
public sealed class GeneralConfigurationController(ConfiguracionService service) : ControllerBase
{
    [RequireAccess(17)]
    [HttpGet("general")]
    public async Task<IActionResult> GetAll([FromQuery] int? modulo, [FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await service.ListarAsync(modulo, search, cancellationToken));

    [RequireAccess(17, Capability.Modificar)]
    [HttpPut("general")]
    public async Task<IActionResult> Update([FromBody] CambiosConfiguracionRequest request, CancellationToken cancellationToken)
    {
        var result = await service.GuardarAsync(request.Cambios ?? [], cancellationToken);
        return result.IsFailure ? result.Error.ToProblemResult(HttpContext) : NoContent();
    }
}
