using System.Data.Common;
using Dapper;

namespace DukeERP.Infrastructure.Persistence;

internal static class SqlApplicationLock
{
    private const int LockTimeoutMilliseconds = 10_000;

    public static async Task AcquireAsync(
        DbConnection connection,
        DbTransaction transaction,
        string resource,
        CancellationToken cancellationToken)
    {
        const string sql = """
            DECLARE @Result int;

            EXEC @Result = sys.sp_getapplock
                @Resource = @Resource,
                @LockMode = N'Exclusive',
                @LockOwner = N'Transaction',
                @LockTimeout = @LockTimeout;

            SELECT @Result;
            """;

        var result = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { Resource = resource, LockTimeout = LockTimeoutMilliseconds },
            transaction,
            cancellationToken: cancellationToken));

        if (result < 0)
        {
            throw new TimeoutException($"No se pudo adquirir el bloqueo SQL para '{resource}'.");
        }
    }

    /// <summary>
    /// Variante de <see cref="AcquireAsync"/> sin transacción .NET ambiente: el lock queda ligado a la
    /// sesión (conexión) en vez de a una transacción. Úsala cuando el código que sigue invoca un
    /// stored procedure legacy que maneja su propia transacción internamente (BEGIN/COMMIT/ROLLBACK) —
    /// envolver ese EXEC en una transacción .NET propia rompe con "Transaction count after EXECUTE
    /// indicates a mismatching number of BEGIN and COMMIT statements" en cuanto el proc hace un ROLLBACK
    /// interno, porque ROLLBACK ignora el anidamiento y deshace también la transacción .NET externa.
    /// Debe liberarse explícitamente con <see cref="ReleaseSessionAsync"/> en un finally.
    /// </summary>
    public static async Task AcquireSessionAsync(
        DbConnection connection,
        string resource,
        CancellationToken cancellationToken)
    {
        const string sql = """
            DECLARE @Result int;

            EXEC @Result = sys.sp_getapplock
                @Resource = @Resource,
                @LockMode = N'Exclusive',
                @LockOwner = N'Session',
                @LockTimeout = @LockTimeout;

            SELECT @Result;
            """;

        var result = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { Resource = resource, LockTimeout = LockTimeoutMilliseconds },
            cancellationToken: cancellationToken));

        if (result < 0)
        {
            throw new TimeoutException($"No se pudo adquirir el bloqueo SQL para '{resource}'.");
        }
    }

    /// <summary>Libera un lock adquirido con <see cref="AcquireSessionAsync"/>.</summary>
    public static Task ReleaseSessionAsync(
        DbConnection connection,
        string resource,
        CancellationToken cancellationToken)
    {
        const string sql = "EXEC sys.sp_releaseapplock @Resource = @Resource, @LockOwner = N'Session';";

        return connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { Resource = resource },
            cancellationToken: cancellationToken));
    }
}
