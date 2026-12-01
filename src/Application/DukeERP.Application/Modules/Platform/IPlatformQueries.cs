using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;

namespace DukeERP.Application.Modules.Platform;

public interface IPlatformQueries
{
    Task<Result<GeneralConfiguration>> GetConfigurationAsync(CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<PermissionGrant>>> GetPermissionsAsync(
        string usuario,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<AuditRecord>>> GetAuditAsync(
        DateTime? desde,
        DateTime? hasta,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<MessageQueueItem>>> GetMessagesAsync(CancellationToken cancellationToken = default);

    Task<Result<OperationalContext>> ValidateContextAsync(
        OperationalContext contexto,
        CancellationToken cancellationToken = default);
}
