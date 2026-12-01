using DukeERP.Application.Modules.CxpProcesos;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.BancosProcesos;

public interface IBankProcesses
{
    Task<Result<DocumentoGuardado>> CreateMovementAsync(MovimientoBancarioInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> UpdateMovementAsync(int number, MovimientoBancarioInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CancelMovementAsync(int number, CancelacionInput input, int user, CancellationToken cancellationToken = default);

    Task<Result<ConciliacionPreparada>> PrepareReconciliationAsync(int account, DateTime date, CancellationToken cancellationToken = default);

    Task<Result<DocumentoGuardado>> CreateReconciliationAsync(ConciliacionInput input, int user, CancellationToken cancellationToken = default);
}
