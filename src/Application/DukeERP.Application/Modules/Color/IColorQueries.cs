using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Color;

public interface IColorQueries
{
    Task<PagedResult<ColorDto>> GetAllColorsAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ColorDto?> GetColorByIdAsync(
        int colorId,
        CancellationToken cancellationToken = default);

    Task<Result<ColorDto>> CreateColorAsync(
        string description,
        CancellationToken cancellationToken = default);

    Task<Result<ColorDto>> UpdateColorAsync(
        int colorId,
        string description,
        int nulo,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteColorAsync(
        int colorId,
        CancellationToken cancellationToken = default);
}
