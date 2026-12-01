using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Application.Modules.Employees;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.Employees;

[ApiController]
[Route("employees")]
public sealed class EmployeesController(IEmployeesQueries queries) : ControllerBase
{

    [RequireAccess(500, Capability.Consultar)]
    [HttpGet("users", Name = "GetAllEmployees")]
    public async Task<IActionResult> Users([FromQuery] string? search, [FromQuery] int page, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 10 : Math.Min(pageSize, 100);
        return Ok(await queries.GetAllEmployeesAsync(search, page, pageSize, cancellationToken));
    }



    [RequireAccess(500, Capability.Cancelar)]
    [HttpDelete("delete-users/{EmployeeId:int}")]
    public async Task<IActionResult> DeleteEmployee([FromRoute] int EmployeeId, CancellationToken cancellationToken)
    {
        var result = await queries.DeleteEmployeesAsync(EmployeeId, cancellationToken);
        if (!result)
        {
            return NotFound(new { message = "Employee not found", success = false });
        }


        return Ok(new {message="Employee deleted successfully",success=true});
    }
    [RequireAccess(500, Capability.Consultar)]
    [HttpGet("find-users/{EmployeeId:int}", Name = "GetEmployeeById")]
    public async Task<IActionResult> GetEmployeeById(
    [FromRoute] int EmployeeId,
    CancellationToken cancellationToken)
    {
        var employee = await queries.GetEmployeeByIdAsync(
            EmployeeId,
            cancellationToken
        );

        if (employee is null)
        {
            return NotFound(new
            {
                message = "Employee not found",
                success = false
            });
        }

        return Ok(employee);
    }

}
