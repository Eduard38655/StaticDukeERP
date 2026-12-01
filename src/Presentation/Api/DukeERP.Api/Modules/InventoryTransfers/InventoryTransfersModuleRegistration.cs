using DukeERP.Application.Modules.InventoryReports;
using DukeERP.Application.Modules.InventoryTransfers;
using DukeERP.Infrastructure.Modules.InventoryReports;
using DukeERP.Infrastructure.Modules.InventoryTransfers;

namespace DukeERP.Api.Modules.InventoryTransfers;

/// <summary>
/// Ola 3: transferencias entre almacenes (reutiliza IProcedureExecutor e IPurchasingProcessStore del módulo de procesos)
/// y reportes de conduces INVREPCONDUCES001-004.
/// </summary>
public static class InventoryTransfersModuleRegistration
{
    public static IServiceCollection AddInventoryTransfersModule(this IServiceCollection services)
    {
        services.AddScoped<IInventoryTransferStore, SqlInventoryTransferStore>();
        services.AddScoped<InventoryTransferService>();
        services.AddScoped<IDeliveryNoteReportQueries, DeliveryNoteReportQueries>();
        services.AddScoped<DeliveryNoteReportService>();
        return services;
    }
}
