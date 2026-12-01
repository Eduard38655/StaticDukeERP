using System.Data.Common;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Users;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Users;

/// <summary>
/// Administración de cuentas sobre dbo.nomdbfautenticacion y dbo.nomdbfautenticacion_auditoria (solo base duke).
/// No existe procedimiento pa_* para estas tablas (verificado en sys.objects): escritura Dapper en transacción
/// con sp_getapplock por cuenta y la auditoría dentro de la misma transacción. No toca nomdbfempleados.
/// </summary>
public sealed class UsuariosSistemaStore(ISqlConnectionFactory connectionFactory) : IUsuariosSistemaStore
{
    // Programa 16 con consultar y modificar; con filas duplicadas cada bandera exige unanimidad (igual que el login).
    private const string AdministradoresCte = """
        WITH administradores AS (
            SELECT codusu FROM dbo.nomdbfpermisos WHERE numreg = 16 GROUP BY codusu
            HAVING MIN(CASE WHEN perusu = 1 THEN 1 ELSE 0 END) = 1 AND MIN(CASE WHEN permod = 1 THEN 1 ELSE 0 END) = 1
        )
        """;

    private const string UsuariosSql = AdministradoresCte + """
        SELECT e.CodEmp AS Codigo, RTRIM(e.nomemp) AS Nombre, NULLIF(RTRIM(e.nomusu), N'') AS UsuarioLegacy,
            CAST(CASE WHEN e.nulo = 0 THEN 1 ELSE 0 END AS bit) AS EmpleadoActivo,
            CAST(CASE WHEN a.codemp IS NULL THEN 0 ELSE 1 END AS bit) AS TieneCuenta,
            RTRIM(a.nomusu_normalizado) AS Usuario,
            CAST(ISNULL(a.esta_bloqueado, 0) AS bit) AS Bloqueado,
            CAST(ISNULL(a.debe_cambiar_clave, 0) AS bit) AS DebeCambiarClave,
            CAST(ISNULL(a.intentos_fallidos, 0) AS int) AS IntentosFallidos,
            a.clave_cambiada_utc AS ClaveCambiadaUtc, a.bloqueado_utc AS BloqueadoUtc,
            a.actualizado_utc AS ActualizadoUtc, a.actualizado_por AS ActualizadoPor,
            acceso.UltimoAccesoUtc,
            CAST(CASE WHEN adm.codusu IS NULL THEN 0 ELSE 1 END AS bit) AS EsAdministrador
        FROM dbo.nomdbfempleados e
        LEFT JOIN dbo.nomdbfautenticacion a ON a.codemp = e.CodEmp
        LEFT JOIN administradores adm ON adm.codusu = e.CodEmp
        OUTER APPLY (
            SELECT MAX(x.fecha_utc) AS UltimoAccesoUtc FROM dbo.nomdbfautenticacion_auditoria x
            WHERE x.codemp = e.CodEmp AND x.evento = 'LoginSuccess'
        ) acceso
        """;

