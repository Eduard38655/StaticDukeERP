using DukeERP.Application.Modules.Common;

namespace DukeERP.Application.Modules.Departments;

public sealed class DepartmentService : IDepartmentService
{
    private readonly IDepartmentsQueries _queries;

    public DepartmentService(IDepartmentsQueries queries)
    {
        _queries = queries ?? throw new ArgumentNullException(nameof(queries));
    }

    public Task<PagedResult<DepartamentoDto>> GetAllAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default)
        => _queries.GetAllDepartmentAsync(search, page, pageSize, cancellationToken);

    public Task<DepartamentoDto?> GetByIdAsync(int departmentId, CancellationToken cancellationToken = default)
        => _queries.GetDepartmentByIdAsync(departmentId, cancellationToken);

    public Task<(bool Success, string Message)> CreateAsync(DepartamentoDto request, CancellationToken cancellationToken = default)
        => _queries.AddDepartmentAsync(request, cancellationToken);

    public Task<(bool Success, string Message)> UpdateAsync(int departmentId, DepartamentoDto request, CancellationToken cancellationToken = default)
        => _queries.UpdateDepartmentFullAsync(departmentId, request, cancellationToken);

    public Task<(bool Success, string Message)> DeleteAsync(int departmentId, CancellationToken cancellationToken = default)
        => _queries.DeleteDepartmentByIdAsync(departmentId, cancellationToken);
}
