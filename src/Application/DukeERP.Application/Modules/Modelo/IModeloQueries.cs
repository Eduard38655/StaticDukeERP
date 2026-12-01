using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Modelo;

public interface IModeloQueries
{
    Task<PagedResult<ModeloDto>> GetAllModelosAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ModeloDto?> GetModeloByIdAsync(
        int modeloId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ModeloMarcaDto>> GetMarcasAsync(
        CancellationToken cancellationToken = default);

    Task<Result<ModeloDto>> CreateModeloAsync(
        int codMar,
        string desMod,
        CancellationToken cancellationToken = default);

    Task<Result<ModeloDto>> UpdateModeloAsync(
        int codMod,
        int codMar,
        string desMod,
        int nulo,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteModeloAsync(
        int codMod,
        CancellationToken cancellationToken = default);
}
