using DukeERP.Application.Modules.Common;

namespace DukeERP.Application.Modules.Departments;

public interface IDepartmentsQueries
{
    Task<PagedResult<DepartamentoDto>> GetAllDepartmentAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<DepartamentoDto?> GetDepartmentByIdAsync(
        int departmentId,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> DeleteDepartmentByIdAsync(
        int departmentId,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> AddDepartmentAsync(
        DepartamentoDto request,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> UpdateDepartmentFullAsync(
        int departmentId,
        DepartamentoDto request,
        CancellationToken cancellationToken = default);
}
