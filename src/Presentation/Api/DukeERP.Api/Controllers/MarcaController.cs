using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Application.Modules.Marca;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/marcas")]
public sealed class MarcaController(
    IMarcaQueries marcaRepository) : ControllerBase
{
    // ============================================================
    // GET ALL
    // ============================================================

    [RequireAccess(3, Capability.Consultar)]
    [HttpGet("get-all-marcas", Name = "GetAllMarcas")]
    public async Task<IActionResult> GetAllMarcas(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var marcas = await marcaRepository.GetAllMarcasAsync(
            search,
            page,
            pageSize,
            cancellationToken);

        return Ok(marcas);
    }

    // ============================================================
    // GET BY ID
    // ============================================================

    [RequireAccess(3, Capability.Consultar)]
    [HttpGet("{marcaId:int}")]
    public async Task<IActionResult> GetMarcaById(
        [FromRoute] int marcaId,
        CancellationToken cancellationToken)
    {
        var marca = await marcaRepository.GetMarcaByIdAsync(
            marcaId,
            cancellationToken);

        if (marca is null)
        {
            return NotFound(new
            {
                message = $"No existe la marca con código {marcaId}"
            });
        }

        return Ok(marca);
    }

    // ============================================================
    // DELETE
    // ============================================================

    [RequireAccess(3, Capability.Cancelar)]
    [HttpDelete("delete-item/{marcaId:int}")]
    public async Task<IActionResult> DeleteMarca(
        [FromRoute] int marcaId,
        CancellationToken cancellationToken)
    {
        var result = await marcaRepository.DeleteMarcaAsync(
            marcaId,
            cancellationToken);

        if (!result.Success)
        {
            return NotFound(new
            {
                message = result.Message
            });
        }

        return Ok(new
        {
            success = result.Success,
            message = result.Message
        });
    }

    // ============================================================
    // INSERT
    // ============================================================

    [RequireAccess(3, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> InsertMarca(
        [FromBody] MarcaDto marca,
        CancellationToken cancellationToken)
    {
        var result = await marcaRepository.InsertMarcaAsync(
            marca,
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

    // ============================================================
    // UPDATE
    // ============================================================

    [RequireAccess(3, Capability.Modificar)]
    [HttpPut("{marcaId:int}")]
    public async Task<IActionResult> UpdateMarca(
        [FromRoute] int marcaId,
        [FromBody] MarcaDto marca,
        CancellationToken cancellationToken)
    {
        var result = await marcaRepository.UpdateMarcaAsync(
            marcaId,
            marca,
            cancellationToken);

        if (!result.Success)
        {
            return NotFound(new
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
