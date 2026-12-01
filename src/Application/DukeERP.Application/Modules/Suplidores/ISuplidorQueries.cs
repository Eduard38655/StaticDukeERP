using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Entities;

namespace DukeERP.Application.Modules.Suplidores;

public interface ISuplidorQueries
{
    Task<PagedResult<SuplidorDto>> GetAllAsync(string? search, bool includeInactive, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<SuplidorDto?> GetByIdAsync(int supplierId, CancellationToken cancellationToken = default);

    Task<CatalogosSuplidorDto> GetCatalogsAsync(CancellationToken cancellationToken = default);

    Task<Result<SuplidorDto>> CreateAsync(Suplidor supplier, CancellationToken cancellationToken = default);

    Task<Result<SuplidorDto>> UpdateAsync(int supplierId, Suplidor supplier, CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(int supplierId, CancellationToken cancellationToken = default);
}
