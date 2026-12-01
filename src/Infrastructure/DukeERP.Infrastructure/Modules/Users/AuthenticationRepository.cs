using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Users;
using Microsoft.Extensions.Logging;

namespace DukeERP.Infrastructure.Modules.Users;

public sealed partial class AuthenticationRepository(ISqlConnectionFactory connectionFactory,
    ILogger<AuthenticationRepository> logger) : IAuthenticationRepository
{
    private const string AccountSql = """
        SELECT a.codemp AS EmployeeCode, RTRIM(a.nomusu_normalizado) AS Username,
            RTRIM(e.nomemp) AS DisplayName, a.password_hash AS PasswordHash,
            a.esta_bloqueado AS IsLocked,
            CAST(CASE WHEN e.nulo <> 0 THEN 1 ELSE 0 END AS bit) AS IsInactive,
            a.debe_cambiar_clave AS MustChangePassword, a.version_seguridad AS SecurityVersion,
            a.row_version AS RowVersion
        FROM dbo.nomdbfautenticacion a
        INNER JOIN dbo.nomdbfempleados e ON e.CodEmp = a.codemp
        """;

    public async Task<AuthenticationAccount?> FindByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<AuthenticationAccount>(new CommandDefinition(
            AccountSql + " WHERE LOWER(RTRIM(a.nomusu_normalizado)) = @Username;", new { Username = username },
            cancellationToken: cancellationToken));
    }

    public async Task<AuthenticationAccount?> FindByIdAsync(int employeeCode, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<AuthenticationAccount>(new CommandDefinition(
            AccountSql + " WHERE a.codemp = @EmployeeCode;", new { EmployeeCode = employeeCode },
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<AccessGrant>> GetPermissionsAsync(int employeeCode, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT numreg AS Code, RTRIM(desreg) AS Description,
                CAST(CASE WHEN perusu = 1 THEN 1 ELSE 0 END AS bit) AS Consult,
                CAST(CASE WHEN percre = 1 THEN 1 ELSE 0 END AS bit) AS [Create],
                CAST(CASE WHEN permod = 1 THEN 1 ELSE 0 END AS bit) AS Modify,
                CAST(CASE WHEN percan = 1 THEN 1 ELSE 0 END AS bit) AS Cancel,
                CAST(CASE WHEN perimp = 1 THEN 1 ELSE 0 END AS bit) AS [Print]
            FROM dbo.nomdbfpermisos WHERE codusu = @EmployeeCode;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<AccessGrant>(new CommandDefinition(sql,
            new { EmployeeCode = employeeCode }, cancellationToken: cancellationToken));
        return rows.GroupBy(row => row.Code).Select(group =>
        {
            var first = group.First();
            if (group.Count() > 1)
            {
                DuplicatePermission(logger, group.Key, employeeCode);
            }
            return first with
            {
                Consult = group.All(row => row.Consult), Create = group.All(row => row.Create),
                Modify = group.All(row => row.Modify), Cancel = group.All(row => row.Cancel), Print = group.All(row => row.Print)
            };
        }).ToArray();
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning,
        Message = "Duplicate permission code {Code} for employee {EmployeeCode}; conflicting grants are denied")]
    private static partial void DuplicatePermission(ILogger logger, int code, int employeeCode);

    public async Task<bool> ChangePasswordAsync(AuthenticationAccount account, string hash, string? address,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.nomdbfautenticacion SET password_hash = @Hash, debe_cambiar_clave = 0,
                version_seguridad = NEWID(), clave_cambiada_utc = SYSUTCDATETIME(),
                actualizado_por = @EmployeeCode, actualizado_utc = SYSUTCDATETIME(), intentos_fallidos = 0
            WHERE codemp = @EmployeeCode AND row_version = @RowVersion AND esta_bloqueado = 0;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var count = await connection.ExecuteAsync(new CommandDefinition(sql,
            new { account.EmployeeCode, account.RowVersion, Hash = hash }, transaction, cancellationToken: cancellationToken));
        if (count != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }
        await connection.ExecuteAsync(new CommandDefinition(AuditSql,
            new { account.EmployeeCode, EventName = "PasswordChanged", Address = address }, transaction,
            cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task RevokeSessionsAsync(int employeeCode, string? address, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.nomdbfautenticacion SET version_seguridad = NEWID(), actualizado_por = @EmployeeCode,
                actualizado_utc = SYSUTCDATETIME() WHERE codemp = @EmployeeCode;
            """, new { EmployeeCode = employeeCode }, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(AuditSql,
            new { EmployeeCode = employeeCode, EventName = "Logout", Address = address }, transaction,
            cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }

    private const string AuditSql = """
        INSERT INTO dbo.nomdbfautenticacion_auditoria (codemp, actor_codemp, evento, direccion_ip)
        VALUES (@EmployeeCode, @EmployeeCode, @EventName, @Address);
        """;

    public async Task AuditAsync(int? employeeCode, string eventName, string? address, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(AuditSql,
            new { EmployeeCode = employeeCode, EventName = eventName, Address = address }, cancellationToken: cancellationToken));
    }
}
