using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Application.Abstractions.Persistence;
using Microsoft.Data.SqlClient;

namespace DukeERP.Infrastructure.Modules.Platform;

internal static class PlatformAvailabilityGuard
{
    private static readonly string[] ExternalDatabases = ["Duke_Comun", "duke2", "Utilitarios"];

    public static async Task<Result<T>> ExecuteAsync<T>(Func<Task<T>> operation)
    {
        try
        {
            var value = await operation();
            return Result<T>.Success(value);
        }
        catch (InvalidOperationException ex) when (IsConnectionNotConfigured(ex))
        {
            return Result<T>.Failure(Unavailable(ex.Message));
        }
        catch (DatabaseUnavailableException ex)
        {
            return Result<T>.Failure(Unavailable(ex.Message));
        }
        catch (SqlException ex) when (IsExternalDatabaseUnavailable(ex))
        {
            return Result<T>.Failure(Unavailable(ex.Message));
        }
    }

    public static async Task<Result<T>> ExecuteResultAsync<T>(Func<Task<Result<T>>> operation)
    {
        try
        {
            return await operation();
        }
        catch (InvalidOperationException ex) when (IsConnectionNotConfigured(ex))
        {
            return Result<T>.Failure(Unavailable(ex.Message));
        }
        catch (DatabaseUnavailableException ex)
        {
            return Result<T>.Failure(Unavailable(ex.Message));
        }
        catch (SqlException ex) when (IsExternalDatabaseUnavailable(ex))
        {
            return Result<T>.Failure(Unavailable(ex.Message));
        }
    }

    private static bool IsConnectionNotConfigured(InvalidOperationException ex) =>
        ex.Message.Contains("is not configured", StringComparison.OrdinalIgnoreCase);

    private static bool IsExternalDatabaseUnavailable(SqlException ex) =>
        ex.Number is 208 or 4060 or 911 &&
        Array.Exists(ExternalDatabases, db => ex.Message.Contains(db, StringComparison.OrdinalIgnoreCase));

    private static Error Unavailable(string detalle) =>
        Error.Unavailable(
            "Platform.DukeComunUnavailable",
            $"La base Duke_Comun u otra base externa requerida no está disponible: {detalle}");
}
