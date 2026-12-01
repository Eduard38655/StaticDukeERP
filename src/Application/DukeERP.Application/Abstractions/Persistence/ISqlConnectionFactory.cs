using System.Data.Common;

namespace DukeERP.Application.Abstractions.Persistence;

public interface ISqlConnectionFactory
{
    Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}
