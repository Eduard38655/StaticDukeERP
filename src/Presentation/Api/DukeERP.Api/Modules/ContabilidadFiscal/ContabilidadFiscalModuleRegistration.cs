using DukeERP.Application.Modules.Accounting;
using DukeERP.Application.Modules.NCF;
using DukeERP.Infrastructure.Modules.Accounting;
using DukeERP.Infrastructure.Modules.NCF;

namespace DukeERP.Api.Modules.ContabilidadFiscal;

/// <summary>Registro DI del grupo Contabilidad y Fiscal (NCF/DGII) — migración legacy SPS.</summary>
public static class ContabilidadFiscalModuleRegistration
{
    public static IServiceCollection AddContabilidadFiscalModule(this IServiceCollection services)
    {
        services.AddScoped<IJournalEntryEditor, JournalEntryEditor>();
        services.AddScoped<IJournalEntryOperations, JournalEntryOperationsService>();
        services.AddScoped<IAccountingLedgerQueries, AccountingLedgerQueries>();
        services.AddScoped<IAccountingMaintenanceStore, AccountingMaintenanceStore>();
        services.AddScoped<IAccountingMaintenance, AccountingMaintenanceService>();
        services.AddScoped<IFiscalSequenceStore, FiscalSequenceStore>();
        services.AddScoped<IFiscalSequenceService, FiscalSequenceService>();
        services.AddScoped<IFiscalPeriodStore, FiscalPeriodStore>();
        services.AddScoped<IFiscalPeriodService, FiscalPeriodService>();
        return services;
    }
}
