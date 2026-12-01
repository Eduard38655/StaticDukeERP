using DukeERP.Application.Modules.Catalogos;
using DukeERP.Infrastructure.Modules.Catalogos;

// Espacio de nombres de DI para que Program.cs registre el módulo con una sola línea.
namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Catálogos simples, permisos de usuarios, configuración general y utilitarios (programas 5–708).</summary>
public static class CatalogosModuleRegistration
{
    public static IServiceCollection AddCatalogosModule(this IServiceCollection services)
    {
        services.AddScoped<ICatalogoStore, SqlCatalogoStore>();
        services.AddScoped<CatalogoService>();
        services.AddScoped<IConfiguracionStore, ConfiguracionStore>();
        services.AddScoped<ConfiguracionService>();
        services.AddScoped<IPermisosUsuarioStore, PermisosUsuarioStore>();
        services.AddScoped<PermisosUsuarioService>();
        services.AddScoped<IEmpresaStore, EmpresaStore>();
        services.AddScoped<EmpresaService>();
        services.AddScoped<ICambioPrecioStore, CambioPrecioStore>();
        services.AddScoped<CambioPrecioService>();
        services.AddScoped<ITasaItbisStore, TasaItbisStore>();
        services.AddScoped<TasaItbisService>();
        services.AddScoped<IComponenteStore, ComponenteStore>();
        services.AddScoped<ComponenteService>();
        return services;
    }
}
