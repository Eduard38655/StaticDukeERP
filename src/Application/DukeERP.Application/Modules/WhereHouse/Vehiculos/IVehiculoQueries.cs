using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Entities;

namespace DukeERP.Application.Modules.WhereHouse.Vehiculos;

public interface IVehiculoQueries
{
    Task<PagedResult<VehiculoDto>> GetAllAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<VehiculoDto?> GetByIdAsync(int vehicleId, CancellationToken cancellationToken = default);

    Task<Result<VehiculoDto>> CreateAsync(Vehiculo vehicle, CancellationToken cancellationToken = default);

    Task<Result<VehiculoDto>> UpdateAsync(int vehicleId, Vehiculo vehicle, CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(int vehicleId, CancellationToken cancellationToken = default);
}

public interface IMantenimientoVehiculoQueries
{
    Task<IReadOnlyList<ProductoVehiculoDto>> GetProductsAsync(string category, CancellationToken cancellationToken = default);

    Task<PagedResult<MantenimientoVehiculoDto>> GetAllAsync(string category, string? search, int? modelId, int? year, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<MantenimientoVehiculoDto?> GetByIdAsync(MantenimientoVehiculoKey key, CancellationToken cancellationToken = default);

    Task<Result<MantenimientoVehiculoDto>> CreateAsync(MantenimientoVehiculoInput input, CancellationToken cancellationToken = default);

    Task<Result<MantenimientoVehiculoDto>> UpdateAsync(MantenimientoVehiculoKey key, MantenimientoVehiculoInput input, CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(MantenimientoVehiculoKey key, CancellationToken cancellationToken = default);
}

public interface ICicloCambioQueries
{
    Task<PagedResult<CicloCambioDto>> GetAllAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<CicloCambioDto?> GetByIdAsync(int cycleId, CancellationToken cancellationToken = default);

    Task<Result<CicloCambioDto>> CreateAsync(string description, int kms, int miles, int time, CancellationToken cancellationToken = default);

    Task<Result<CicloCambioDto>> UpdateAsync(int cycleId, string description, int kms, int miles, int time, int nulo, CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(int cycleId, CancellationToken cancellationToken = default);
}
