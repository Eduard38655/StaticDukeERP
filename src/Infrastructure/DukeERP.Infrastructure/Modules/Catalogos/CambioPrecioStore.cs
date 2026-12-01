using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Catalogos;

/// <summary>
/// Programa 704 (CAMBIO DE PRECIO). No existe procedimiento pa_* de precios: escritura Dapper en
/// transacción. Cada producto tiene una sola fila de unidad (su unidad base) y sus precios coinciden con
/// InvdbfProductos (3678/3678 en Duke_Comun); ambos se actualizan juntos para conservar esa igualdad.
/// </summary>
public sealed class CambioPrecioStore(ISqlConnectionFactory connectionFactory) : ICambioPrecioStore
{
    private const string Base = """
        FROM Duke_Comun.dbo.InvdbfProductos AS p
        LEFT JOIN Duke_Comun.dbo.invdbfdepartamentos AS d ON d.coddep = p.coddep
        LEFT JOIN Duke_Comun.dbo.invdbfmarcas AS m ON m.codmar = p.codmar
        WHERE p.nulo = 0
          AND (@Departamento IS NULL OR p.coddep = @Departamento)
          AND (@Marca IS NULL OR p.codmar = @Marca)
          AND (@Search IS NULL OR p.despro LIKE N'%' + @Search + N'%' OR p.refpro LIKE @Search + N'%'
               OR CAST(p.codpro AS nvarchar(20)) = @Search)
          AND (@SinProductos = 1 OR p.codpro IN @Productos)
        """;

    private const string Columnas = """
        p.codpro AS Codigo, RTRIM(p.despro) AS Descripcion, NULLIF(RTRIM(p.refpro), N'') AS Referencia,
        p.coddep AS Departamento, RTRIM(d.desdep) AS DepartamentoDescripcion, p.codmar AS Marca,
        RTRIM(m.desmar) AS MarcaDescripcion, p.cospro AS Costo, p.precon AS PrecioContado,
        p.precre AS PrecioCredito, p.preesp AS PrecioEspecial
        """;

    public async Task<PagedResult<ProductoPrecio>> ListarAsync(FiltroPrecios filtro, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var sql = $"""
            SELECT {Columnas} {Base}
            ORDER BY p.despro, p.codpro OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            SELECT COUNT(1) {Base};
            """;
        var parametros = Parametros(filtro);
        parametros.Add("Offset", (page - 1) * pageSize);
        parametros.Add("PageSize", pageSize);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(sql, parametros, cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<ProductoPrecio>()).AsList();
        var total = await multi.ReadSingleAsync<int>();
        return new(items, page, pageSize, total, total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize));
    }

    public async Task<IReadOnlyList<ProductoPrecio>> SeleccionarAsync(FiltroPrecios filtro, int maximo,
        CancellationToken cancellationToken = default)
    {
        var parametros = Parametros(filtro);
        parametros.Add("Maximo", maximo + 1);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ProductoPrecio>(new CommandDefinition(
            $"SELECT TOP (@Maximo) {Columnas} {Base} ORDER BY p.codpro;", parametros,
            cancellationToken: cancellationToken))).AsList();
    }

    public async Task<Result<int>> AplicarAsync(IReadOnlyList<NuevoPrecio> cambios, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cambios);
        const string productoSql = """
            UPDATE Duke_Comun.dbo.InvdbfProductos
            SET precon = @Contado, precre = @Credito, preesp = @Especial
            WHERE codpro = @Codigo AND nulo = 0
              AND precon = @ContadoAnterior AND precre = @CreditoAnterior AND preesp = @EspecialAnterior;
            """;
        const string unidadSql = """
            UPDATE pu
            SET precon = @Contado, precre = @Credito, preesp = @Especial
            FROM Duke_Comun.dbo.invdbfproductosunidad AS pu
            INNER JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = pu.codpro AND p.coduni = pu.coduni
            WHERE pu.codpro = @Codigo;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, "DukeERP:invdbfproductos:precios", cancellationToken);
            foreach (var cambio in cambios)
            {
                var parametros = new
                {
                    cambio.Codigo,
                    Contado = cambio.Nuevo.PrecioContado,
                    Credito = cambio.Nuevo.PrecioCredito,
                    Especial = cambio.Nuevo.PrecioEspecial,
                    ContadoAnterior = cambio.Anterior.PrecioContado,
                    CreditoAnterior = cambio.Anterior.PrecioCredito,
                    EspecialAnterior = cambio.Anterior.PrecioEspecial
                };
                var filas = await connection.ExecuteAsync(new CommandDefinition(productoSql, parametros, transaction,
                    cancellationToken: cancellationToken));
                if (filas != 1)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return Result<int>.Failure(CambioPrecioErrors.Concurrencia);
                }
                await connection.ExecuteAsync(new CommandDefinition(unidadSql, parametros, transaction,
                    cancellationToken: cancellationToken));
            }
            await transaction.CommitAsync(cancellationToken);
            return Result<int>.Success(cambios.Count);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<IReadOnlyList<OpcionReferencia>> ListarDepartamentosAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<OpcionReferencia>(new CommandDefinition("""
            SELECT CAST(coddep AS nvarchar(20)) AS Valor, RTRIM(desdep) AS Texto
            FROM Duke_Comun.dbo.invdbfdepartamentos WHERE nulo = 0 ORDER BY desdep;
            """, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<OpcionReferencia>> ListarMarcasAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<OpcionReferencia>(new CommandDefinition("""
            SELECT CAST(codmar AS nvarchar(20)) AS Valor, RTRIM(desmar) AS Texto
            FROM Duke_Comun.dbo.invdbfmarcas WHERE nulo = 0 ORDER BY desmar;
            """, cancellationToken: cancellationToken))).AsList();
    }

    private static DynamicParameters Parametros(FiltroPrecios filtro)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var productos = filtro.Productos is { Count: > 0 } lista ? lista.ToArray() : [0];
        var parametros = new DynamicParameters();
        parametros.Add("Departamento", filtro.Departamento);
        parametros.Add("Marca", filtro.Marca);
        parametros.Add("Search", filtro.Search);
        parametros.Add("SinProductos", filtro.Productos is { Count: > 0 } ? 0 : 1);
        parametros.Add("Productos", productos);
        return parametros;
    }
}
