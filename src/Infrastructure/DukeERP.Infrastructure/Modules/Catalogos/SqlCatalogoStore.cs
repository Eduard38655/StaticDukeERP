using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Catalogos;

/// <summary>
/// Mantenimiento genérico de catálogos (código, descripción, nulo + campos) sin procedimiento propio:
/// escritura Dapper en transacción con sp_getapplock, código = MAX + 1, anulación con nulo = 1.
/// </summary>
public sealed class SqlCatalogoStore(ISqlConnectionFactory connectionFactory) : ICatalogoStore
{
    private const string PrefijoCampo = "c_";

    public async Task<PagedResult<CatalogoItem>> ListarAsync(CatalogoDefinicion definicion, CatalogoFiltro filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var mapeo = CatalogoMapeos.Obtener(definicion);
        var where = $"""
            WHERE (@IncluirAnulados = 1 OR {mapeo.ColumnaNulo} = 0)
              AND (@Search IS NULL OR {mapeo.ColumnaDescripcion} LIKE N'%' + @Search + N'%'
                   OR CAST({mapeo.ColumnaCodigo} AS nvarchar(20)) = @Search)
            """;
        var sql = $"""
            {Select(definicion, mapeo)}
            FROM {mapeo.Tabla}
            {where}
            ORDER BY {mapeo.ColumnaDescripcion}, {mapeo.ColumnaCodigo}
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(1) FROM {mapeo.Tabla}
            {where};
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            filtro.Search,
            IncluirAnulados = filtro.IncluirAnulados ? 1 : 0,
            Offset = (filtro.Page - 1) * filtro.PageSize,
            filtro.PageSize
        }, cancellationToken: cancellationToken));
        var rows = (await multi.ReadAsync()).Cast<IDictionary<string, object?>>().Select(row => Mapear(definicion, row)).ToArray();
        var total = await multi.ReadSingleAsync<int>();
        return new(rows, filtro.Page, filtro.PageSize, total, total == 0 ? 0 : (int)Math.Ceiling(total / (double)filtro.PageSize));
    }

    public async Task<Result<CatalogoItem>> CrearAsync(CatalogoDefinicion definicion, CatalogoValores valores,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(valores);
        var mapeo = CatalogoMapeos.Obtener(definicion);
        return await EnTransaccionAsync(mapeo, async (connection, transaction) =>
        {
            var error = await ValidarAsync(connection, transaction, definicion, mapeo, null, valores, cancellationToken);
            if (error is not null) return Result<CatalogoItem>.Failure(error);
            var columnas = definicion.Campos.Select(campo => mapeo.Columnas[campo.Nombre]).ToArray();
            var sql = $"""
                DECLARE @Codigo int;
                SELECT @Codigo = ISNULL(MAX({mapeo.ColumnaCodigo}), 0) + 1 FROM {mapeo.Tabla} WITH (UPDLOCK, HOLDLOCK);
                INSERT INTO {mapeo.Tabla} ({mapeo.ColumnaCodigo}, {mapeo.ColumnaDescripcion}, {mapeo.ColumnaNulo}{string.Concat(columnas.Select(c => ", " + c))})
                VALUES (@Codigo, @Descripcion, 0{string.Concat(definicion.Campos.Select(campo => ", @" + PrefijoCampo + campo.Nombre))});
                SELECT @Codigo;
                """;
            var codigo = await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql,
                Parametros(definicion, valores, null), transaction, cancellationToken: cancellationToken));
            return Result<CatalogoItem>.Success(new(codigo, valores.Descripcion, 0, valores.Campos));
        }, cancellationToken);
    }

    public async Task<Result<CatalogoItem>> ActualizarAsync(CatalogoDefinicion definicion, int codigo,
        CatalogoValores valores, int nulo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(valores);
        var mapeo = CatalogoMapeos.Obtener(definicion);
        return await EnTransaccionAsync(mapeo, async (connection, transaction) =>
        {
            var actual = await connection.QuerySingleOrDefaultAsync(new CommandDefinition(
                $"{Select(definicion, mapeo)} FROM {mapeo.Tabla} WITH (UPDLOCK) WHERE {mapeo.ColumnaCodigo} = @Codigo;",
                new { Codigo = codigo }, transaction, cancellationToken: cancellationToken));
            if (actual is null) return Result<CatalogoItem>.Failure(CatalogoErrors.NoEncontrado(codigo));
            var existente = Mapear(definicion, (IDictionary<string, object?>)actual);

            var error = await ValidarAsync(connection, transaction, definicion, mapeo, codigo, valores, cancellationToken);
            if (error is not null) return Result<CatalogoItem>.Failure(error);

            var bloqueado = definicion.Campos.FirstOrDefault(campo => campo.BloqueadoConMovimientos &&
                !Equals(Normalizar(existente.Campos[campo.Nombre]), Normalizar(valores.Campos[campo.Nombre])));
            if (bloqueado is not null && mapeo.ConsultaMovimientos is not null &&
                await connection.ExecuteScalarAsync<int>(new CommandDefinition(mapeo.ConsultaMovimientos,
                    new { Codigo = codigo }, transaction, cancellationToken: cancellationToken)) > 0)
            {
                return Result<CatalogoItem>.Failure(CatalogoErrors.BloqueadoConMovimientos(bloqueado.Etiqueta));
            }

            var sql = $"""
                UPDATE {mapeo.Tabla}
                SET {mapeo.ColumnaDescripcion} = @Descripcion, {mapeo.ColumnaNulo} = @Nulo{string.Concat(definicion.Campos.Select(campo =>
                    $", {mapeo.Columnas[campo.Nombre]} = @{PrefijoCampo}{campo.Nombre}"))}
                WHERE {mapeo.ColumnaCodigo} = @Codigo;
                """;
            var parametros = Parametros(definicion, valores, codigo);
            parametros.Add("Nulo", nulo);
            await connection.ExecuteAsync(new CommandDefinition(sql, parametros, transaction, cancellationToken: cancellationToken));
            return Result<CatalogoItem>.Success(new(codigo, valores.Descripcion, nulo, valores.Campos));
        }, cancellationToken);
    }

    public async Task<Result> AnularAsync(CatalogoDefinicion definicion, int codigo, CancellationToken cancellationToken = default)
    {
        var mapeo = CatalogoMapeos.Obtener(definicion);
        var resultado = await EnTransaccionAsync(mapeo, async (connection, transaction) =>
        {
            var estado = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
                $"SELECT TOP (1) {mapeo.ColumnaNulo} FROM {mapeo.Tabla} WITH (UPDLOCK) WHERE {mapeo.ColumnaCodigo} = @Codigo;",
                new { Codigo = codigo }, transaction, cancellationToken: cancellationToken));
            if (estado is null) return Result<bool>.Failure(CatalogoErrors.NoEncontrado(codigo));
            if (estado != 0) return Result<bool>.Failure(CatalogoErrors.YaAnulado(codigo));
            await connection.ExecuteAsync(new CommandDefinition(
                $"UPDATE {mapeo.Tabla} SET {mapeo.ColumnaNulo} = 1 WHERE {mapeo.ColumnaCodigo} = @Codigo AND {mapeo.ColumnaNulo} = 0;",
                new { Codigo = codigo }, transaction, cancellationToken: cancellationToken));
            return Result<bool>.Success(true);
        }, cancellationToken);
        return resultado.IsFailure ? Result.Failure(resultado.Error) : Result.Success();
    }

    public async Task<IReadOnlyList<OpcionReferencia>> ListarReferenciaAsync(string referencia, string? search,
        CancellationToken cancellationToken = default)
    {
        if (!CatalogoMapeos.ListadosReferencia.TryGetValue(referencia, out var sql)) return [];
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<OpcionReferencia>(new CommandDefinition(sql, new { Search = search },
            cancellationToken: cancellationToken))).AsList();
    }

    private async Task<Result<T>> EnTransaccionAsync<T>(MapeoCatalogoSql mapeo,
        Func<DbConnection, DbTransaction, Task<Result<T>>> accion, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, $"DukeERP:{mapeo.Tabla}:write", cancellationToken);
            var resultado = await accion(connection, transaction);
            if (resultado.IsFailure)
            {
                await transaction.RollbackAsync(cancellationToken);
                return resultado;
            }
            await transaction.CommitAsync(cancellationToken);
            return resultado;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static async Task<Domain.Common.Errors.Error?> ValidarAsync(DbConnection connection, DbTransaction transaction,
        CatalogoDefinicion definicion, MapeoCatalogoSql mapeo, int? codigo, CatalogoValores valores,
        CancellationToken cancellationToken)
    {
        var duplicado = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"""
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM {mapeo.Tabla}
                WHERE (@Codigo IS NULL OR {mapeo.ColumnaCodigo} <> @Codigo)
                  AND UPPER(LTRIM(RTRIM({mapeo.ColumnaDescripcion}))) = UPPER(@Descripcion))
            THEN 1 ELSE 0 END;
            """, new { Codigo = codigo, valores.Descripcion }, transaction, cancellationToken: cancellationToken));
        if (duplicado > 0) return CatalogoErrors.DescripcionDuplicada;

        foreach (var campo in definicion.Campos.Where(item => item.Referencia is not null))
        {
            var valor = valores.Campos[campo.Nombre];
            if (valor is null or 0 or 0m || valor is string { Length: 0 }) continue;
            var existe = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                CatalogoMapeos.Referencias[campo.Referencia!], new { Valor = valor }, transaction,
                cancellationToken: cancellationToken));
            if (existe == 0) return CatalogoErrors.ReferenciaInexistente(campo.Etiqueta);
        }
        return null;
    }

    private static string Select(CatalogoDefinicion definicion, MapeoCatalogoSql mapeo) =>
        $"SELECT {mapeo.ColumnaCodigo} AS Codigo, RTRIM({mapeo.ColumnaDescripcion}) AS Descripcion, {mapeo.ColumnaNulo} AS Nulo" +
        string.Concat(definicion.Campos.Select(campo => $", {mapeo.Columnas[campo.Nombre]} AS [{PrefijoCampo}{campo.Nombre}]"));

    private static DynamicParameters Parametros(CatalogoDefinicion definicion, CatalogoValores valores, int? codigo)
    {
        var parametros = new DynamicParameters();
        parametros.Add("Descripcion", valores.Descripcion);
        if (codigo is not null) parametros.Add("Codigo", codigo);
        foreach (var campo in definicion.Campos)
        {
            parametros.Add(PrefijoCampo + campo.Nombre, valores.Campos[campo.Nombre]);
        }
        return parametros;
    }

    public static CatalogoItem Mapear(CatalogoDefinicion definicion, IDictionary<string, object?> row)
    {
        ArgumentNullException.ThrowIfNull(definicion);
        ArgumentNullException.ThrowIfNull(row);
        var campos = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var campo in definicion.Campos)
        {
            var valor = row[PrefijoCampo + campo.Nombre];
            campos[campo.Nombre] = valor is null or DBNull ? null : campo.Tipo switch
            {
                TipoCampoCatalogo.Texto => Convert.ToString(valor, CultureInfo.InvariantCulture)?.TrimEnd(),
                TipoCampoCatalogo.Entero => Convert.ToInt32(valor, CultureInfo.InvariantCulture),
                _ => Convert.ToDecimal(valor, CultureInfo.InvariantCulture)
            };
        }
        return new(Convert.ToInt32(row["Codigo"], CultureInfo.InvariantCulture),
            Convert.ToString(row["Descripcion"], CultureInfo.InvariantCulture)?.Trim() ?? string.Empty,
            Convert.ToInt32(row["Nulo"], CultureInfo.InvariantCulture), campos);
    }

    private static object? Normalizar(object? value) => value switch
    {
        null => null,
        string text => text.Trim(),
        int number => (decimal)number,
        decimal number => number,
        _ => value
    };
}
