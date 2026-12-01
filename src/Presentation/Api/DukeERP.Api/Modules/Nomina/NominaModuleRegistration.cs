using DukeERP.Application.Modules.Nomina;
using DukeERP.Infrastructure.Modules.Nomina;

// Espacio de nombres de DI: Program.cs solo necesita una línea, sin using adicional.
namespace Microsoft.Extensions.DependencyInjection;

public static class NominaModuleRegistration
{
    public static IServiceCollection AddNominaModule(this IServiceCollection services)
    {
        services.AddScoped<INominaCatalogos, NominaCatalogosQueries>();
        services.AddScoped<IEmpleadosNomina, EmpleadosNominaQueries>();
        services.AddScoped<INominaPrestamos, NominaPrestamosQueries>();
        services.AddScoped<INominaRegistros, NominaRegistrosQueries>();
        services.AddScoped<INominaStore, NominaStore>();
        services.AddScoped<NominaProcesoService>();
        services.AddScoped<INominaRrhh, NominaRrhhQueries>();
        return services;
    }
}
