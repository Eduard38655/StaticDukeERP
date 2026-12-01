using DukeERP.Api.Modules.Security;
using DukeERP.Api.Common;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Application.Modules.Inventory;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.Inventory;

[ApiController]
[Route("api/inventario")]
public sealed class InventoryController : ControllerBase
{
    private readonly IInventoryQueries _queries;

    public InventoryController(IInventoryQueries queries)
    {
        _queries = queries;
    }

    [RequireAccess(1, Capability.Consultar)]
    [HttpGet("obtener-items")]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _queries.GetAllInventoriesAsync(search, page, pageSize, cancellationToken);

            return Ok(new
            {
                items = result.Items,
                page = result.Page,
                pageSize = result.PageSize,
                totalItems = result.TotalItems,
                totalPages = result.TotalPages
            });
        }
        catch (Exception exception) when (SqlRequestCancellationMiddleware.IsRequestCancellation(exception, cancellationToken))
        {
            return StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
    }

    [RequireAccess(1, Capability.Consultar)]
    [HttpGet("obtener-item/{inventoryId:int}")]
    public async Task<IActionResult> GetById(
        int inventoryId,
        CancellationToken cancellationToken)
    {
        var product =
            await _queries.GetInventoryByIdAsync(
                inventoryId,
                cancellationToken
            );

        if (product is null)
        {
            return NotFound(new
            {
                message = "Producto no encontrado",
                success = false
            });
        }

        return Ok(product);
    }

    [RequireAccess(1, Capability.Cancelar)]
    [HttpDelete("eliminar-item/{inventoryId:int}")]
    public async Task<IActionResult> Delete(
        int inventoryId,
        CancellationToken cancellationToken)
    {
        var result =
            await _queries.DeleteItemByIdAsync(
                inventoryId,
                cancellationToken
            );

        if (!result.Success)
        {
            return NotFound(new
            {
                message = result.Message,
                success = result.Success
            });
        }

        return Ok(new
        {
            message = result.Message,
            success = result.Success
        });
    }
    [RequireAccess(1, Capability.Crear)]
    [HttpPost("guardar-item")]
    public async Task<IActionResult> Insert(
        [FromBody] OriginalnvDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var inserted =
                await _queries.AddInventoryItemAsync(
                    request,
                    cancellationToken
                );

            if (!inserted)
            {
                return StatusCode(500, new
                {
                    message = "No se pudo insertar el producto",
                    success = false
                });
            }

            return Ok(new
            {
                message = "Producto insertado correctamente",
                success = true
            });
        }
        catch (Exception ex)
        {

            return StatusCode(500, new
            {
                message = ex.Message,
                success = false
            });
        }
    }

    [RequireAccess(1, Capability.Modificar)]
    [HttpPut("actualizar-item/{inventoryId:int}")]
    public async Task<IActionResult> Update(
        int inventoryId,
        [FromBody] InventoryDto request,
        CancellationToken cancellationToken)
    {
        var updated =
            await _queries.UpdateProductFullAsync(
                inventoryId,
                request,
                cancellationToken
            );

        if (updated is null)
        {
            return NotFound(new
            {
                message = "Producto no encontrado",
                success = false
            });
        }

        return Ok(updated);
    }
}
