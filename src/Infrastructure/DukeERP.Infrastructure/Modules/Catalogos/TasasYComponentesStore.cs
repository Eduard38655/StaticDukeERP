using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Catalogos;

/// <summary>Programa 707 (invmanitbis) → dbo.invdbfitbis (duke). Sin columna nulo ni procedimiento.</summary>
public sealed class TasaItbisStore(ISqlConnectionFactory connectionFactory) : ITasaItbisStore
{
    private const string SelectSql = """
        SELECT numero AS Numero, desde AS Desde, hasta AS Hasta, tasa1 AS Tasa1, tasa2 AS Tasa2
        FROM dbo.invdbfitbis
        """;

    public async Task<IReadOnlyList<TasaItbisPeriodo>> ListarAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<TasaItbisPeriodo>(new CommandDefinition(SelectSql + " ORDER BY desde DESC, numero DESC;",
            cancellationToken: cancellationToken))).AsList();
    }

    public async Task<Result<TasaItbisPeriodo>> GuardarAsync(int? numero, TasaItbisEntrada entrada,
        Func<IReadOnlyList<TasaItbisPeriodo>, Error?> validar, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        ArgumentNullException.ThrowIfNull(validar);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, "DukeERP:invdbfitbis:write", cancellationToken);
            var existentes = (await connection.QueryAsync<TasaItbisPeriodo>(new CommandDefinition(
                SelectSql + " WITH (UPDLOCK, HOLDLOCK);", transaction: transaction, cancellationToken: cancellationToken))).AsList();
            var error = validar(existentes);
            if (error is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<TasaItbisPeriodo>.Failure(error);
            }
            var parametros = new { Numero = numero, entrada.Desde, entrada.Hasta, entrada.Tasa1, entrada.Tasa2 };
            var guardado = await connection.ExecuteScalarAsync<int>(new CommandDefinition(numero is null
                ? """
                  DECLARE @Nuevo int = (SELECT ISNULL(MAX(numero), 0) + 1 FROM dbo.invdbfitbis);
                  INSERT INTO dbo.invdbfitbis (numero, desde, hasta, tasa1, tasa2) VALUES (@Nuevo, @Desde, @Hasta, @Tasa1, @Tasa2);
                  SELECT @Nuevo;
                  """
                : """
                  UPDATE dbo.invdbfitbis SET desde = @Desde, hasta = @Hasta, tasa1 = @Tasa1, tasa2 = @Tasa2 WHERE numero = @Numero;
                  SELECT @Numero;
                  """, parametros, transaction, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            return Result<TasaItbisPeriodo>.Success(new(guardado, entrada.Desde, entrada.Hasta, entrada.Tasa1, entrada.Tasa2));
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}

/// <summary>Programa 6 (invmancomponentes) → dbo.invdbfcomponentes (duke; no existe copia en Duke_Comun).</summary>
public sealed class ComponenteStore(ISqlConnectionFactory connectionFactory) : IComponenteStore
{
    private const string Bloqueo = "DukeERP:invdbfcomponentes:write";

    public async Task<IReadOnlyList<ComponenteProducto>> ListarAsync(int producto, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT c.codpro AS Producto, c.codcom AS Componente, RTRIM(p.despro) AS Descripcion,
                NULLIF(RTRIM(p.refpro), N'') AS Referencia, c.cancom AS Cantidad
            FROM dbo.invdbfcomponentes AS c
            LEFT JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = c.codcom
            WHERE c.codpro = @Producto
            ORDER BY p.despro, c.codcom;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ComponenteProducto>(new CommandDefinition(sql, new { Producto = producto },
            cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<OpcionReferencia>> BuscarProductosAsync(string? search, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT TOP (50) CAST(codpro AS nvarchar(20)) AS Valor,
                CAST(codpro AS nvarchar(20)) + N' · ' + RTRIM(despro) AS Texto
            FROM Duke_Comun.dbo.InvdbfProductos
            WHERE nulo = 0
              AND (@Search IS NULL OR despro LIKE N'%' + @Search + N'%' OR refpro LIKE @Search + N'%'
                   OR CAST(codpro AS nvarchar(20)) = @Search)
            ORDER BY despro, codpro;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<OpcionReferencia>(new CommandDefinition(sql, new { Search = search },
            cancellationToken: cancellationToken))).AsList();
    }

    public async Task<Result<ComponenteProducto>> GuardarAsync(int producto, int componente, decimal cantidad, bool crear,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, Bloqueo, cancellationToken);
            var parametros = new { Producto = producto, Componente = componente, Cantidad = cantidad };
            var estado = await connection.QuerySingleAsync<EstadoComponente>(new CommandDefinition("""
                SELECT
                    CAST(CASE WHEN EXISTS (SELECT 1 FROM Duke_Comun.dbo.InvdbfProductos WHERE codpro = @Producto AND nulo = 0) THEN 1 ELSE 0 END AS bit) AS ProductoValido,
                    CAST(CASE WHEN EXISTS (SELECT 1 FROM Duke_Comun.dbo.InvdbfProductos WHERE codpro = @Componente AND nulo = 0) THEN 1 ELSE 0 END AS bit) AS ComponenteValido,
                    CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.invdbfcomponentes WHERE codpro = @Producto AND codcom = @Componente) THEN 1 ELSE 0 END AS bit) AS Existe,
                    CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.invdbfcomponentes WHERE codpro = @Componente AND codcom = @Producto) THEN 1 ELSE 0 END AS bit) AS Ciclo;
                """, parametros, transaction, cancellationToken: cancellationToken));
            var error = !estado.ProductoValido ? ComponenteErrors.ProductoInvalido(producto)
                : !estado.ComponenteValido && crear ? ComponenteErrors.ProductoInvalido(componente)
                : crear && estado.Existe ? ComponenteErrors.Duplicado
                : !crear && !estado.Existe ? ComponenteErrors.NoEncontrado
                : crear && estado.Ciclo ? ComponenteErrors.Ciclo
                : null;
            if (error is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<ComponenteProducto>.Failure(error);
            }
            await connection.ExecuteAsync(new CommandDefinition(crear
                ? "INSERT INTO dbo.invdbfcomponentes (codpro, codcom, cancom) VALUES (@Producto, @Componente, @Cantidad);"
                : "UPDATE dbo.invdbfcomponentes SET cancom = @Cantidad WHERE codpro = @Producto AND codcom = @Componente;",
                parametros, transaction, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            return Result<ComponenteProducto>.Success(new(producto, componente, null, null, cantidad));
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result> EliminarAsync(int producto, int componente, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, Bloqueo, cancellationToken);
            var filas = await connection.ExecuteAsync(new CommandDefinition(
                "DELETE FROM dbo.invdbfcomponentes WHERE codpro = @Producto AND codcom = @Componente;",
                new { Producto = producto, Componente = componente }, transaction, cancellationToken: cancellationToken));
            if (filas == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result.Failure(ComponenteErrors.NoEncontrado);
            }
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private sealed record EstadoComponente(bool ProductoValido, bool ComponenteValido, bool Existe, bool Ciclo);
}
