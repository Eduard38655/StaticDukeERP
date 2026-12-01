using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.InventoryAdjustments;

public interface IAdjustmentService
{
    Task<AdjustmentOptions> GetOptionsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdjustmentProduct>> GetProductsAsync(string? search, int warehouseId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdjustmentUnit>> GetUnitsAsync(int productId, CancellationToken cancellationToken = default);
    Task<PagedResult<AdjustmentSummary>> GetAllAsync(AdjustmentFilter filter, CancellationToken cancellationToken = default);
    Task<AdjustmentDocument?> GetByIdAsync(string number, CancellationToken cancellationToken = default);
    Task<Result<AdjustmentCreated>> CreateAsync(CreateAdjustmentCommand command, CancellationToken cancellationToken = default);
    Task<Result<AdjustmentCanceled>> CancelAsync(string number, CancelAdjustmentCommand command, CancellationToken cancellationToken = default);
}
