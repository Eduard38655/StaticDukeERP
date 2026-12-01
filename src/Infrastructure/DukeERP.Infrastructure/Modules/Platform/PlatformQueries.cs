using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;

namespace DukeERP.Infrastructure.Modules.Platform;

public sealed class PlatformQueries : IPlatformQueries
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public PlatformQueries(ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public Task<Result<GeneralConfiguration>> GetConfigurationAsync(CancellationToken cancellationToken = default) =>
        PlatformAvailabilityGuard.ExecuteAsync(async () =>
        {
            const string sql = """
                SELECT
                    (SELECT TOP (1) RTRIM(nomemp)
                        FROM dbo.invdbfsucursal
                        WHERE nulo = 0
                        ORDER BY codsuc) AS Empresa,
                    (SELECT TOP (1) RTRIM(abrmon)
                        FROM dbo.invdbfmonedas
                        WHERE tasmon = 1 AND nulo = 0) AS MonedaBase,
                    (SELECT TOP (1) tasa
                        FROM dbo.gendbftasa_dolar
                        ORDER BY fecha DESC, hora DESC) AS TasaDolar;
                """;

            await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, cancellationToken: cancellationToken);
            return await connection.QuerySingleAsync<GeneralConfiguration>(command);
        });

    public Task<Result<IReadOnlyList<PermissionGrant>>> GetPermissionsAsync(
        string usuario,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(usuario);

        if (!int.TryParse(usuario, out var codigoUsuario))
        {
            return Task.FromResult(
                Result<IReadOnlyList<PermissionGrant>>.Success((IReadOnlyList<PermissionGrant>)Array.Empty<PermissionGrant>()));
        }

        return PlatformAvailabilityGuard.ExecuteAsync(async () =>
        {
            const string sql = """
                SELECT
                    RTRIM(desreg) AS Programa,
                    CAST(perusu AS bit) AS Consultar,
                    CAST(percre AS bit) AS Crear,
                    CAST(permod AS bit) AS Modificar,
                    CAST(percan AS bit) AS Cancelar,
                    CAST(perimp AS bit) AS Imprimir
                FROM dbo.nomdbfpermisos
                WHERE codusu = @CodigoUsuario;
                """;

            await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(
                sql,
                new { CodigoUsuario = codigoUsuario },
                cancellationToken: cancellationToken);
            var permisos = await connection.QueryAsync<PermissionGrant>(command);
            return (IReadOnlyList<PermissionGrant>)permisos.AsList();
        });
    }

    public Task<Result<IReadOnlyList<AuditRecord>>> GetAuditAsync(
        DateTime? desde,
        DateTime? hasta,
        CancellationToken cancellationToken = default) =>
        PlatformAvailabilityGuard.ExecuteAsync(async () =>
        {
            const string sql = """
                SELECT
                    CAST(idusuario AS nvarchar(20)) AS Usuario,
                    RTRIM(evento) AS Operacion,
                    RTRIM(modulo) AS Entidad,
                    fecha AS Fecha,
                    RTRIM(descripcion) AS Resultado
                FROM dbo.gendbfbitacora
                WHERE (@Desde IS NULL OR fecha >= @Desde)
                  AND (@Hasta IS NULL OR fecha <= @Hasta)
                ORDER BY fecha DESC;
                """;

            await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(
                sql,
                new { Desde = desde, Hasta = hasta },
                cancellationToken: cancellationToken);
            var registros = await connection.QueryAsync<AuditRecord>(command);
            return (IReadOnlyList<AuditRecord>)registros.AsList();
        });

    public Task<Result<IReadOnlyList<MessageQueueItem>>> GetMessagesAsync(
        CancellationToken cancellationToken = default) =>
        PlatformAvailabilityGuard.ExecuteAsync(async () =>
        {
            const string sql = """
                SELECT
                    RTRIM(correo) AS Destinatario,
                    RTRIM(asunto) AS Asunto,
                    CASE WHEN estado_envio = 1 THEN 'Enviado' ELSE 'Pendiente' END AS Estado,
                    intentos AS Intentos,
                    RTRIM(error_mensaje) AS Error
                FROM dbo.correo_mensajeria
                ORDER BY fecha_creacion DESC;
                """;

            await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, cancellationToken: cancellationToken);
            var mensajes = await connection.QueryAsync<MessageQueueItem>(command);
            return (IReadOnlyList<MessageQueueItem>)mensajes.AsList();
        });

    public Task<Result<OperationalContext>> ValidateContextAsync(
        OperationalContext contexto,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        if (!int.TryParse(contexto.Sucursal, out var codigoSucursal))
        {
            return Task.FromResult(Result<OperationalContext>.Failure(Error.Validation(
                "Platform.SucursalInvalida",
                "El código de sucursal del contexto operativo debe ser numérico.")));
        }

        if (!int.TryParse(contexto.Terminal, out var codigoTerminal))
        {
            return Task.FromResult(Result<OperationalContext>.Failure(Error.Validation(
                "Platform.TerminalInvalido",
                "El código de terminal del contexto operativo debe ser numérico.")));
        }

        return PlatformAvailabilityGuard.ExecuteResultAsync(async () =>
        {
            await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

            var sucursalExiste = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.invdbfsucursal WHERE codsuc = @CodigoSucursal AND nulo = 0;",
                new { CodigoSucursal = codigoSucursal },
                cancellationToken: cancellationToken));

            if (sucursalExiste == 0)
            {
                return Result<OperationalContext>.Failure(Error.Validation(
                    "Platform.SucursalNotFound",
                    "La sucursal indicada en el contexto operativo no existe."));
            }

            var terminalExiste = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                // Maestro compartido: la copia de duke/duke2 está vacía y rechazaría todo terminal.
                "SELECT COUNT(1) FROM Duke_Comun.dbo.invdbfterminales WHERE numter = @CodigoTerminal;",
                new { CodigoTerminal = codigoTerminal },
                cancellationToken: cancellationToken));

            if (terminalExiste == 0)
            {
                return Result<OperationalContext>.Failure(Error.Validation(
                    "Platform.TerminalNotFound",
                    "El terminal indicado en el contexto operativo no existe."));
            }

            var monedaBase = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
                "SELECT TOP (1) RTRIM(abrmon) FROM dbo.invdbfmonedas WHERE tasmon = 1 AND nulo = 0;",
                cancellationToken: cancellationToken));

            return Result<OperationalContext>.Success(contexto with { Moneda = monedaBase, Validado = true });
        });
    }
}
