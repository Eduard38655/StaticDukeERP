using DukeERP.Application.Modules.Accounting;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;
using DukeERP.Infrastructure.Modules.Accounting;
using DukeERP.Infrastructure.Modules.Vehiculos;

namespace DukeERP.Api.Modules.ContabilidadVehiculos;

/// <summary>Registro DI del grupo «Contabilidad pendiente y vehículos» (ola 2): pase 633, estados financieros, SPEC 15.</summary>
public static class ContabilidadVehiculosModuleRegistration
{
    public static IServiceCollection AddContabilidadVehiculosModule(this IServiceCollection services)
    {
        services.AddScoped<IAccountingPostingStore, AccountingPostingStore>();
        services.AddScoped<IAccountingPosting, AccountingPostingService>();
        services.AddScoped<IFinancialStatements, FinancialStatementsService>();
        services.AddScoped<IVehicleServiceStore, VehicleServiceStore>();
        services.AddScoped<IVehicleServices, VehicleServices>();
        return services;
    }
}

/// <summary>Cuerpo de POST /api/accounting/postings. Documentos y total vienen de la vista previa (control de cambios).</summary>
public sealed record PostDayRequest(string? Clase, DateOnly Fecha, int DocumentosEsperados, decimal TotalEsperado, bool AceptarReglasInferidas);
