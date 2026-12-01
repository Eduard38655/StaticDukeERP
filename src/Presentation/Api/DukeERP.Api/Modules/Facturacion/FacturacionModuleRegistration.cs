using DukeERP.Application.Modules.Facturacion;
using DukeERP.Application.Modules.Invoices;
using DukeERP.Infrastructure.Modules.Facturacion;
using DukeERP.Infrastructure.Modules.Invoices;

namespace DukeERP.Api.Modules.Facturacion;

/// <summary>
/// Registro DI de facturación pendiente (programa 7: modificar y convertir), listas de precios y precios especiales,
/// ProFormas y comisiones. IProcedureExecutor lo registra InventoryProcessesModuleRegistration.
/// </summary>
public static class FacturacionModuleRegistration
{
    public static IServiceCollection AddFacturacionModule(this IServiceCollection services)
    {
        services.AddScoped<IInvoiceEditing, InvoiceService>();
        services.AddScoped<IPriceListStore, PriceListStore>();
        services.AddScoped<PriceListService>();
        services.AddScoped<IProformaStore, ProformaStore>();
        services.AddScoped<ProformaService>();
        services.AddScoped<ICommissionQueries, CommissionQueries>();
        services.AddScoped<CommissionService>();
        return services;
    }
}
