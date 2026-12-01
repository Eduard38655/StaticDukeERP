using DukeERP.Application.Modules.Cxc;
using DukeERP.Infrastructure.Modules.Cxc;

// Espacio de nombres de DI para que Program.cs registre el módulo con una sola línea.
namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Formatos FRX de cuentas por cobrar de la tercera ola (cxc-reportes-frx-spec.md).</summary>
public static class CxcFrxReportsModuleRegistration
{
    public static IServiceCollection AddCxcFrxReportsModule(this IServiceCollection services)
    {
        services.AddScoped<ICxcFrxQueries, CxcFrxQueries>();
        services.AddScoped<ICxcFrxReports, CxcFrxReportService>();
        return services;
    }
}
