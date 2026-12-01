using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;
using TipoAnulacionEntity = DukeERP.Domain.Entities.TipoAnulacion;

namespace DukeERP.Application.Modules.TipoAnulacion;

public interface ITipoAnulacionQueries
{
    Task<PagedResult<TipoAnulacionEntity>> GetAllAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<TipoAnulacionEntity?> GetByIdAsync(
        int codigo,
        CancellationToken cancellationToken = default);

    Task<Result<TipoAnulacionEntity>> CreateAsync(
        string descripcion,
        CancellationToken cancellationToken = default);

    Task<Result<TipoAnulacionEntity>> UpdateAsync(
        int codigo,
        string descripcion,
        int nulo,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(
        int codigo,
        CancellationToken cancellationToken = default);
}
