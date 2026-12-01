using DukeERP.Application.Modules.InventoryReports;
using DukeERP.Infrastructure.Modules.InventoryReports;

namespace DukeERP.Api.Modules.InventoryReports;

public static class InventoryReportsModuleRegistration
{
    public static IServiceCollection AddInventoryReportsModule(this IServiceCollection services)
    {
        services.AddScoped<IInventoryReportQueries, InventoryReportQueries>();
        services.AddScoped<IInventoryReports, InventoryReportService>();
        return services;
    }
}
