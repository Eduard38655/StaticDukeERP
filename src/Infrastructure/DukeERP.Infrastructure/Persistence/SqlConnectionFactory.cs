using System.Data.Common;
using DukeERP.Application.Abstractions.Persistence;
using Microsoft.Data.SqlClient;

namespace DukeERP.Infrastructure.Persistence;

public sealed class SqlConnectionFactory : ISqlConnectionFactory
{
    private readonly SqlConnectionOptions _options;

    public SqlConnectionFactory(SqlConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public async Task<DbConnection> OpenConnectionAsync(
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            throw new InvalidOperationException(
                $"The connection string '{_options.ConnectionStringName}' is not configured.");
        }

        var connection = new SqlConnection(_options.ConnectionString);

        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException)
        {
            await connection.DisposeAsync();
            throw new DatabaseUnavailableException(
                "No se pudo establecer conexión con la base de datos Duke.",
                ex);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
