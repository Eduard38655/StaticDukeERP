using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Infrastructure.Modules.InventoryProcesses;

namespace DukeERP.Api.Modules.InventoryProcesses;

/// <summary>Procesos de inventario/ventas/compras: órdenes, compras, devoluciones, inventario inicial, cuadre, cierre, conduces y estadísticas.</summary>
public static class InventoryProcessesModuleRegistration
{
    public static IServiceCollection AddInventoryProcessesModule(this IServiceCollection services)
    {
        services.AddScoped<IProcedureExecutor, SqlProcedureExecutor>();
        services.AddScoped<IPurchasingProcessStore, SqlPurchasingProcessStore>();
        services.AddScoped<IOpeningInventoryProcessStore, SqlOpeningInventoryProcessStore>();
        services.AddScoped<ICashClosingStore, SqlCashClosingStore>();
        services.AddScoped<IDeliveryNoteStore, SqlDeliveryNoteStore>();
        services.AddScoped<ISalesStatisticsQueries, SqlSalesStatisticsQueries>();
        services.AddScoped<PurchasingProcessService>();
        services.AddScoped<DocumentCancellationService>();
        services.AddScoped<OpeningInventoryProcessService>();
        services.AddScoped<CashClosingService>();
        services.AddScoped<DeliveryNoteService>();
        services.AddScoped<SalesStatisticsService>();
        return services;
    }
}
