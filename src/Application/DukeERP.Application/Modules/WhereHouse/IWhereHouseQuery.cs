using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Entities;

namespace DukeERP.Application.Modules.WhereHouse;

public interface IWhereHouseQuery
{
    Task<PagedResult<Almacen>> GetAllWhereHousesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<Almacen?> GetWhereHouseByIdAsync(
        int almacenId,
        CancellationToken cancellationToken = default);

    Task<Result<Almacen>> CreateWhereHouseAsync(
        string description,
        CancellationToken cancellationToken = default);

    Task<Result<Almacen>> UpdateWhereHouseAsync(
        int almacenId,
        string description,
        int nulo,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteWhereHouseAsync(
        int almacenId,
        CancellationToken cancellationToken = default);
}
