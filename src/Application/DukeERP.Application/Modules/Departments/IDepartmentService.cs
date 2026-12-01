using DukeERP.Application.Modules.Common;

namespace DukeERP.Application.Modules.Departments;

public interface IDepartmentService
{
    Task<PagedResult<DepartamentoDto>> GetAllAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<DepartamentoDto?> GetByIdAsync(int departmentId, CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> CreateAsync(DepartamentoDto request, CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> UpdateAsync(int departmentId, DepartamentoDto request, CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> DeleteAsync(int departmentId, CancellationToken cancellationToken = default);
}
