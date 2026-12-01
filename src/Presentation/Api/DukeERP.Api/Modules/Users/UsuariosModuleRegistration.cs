using DukeERP.Application.Modules.Users;
using DukeERP.Infrastructure.Modules.Users;

// Espacio de nombres de DI para que Program.cs registre el módulo con una sola línea.
namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Administración de usuarios del sistema (programa 16) sobre nomdbfautenticacion.</summary>
public static class UsuariosModuleRegistration
{
    public static IServiceCollection AddUsuariosModule(this IServiceCollection services)
    {
        services.AddScoped<IUsuariosSistemaStore, UsuariosSistemaStore>();
        services.AddScoped<UsuariosSistemaService>();
        return services;
    }
}
