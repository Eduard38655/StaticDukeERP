using DukeERP.Application.Modules.Common;

namespace DukeERP.Application.Modules.Inventory;

public interface IInventoryQueries
{
    Task<PagedResult<InventoryDto>> GetAllInventoriesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    );

    Task<InventoryDto?> GetInventoryByIdAsync(
        int inventoryId,
        CancellationToken cancellationToken = default
    );

    Task<(bool Success, string Message)> DeleteItemByIdAsync(int inventoryId, CancellationToken cancellationToken = default);

    Task<bool> AddInventoryItemAsync(
        OriginalnvDto request,
        CancellationToken cancellationToken = default
    );

    Task<InventoryDto?> UpdateProductFullAsync(
        int inventoryId,
        InventoryDto request,
        CancellationToken cancellationToken = default
    );
}
