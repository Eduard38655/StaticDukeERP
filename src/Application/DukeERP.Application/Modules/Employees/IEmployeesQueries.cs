
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Employees;


namespace DukeERP.Application.Modules.Employees;
public interface IEmployeesQueries
{
    Task<PagedResult<EmployeeResponse>> GetAllEmployeesAsync(string? search, int page,int pageSize, CancellationToken cancellationToken = default);


    Task<bool>DeleteEmployeesAsync(int EmployeeId, CancellationToken cancellationToken = default);
    //Task<IReadOnlyList<EmployeeResponse>> GetEmployeesByIdsAsync(IEnumerable<int> employeeIds, CancellationToken cancellationToken = default);

    Task<EmployeeResponse?> GetEmployeeByIdAsync(
        int EmployeeId,
        CancellationToken cancellationToken = default
    );
}


