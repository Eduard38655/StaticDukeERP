using DukeERP.Application.Modules.BancosProcesos;
using DukeERP.Application.Modules.CxpProcesos;
using DukeERP.Application.Modules.CxpReportes;
using DukeERP.Infrastructure.Modules.BancosProcesos;
using DukeERP.Infrastructure.Modules.CxpProcesos;
using DukeERP.Infrastructure.Modules.CxpReportes;

namespace DukeERP.Api.Modules.CxpBancos;

/// <summary>Registro DI del grupo Cuentas por pagar y Bancos (procesos sobre procedimientos legacy y reportes).</summary>
public static class CxpBancosModuleRegistration
{
    public static IServiceCollection AddCxpBancosModule(this IServiceCollection services)
    {
        services.AddScoped<ICxpProcesses>(provider => new CxpProcesses(
            provider.GetRequiredService<DukeERP.Application.Abstractions.Persistence.ISqlConnectionFactory>()));
        services.AddScoped<IBankProcesses>(provider => new BankProcesses(
            provider.GetRequiredService<DukeERP.Application.Abstractions.Persistence.ISqlConnectionFactory>()));
        services.AddScoped<ICxpBancosReports>(provider => new CxpBancosReports(
            provider.GetRequiredService<DukeERP.Application.Abstractions.Persistence.ISqlConnectionFactory>()));
        services.AddScoped<ICajaChicaReports>(provider => new CajaChicaReports(
            provider.GetRequiredService<DukeERP.Application.Abstractions.Persistence.ISqlConnectionFactory>()));
        return services;
    }
}
