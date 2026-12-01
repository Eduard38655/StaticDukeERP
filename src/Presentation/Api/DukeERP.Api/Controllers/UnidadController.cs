using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Application.Modules.TipoAnulacion;
using DukeERP.Application.Modules.Unidad;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/units")]
public sealed class UnidadController(IUnitQueries queries) : ControllerBase
{

    [RequireAccess(4, Capability.Consultar)]
    [HttpGet("get-all-unit")]
    public async Task<IActionResult> GetAllUnitAsyncd([FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) {


        var result = await queries.GetAllUnitAsync(
       search,
       Math.Max(page, 1),
       Math.Clamp(pageSize, 1, 100),
       cancellationToken);

        return Ok(result);




    }
    [RequireAccess(4, Capability.Modificar)]
    [HttpPatch("update-unit/{UnitId:int}")]
    public async Task<IActionResult> UpdateUnitAsync(
     [FromRoute] int UnitId,
     [FromBody] UnidadDto unit,
     CancellationToken cancellationToken = default)
    {
        var result = await queries.UpdateUnitAsync(
            UnitId,
            unit,
            cancellationToken);

        if (!result.Success)
        {
            return BadRequest(new
            {
                success = result.Success,
                message = result.Message
            });
        }


        return Ok(new
        {
            success = result.Success,
            message = result.Message
        });
    }


    [RequireAccess(4, Capability.Cancelar)]
    [HttpDelete("delete-unit/{UnitId:int}")]
    public async Task<IActionResult> Actualizar([FromRoute] int UnitId,CancellationToken cancellationToken = default)
    {

        var result = await queries.DeleteItemAsync(UnitId, cancellationToken);

        if (!result.Success)
        {
            return BadRequest(new
            {
                success = result.Success,
                message = result.Message
            });
        }

        return Ok(new
        {
            success = result.Success,
            message = result.Message
        });
    }



    [RequireAccess(4, Capability.Crear)]
    [HttpPost("insert-item")]
    public async Task<IActionResult> InsertUnitAsync([FromBody] UnidadDto Unit,CancellationToken cancellationToken = default)
    {


        var result = await queries.InsertUnitAsync(
    Unit,
    cancellationToken);
        if (!result.Success)
        {
            return BadRequest(new
            {
                success = result.Success,
                message = result.Message
            });
        }

        return Ok(new
        {
            success = result.Success,
            message = result.Message
        });

    }

}
