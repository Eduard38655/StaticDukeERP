using DukeERP.Application.Modules.Cxc;
using DukeERP.Infrastructure.Modules.Cxc;

namespace DukeERP.Api.Modules.Cxc;

/// <summary>Registro DI de los procesos y consultas de cuentas por cobrar (45–49, 59–63, 104, 106, 109, 110).</summary>
public static class CxcProcessesModuleRegistration
{
    public static IServiceCollection AddCxcProcessesModule(this IServiceCollection services)
    {
        services.AddScoped<ICxcProcessStore, CxcProcessStore>();
        services.AddScoped<ICxcProcesses, CxcProcessService>();
        return services;
    }
}
