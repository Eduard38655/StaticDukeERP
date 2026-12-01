using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.MarcaVehiculo;

public interface IMarcaVehiculoQueries
{
    Task<PagedResult<MarcaVehiculoDto>> GetAllAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<MarcaVehiculoDto?> GetByIdAsync(
        int marcaId,
        CancellationToken cancellationToken = default);

    Task<Result<MarcaVehiculoDto>> CreateAsync(
        string desMar,
        CancellationToken cancellationToken = default);

    Task<Result<MarcaVehiculoDto>> UpdateAsync(
        int codMar,
        string desMar,
        int nulo,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(
        int codMar,
        CancellationToken cancellationToken = default);
}