    public async Task<IReadOnlyList<UsuarioSistema>> ListarAsync(FiltroUsuariosSistema filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var sql = UsuariosSql + """

            WHERE (@Search IS NULL OR e.nomemp LIKE N'%' + @Search + N'%' OR e.nomusu LIKE N'%' + @Search + N'%'
                   OR a.nomusu_normalizado LIKE N'%' + @Search + N'%' OR CAST(e.CodEmp AS nvarchar(20)) = @Search)
              AND (@Estado = 0
                   OR (@Estado = 1 AND a.codemp IS NOT NULL)
                   OR (@Estado = 2 AND a.codemp IS NULL AND e.nulo = 0)
                   OR (@Estado = 3 AND a.esta_bloqueado = 1)
                   OR (@Estado = 4 AND a.debe_cambiar_clave = 1))
            ORDER BY CASE WHEN a.codemp IS NULL THEN 1 ELSE 0 END, e.nulo, e.nomemp;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<UsuarioSistema>(new CommandDefinition(sql,
            new { filtro.Search, Estado = (int)filtro.Estado }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<UsuarioSistema?> ObtenerAsync(int codigo, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<UsuarioSistema>(new CommandDefinition(
            UsuariosSql + " WHERE e.CodEmp = @Codigo;", new { Codigo = codigo }, cancellationToken: cancellationToken));
    }

    private const string NombreEnUsoSql = """
        SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.nomdbfautenticacion
                                 WHERE UPPER(RTRIM(nomusu_normalizado)) = @Usuario AND codemp <> @Codigo)
                      OR EXISTS (SELECT 1 FROM dbo.nomdbfempleados
                                 WHERE UPPER(RTRIM(nomusu)) = @Usuario AND CodEmp <> @Codigo)
               THEN 1 ELSE 0 END;
        """;

    public async Task<bool> NombreEnUsoAsync(string usuario, int codigoExcluido, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(NombreEnUsoSql,
            new { Usuario = usuario, Codigo = codigoExcluido }, cancellationToken: cancellationToken)) == 1;
    }

    public Task<ResultadoCuenta> CrearAsync(int codigo, string usuario, string hash, int actor, string? direccion,
        CancellationToken cancellationToken = default) =>
        // Un único recurso para todas las altas: serializa la verificación de nombre libre con el INSERT
        // (el índice único UX_nomdbfautenticacion_nomusu es la última defensa).
        EnTransaccionAsync("DukeERP:nomdbfautenticacion:altas", async (connection, transaction) =>
        {
            var existe = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM dbo.nomdbfautenticacion WITH (UPDLOCK, HOLDLOCK) WHERE codemp = @Codigo;",
                new { Codigo = codigo }, transaction, cancellationToken: cancellationToken));
            if (existe > 0) return ResultadoCuenta.YaExiste;
            if (await connection.ExecuteScalarAsync<int>(new CommandDefinition(NombreEnUsoSql,
                    new { Usuario = usuario, Codigo = codigo }, transaction, cancellationToken: cancellationToken)) == 1)
                return ResultadoCuenta.UsuarioDuplicado;
            await connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.nomdbfautenticacion (codemp, nomusu_normalizado, password_hash, intentos_fallidos,
                    esta_bloqueado, debe_cambiar_clave, version_seguridad, clave_cambiada_utc, bloqueado_utc,
                    actualizado_por, actualizado_utc)
                VALUES (@Codigo, @Usuario, @Hash, 0, 0, 1, NEWID(), SYSUTCDATETIME(), NULL, @Actor, SYSUTCDATETIME());
                """, new { Codigo = codigo, Usuario = usuario, Hash = hash, Actor = actor }, transaction,
                cancellationToken: cancellationToken));
            await AuditarAsync(connection, transaction, codigo, actor, EventosAutenticacion.CuentaCreada, direccion, cancellationToken);
            return ResultadoCuenta.Correcto;
        }, cancellationToken);

    public Task<ResultadoCuenta> RestablecerClaveAsync(int codigo, string hash, int actor, string? direccion,
        CancellationToken cancellationToken = default) =>
        ActualizarAsync(codigo, """
            UPDATE dbo.nomdbfautenticacion SET password_hash = @Hash, debe_cambiar_clave = 1, intentos_fallidos = 0,
                version_seguridad = NEWID(), clave_cambiada_utc = SYSUTCDATETIME(),
                actualizado_por = @Actor, actualizado_utc = SYSUTCDATETIME()
            WHERE codemp = @Codigo;
            """, new { Codigo = codigo, Hash = hash, Actor = actor }, actor, EventosAutenticacion.ClaveRestablecida,
            direccion, cancellationToken);

    public Task<ResultadoCuenta> CambiarBloqueoAsync(int codigo, bool bloquear, int actor, string? direccion,
        CancellationToken cancellationToken = default) =>
        bloquear
            ? ActualizarAsync(codigo, """
                UPDATE dbo.nomdbfautenticacion SET esta_bloqueado = 1,
                    bloqueado_utc = CASE WHEN esta_bloqueado = 1 THEN bloqueado_utc ELSE SYSUTCDATETIME() END,
                    version_seguridad = NEWID(), actualizado_por = @Actor, actualizado_utc = SYSUTCDATETIME()
                WHERE codemp = @Codigo;
                """, new { Codigo = codigo, Actor = actor }, actor, EventosAutenticacion.CuentaBloqueada, direccion,
                cancellationToken)
            : ActualizarAsync(codigo, """
                UPDATE dbo.nomdbfautenticacion SET esta_bloqueado = 0, bloqueado_utc = NULL, intentos_fallidos = 0,
                    actualizado_por = @Actor, actualizado_utc = SYSUTCDATETIME()
                WHERE codemp = @Codigo;
                """, new { Codigo = codigo, Actor = actor }, actor, EventosAutenticacion.CuentaDesbloqueada, direccion,
                cancellationToken);

    public Task<ResultadoCuenta> RevocarSesionesAsync(int codigo, int actor, string? direccion,
        CancellationToken cancellationToken = default) =>
        ActualizarAsync(codigo, """
            UPDATE dbo.nomdbfautenticacion SET version_seguridad = NEWID(), actualizado_por = @Actor,
                actualizado_utc = SYSUTCDATETIME()
            WHERE codemp = @Codigo;
            """, new { Codigo = codigo, Actor = actor }, actor, EventosAutenticacion.SesionesRevocadas, direccion,
            cancellationToken);

    public async Task<PagedResult<EventoAutenticacion>> ListarAuditoriaAsync(FiltroAuditoriaAutenticacion filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        const string condiciones = """
            WHERE (@Codigo IS NULL OR x.codemp = @Codigo OR x.actor_codemp = @Codigo)
              AND (@Evento IS NULL OR x.evento = @Evento)
              AND (@Desde IS NULL OR x.fecha_utc >= @Desde)
              AND (@Hasta IS NULL OR x.fecha_utc < @Hasta)
            """;
        var sql = $"""
            SELECT x.id AS Id, x.codemp AS Codigo, RTRIM(e.nomemp) AS Nombre, x.actor_codemp AS Actor,
                RTRIM(ae.nomemp) AS ActorNombre, RTRIM(x.evento) AS Evento, x.direccion_ip AS DireccionIp,
                x.fecha_utc AS FechaUtc
            FROM dbo.nomdbfautenticacion_auditoria x
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = x.codemp
            LEFT JOIN dbo.nomdbfempleados ae ON ae.CodEmp = x.actor_codemp
            {condiciones}
            ORDER BY x.fecha_utc DESC, x.id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(*) FROM dbo.nomdbfautenticacion_auditoria x
            {condiciones};
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            filtro.Codigo,
            filtro.Evento,
            Desde = filtro.DesdeUtc,
            Hasta = filtro.HastaUtc,
            Offset = (filtro.Page - 1) * filtro.PageSize,
            filtro.PageSize
        }, cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<EventoAutenticacion>()).AsList();
        var total = await multi.ReadSingleAsync<int>();
        return new PagedResult<EventoAutenticacion>(items, filtro.Page, filtro.PageSize, total,
            total == 0 ? 0 : (int)Math.Ceiling(total / (double)filtro.PageSize));
    }

    private Task<ResultadoCuenta> ActualizarAsync(int codigo, string sql, object parametros, int actor, string evento,
        string? direccion, CancellationToken cancellationToken) =>
        EnTransaccionAsync("DukeERP:nomdbfautenticacion:" + codigo.ToString(System.Globalization.CultureInfo.InvariantCulture),
            async (connection, transaction) =>
            {
                var filas = await connection.ExecuteAsync(new CommandDefinition(sql, parametros, transaction,
                    cancellationToken: cancellationToken));
                if (filas != 1) return ResultadoCuenta.NoExiste;
                await AuditarAsync(connection, transaction, codigo, actor, evento, direccion, cancellationToken);
                return ResultadoCuenta.Correcto;
            }, cancellationToken);

    private async Task<ResultadoCuenta> EnTransaccionAsync(string recurso,
        Func<DbConnection, DbTransaction, Task<ResultadoCuenta>> accion, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await SqlApplicationLock.AcquireAsync(connection, transaction, recurso, cancellationToken);
        var resultado = await accion(connection, transaction);
        if (resultado == ResultadoCuenta.Correcto) await transaction.CommitAsync(cancellationToken);
        else await transaction.RollbackAsync(cancellationToken);
        return resultado;
    }

    private static Task<int> AuditarAsync(DbConnection connection, DbTransaction transaction, int codigo, int actor,
        string evento, string? direccion, CancellationToken cancellationToken) =>
        connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.nomdbfautenticacion_auditoria (codemp, actor_codemp, evento, direccion_ip)
            VALUES (@Codigo, @Actor, @Evento, @Direccion);
            """, new
            {
                Codigo = codigo,
                Actor = actor,
                Evento = evento,
                Direccion = direccion is { Length: > 45 } ? direccion[..45] : direccion
            }, transaction, cancellationToken: cancellationToken));
}
