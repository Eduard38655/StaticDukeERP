using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.CxpProcesos;

/// <summary>
/// Procesos de escritura de Cuentas por pagar. Toda escritura que tiene procedimiento legacy
/// (pa_cxp_* / pa_ban_*) se delega en él; las cancelaciones sin procedimiento se hacen en una
/// transacción Dapper con bloqueo de aplicación.
/// </summary>
public interface ICxpProcesses
{
    Task<Result<CxpProcesosContexto>> GetContextAsync(CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<CxpCuentaContableItem>>> SearchAccountsAsync(string? search, CancellationToken cancellationToken = default);

    Task<Result<CxpSuplidorResumen>> GetSupplierAsync(int supplierId, int currency, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<CxpFacturaPendiente>>> GetPendingInvoicesAsync(int supplierId, int currency, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<CxpFacturaPendiente>>> GetSupplierInvoicesAsync(int supplierId, int currency, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<CxpAdelantoPendiente>>> GetPendingAdvancesAsync(int supplierId, int currency, CancellationToken cancellationToken = default);

    Task<Result<CxpRegistroDetalle>> GetRecordAsync(string number, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CreateRecordAsync(RegistroFacturaInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> UpdateRecordAsync(string number, RegistroFacturaInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CancelRecordAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<PagedResult<CxpPagoResumen>>> GetPaymentsAsync(CxpPagoFiltro filter, CancellationToken cancellationToken = default);

    Task<Result<CxpPagoDetalle>> GetPaymentAsync(string number, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CreatePaymentAsync(PagoFacturasInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CancelPaymentAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CreateAdvanceAsync(PagoAdelantadoInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> ApplyAdvancesAsync(AplicacionAdelantosInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CreateNoteAsync(NotaDebCreInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CancelNoteAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CreateExpenseAsync(EgresoInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> UpdateExpenseAsync(string number, EgresoInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CancelExpenseAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CreateCheckRequestAsync(SolicitudChequeInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> UpdateCheckRequestAsync(string number, SolicitudChequeInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CancelCheckRequestAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default);
}
