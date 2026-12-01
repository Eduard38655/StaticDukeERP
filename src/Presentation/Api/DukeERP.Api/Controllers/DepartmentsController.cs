using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Application.Modules.Departments;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/departments")]
public sealed class DepartmentsController(
    IDepartmentService service) : ControllerBase
{
    // ============================================================
    // GET ALL
    // ============================================================

    [RequireAccess(2, Capability.Consultar)]
    [HttpGet("get-all-departments", Name = "GetAllDepartments")]
    public async Task<IActionResult> GetAllDepartments(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await service.GetAllAsync(
            search,
            page,
            pageSize,
            cancellationToken);

        return Ok(result);
    }

    // ============================================================
    // GET BY ID
    // ============================================================

    [RequireAccess(2, Capability.Consultar)]
    [HttpGet("find-byId/{departmentId:int}")]
    public async Task<IActionResult> GetDepartmentById(
        [FromRoute] int departmentId,
        CancellationToken cancellationToken)
    {
        var department =
            await service.GetByIdAsync(
                departmentId,
                cancellationToken);

        if (department is null)
        {
            return NotFound(new
            {
                success = false,
                message = $"No existe el departamento {departmentId}"
            });
        }

        return Ok(department);
    }

    // ============================================================
    // DELETE
    // ============================================================

    [RequireAccess(2, Capability.Cancelar)]
    [HttpDelete("delete-item/{departmentId:int}")]
    public async Task<IActionResult> DeleteDepartment(
        [FromRoute] int departmentId,
        CancellationToken cancellationToken)
    {
        var result =
            await service.DeleteAsync(
                departmentId,
                cancellationToken);

        if (!result.Success)
        {
            return Conflict(new
            {
                success = false,
                message = result.Message
            });
        }

        return Ok(new
        {
            success = true,
            message = result.Message
        });
    }

    // ============================================================
    // CREATE
    // ============================================================

    [RequireAccess(2, Capability.Crear)]
    [HttpPost("insert-item")]
    public async Task<IActionResult> AddDepartment(
        [FromBody] DepartamentoDto request,
        CancellationToken cancellationToken)
    {
        var result =
            await service.CreateAsync(
                request,
                cancellationToken);

        if (!result.Success)
        {
            return Conflict(new
            {
                success = false,
                message = result.Message
            });
        }

        return Ok(new
        {
            success = true,
            message = result.Message
        });
    }

    // ============================================================
    // UPDATE
    // ============================================================

    [RequireAccess(2, Capability.Modificar)]
    [HttpPatch("actualizar-item/{departmentId:int}")]
    public async Task<IActionResult> UpdateDepartment(
        [FromRoute] int departmentId,
        [FromBody] DepartamentoDto request,
        CancellationToken cancellationToken)
    {
        var result =
            await service.UpdateAsync(
                departmentId,
                request,
                cancellationToken);

        if (!result.Success)
        {
            return Conflict(new
            {
                success = false,
                message = result.Message
            });
        }

        return Ok(new
        {
            success = true,
            message = result.Message
        });
    }
}
