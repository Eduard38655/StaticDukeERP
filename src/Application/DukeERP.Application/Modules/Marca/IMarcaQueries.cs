using DukeERP.Application.Modules.Common;

namespace DukeERP.Application.Modules.Marca;

public interface IMarcaQueries
{
    Task<PagedResult<MarcaDto>> GetAllMarcasAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<MarcaDto?> GetMarcaByIdAsync(
        int marcaId,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> DeleteMarcaAsync(
        int marcaId,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> UpdateMarcaAsync(
        int marcaId,
        MarcaDto marca,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> InsertMarcaAsync(
        MarcaDto marca,
        CancellationToken cancellationToken = default);
}
