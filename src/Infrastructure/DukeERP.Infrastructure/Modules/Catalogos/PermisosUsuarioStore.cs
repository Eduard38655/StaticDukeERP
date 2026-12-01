using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Catalogos;

public sealed class PermisosUsuarioStore(ISqlConnectionFactory connectionFactory) : IPermisosUsuarioStore
{
    // Usuarios: empleados con usuario legacy (nomusu), cuenta web o permisos ya asignados.
    private const string UsuariosSql = """
        SELECT e.CodEmp AS Codigo, RTRIM(e.nomemp) AS Nombre,
            NULLIF(RTRIM(COALESCE(a.nomusu_normalizado, e.nomusu)), N'') AS Usuario,
            CAST(CASE WHEN e.nulo = 0 THEN 1 ELSE 0 END AS bit) AS Activo
        FROM dbo.nomdbfempleados e
        LEFT JOIN dbo.nomdbfautenticacion a ON a.codemp = e.CodEmp
        WHERE (LEN(RTRIM(ISNULL(e.nomusu, N''))) > 0 OR a.codemp IS NOT NULL
               OR EXISTS (SELECT 1 FROM dbo.nomdbfpermisos p WHERE p.codusu = e.CodEmp))
        """;

    public async Task<IReadOnlyList<UsuarioPermisos>> ListarUsuariosAsync(string? search,
        CancellationToken cancellationToken = default)
    {
        var sql = UsuariosSql + """

              AND (@Search IS NULL OR e.nomemp LIKE N'%' + @Search + N'%' OR e.nomusu LIKE N'%' + @Search + N'%'
                   OR CAST(e.CodEmp AS nvarchar(20)) = @Search)
            ORDER BY e.nulo, e.nomemp;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<UsuarioPermisos>(new CommandDefinition(sql, new { Search = search },
            cancellationToken: cancellationToken))).AsList();
    }

    public async Task<UsuarioPermisos?> ObtenerUsuarioAsync(int codigo, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<UsuarioPermisos>(new CommandDefinition(
            UsuariosSql + " AND e.CodEmp = @Codigo;", new { Codigo = codigo }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<ProgramaLegacy>> ListarProgramasAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT numreg AS Codigo, RTRIM(desreg) AS Descripcion, RTRIM(nommen) AS Menu, tipreg AS Tipo,
                modreg AS Modulo, ordreg AS Orden
            FROM dbo.invdbfprogramas
            ORDER BY modreg, tipreg, ordreg, numreg;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ProgramaLegacy>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<PermisoRegistro>> ListarPermisosAsync(int usuario, CancellationToken cancellationToken = default)
    {
        // Mismo criterio de bandera que AuthenticationRepository.GetPermissionsAsync (valor 1 = concedido).
        const string sql = """
            SELECT numreg AS Codigo, RTRIM(desreg) AS Descripcion,
                CAST(CASE WHEN perusu = 1 THEN 1 ELSE 0 END AS bit) AS Consultar,
                CAST(CASE WHEN percre = 1 THEN 1 ELSE 0 END AS bit) AS Crear,
                CAST(CASE WHEN permod = 1 THEN 1 ELSE 0 END AS bit) AS Modificar,
                CAST(CASE WHEN percan = 1 THEN 1 ELSE 0 END AS bit) AS Cancelar,
                CAST(CASE WHEN perimp = 1 THEN 1 ELSE 0 END AS bit) AS Imprimir,
                percod AS Percod
            FROM dbo.nomdbfpermisos
            WHERE codusu = @Usuario;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<PermisoRegistro>(new CommandDefinition(sql, new { Usuario = usuario },
            cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<OtroPermisoRegistro>> ListarOtrosPermisosAsync(int usuario,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT numero AS Numero, RTRIM(descri) AS Descripcion, CASE WHEN valor = 1 THEN 1 ELSE 0 END AS Valor
            FROM dbo.nomdbfpermisos2
            WHERE codemp = @Usuario
            ORDER BY numero;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<OtroPermisoRegistro>(new CommandDefinition(sql, new { Usuario = usuario },
            cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<OtroPermisoRegistro>> ListarCatalogoOtrosPermisosAsync(
        CancellationToken cancellationToken = default)
    {
        // Algunas descripciones existen con acentos dañados; se toma la variante más frecuente por número.
        const string sql = """
            WITH variantes AS (
                SELECT numero, RTRIM(descri) AS descri, COUNT(*) AS veces,
                    ROW_NUMBER() OVER (PARTITION BY numero ORDER BY COUNT(*) DESC, RTRIM(descri)) AS orden
                FROM dbo.nomdbfpermisos2
                GROUP BY numero, RTRIM(descri)
            )
            SELECT numero AS Numero, descri AS Descripcion, 0 AS Valor
            FROM variantes WHERE orden = 1
            ORDER BY numero;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<OtroPermisoRegistro>(new CommandDefinition(sql,
            cancellationToken: cancellationToken))).AsList();
    }

    /// <summary>
    /// dbo.pa_gen_permisos_usuarios borra e inserta todos los permisos del usuario en su propia transacción.
    /// Se serializa por usuario con un bloqueo de sesión.
    /// </summary>
    public async Task<Result> GuardarAsync(int usuario, XElement detalle, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(detalle);
        var bloqueo = "DukeERP:nomdbfpermisos:" + usuario.ToString(CultureInfo.InvariantCulture);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await SqlApplicationLock.AcquireSessionAsync(connection, bloqueo, cancellationToken);
        try
        {
            var (exito, mensaje) = await LegacyProcedimiento.EjecutarXmlAsync(connection, "dbo.pa_gen_permisos_usuarios",
                detalle, null, cancellationToken);
            return exito ? Result.Success() : Result.Failure(PermisosErrors.ProcedimientoFallo(mensaje!));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, bloqueo, CancellationToken.None);
        }
    }
}
