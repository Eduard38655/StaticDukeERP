using System.Data;
using System.Data.Common;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Facturacion;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Facturacion;

/// <summary>
/// Listas de precios y precios especiales en Duke_Comun. No existe procedimiento pa_* para estas tablas: escritura Dapper
/// directa en transacción READ COMMITTED con sp_getapplock (numeración MAX+1 serializada por el bloqueo).
/// </summary>
public sealed class PriceListStore(ISqlConnectionFactory connectionFactory) : IPriceListStore
{
    private const string ListLock = "DukeERP:invdbflistaprecios:write";
    private const string PriceLock = "DukeERP:invdbfproductos:precios";

    public async Task<PagedResult<PriceListSummary>> ListAsync(string? search, bool includeCanceled, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        const string filter = """
            FROM Duke_Comun.dbo.invdbflistaprecios AS l
            WHERE (@IncludeCanceled = 1 OR l.nulo = 0)
              AND (@Search IS NULL OR l.desreg LIKE N'%' + @Search + N'%' OR CAST(l.numreg AS nvarchar(20)) = @Search)
            """;
        var sql = $"""
            SELECT l.numreg AS Number, l.fecreg AS Date, LTRIM(RTRIM(l.desreg)) AS Description,
                CAST(CASE WHEN l.nulo = 0 THEN 0 ELSE 1 END AS bit) AS IsCanceled,
                (SELECT COUNT(1) FROM Duke_Comun.dbo.invdbfdetlistaprecios AS d WHERE d.numreg = l.numreg) AS Products
            {filter}
            ORDER BY l.numreg DESC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            SELECT COUNT(1) {filter};
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(sql,
            new { Search = search, IncludeCanceled = includeCanceled ? 1 : 0, Offset = (page - 1) * pageSize, PageSize = pageSize },
            cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<PriceListSummary>()).AsList();
        var total = await multi.ReadSingleAsync<int>();
        return new(items, page, pageSize, total, total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize));
    }

    public async Task<PriceListDetail?> GetAsync(int number, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, null, number, cancellationToken);
    }

    public async Task<bool> ProductUnitsExistAsync(IReadOnlyList<(int ProductId, int UnitId)> pairs, CancellationToken cancellationToken)
    {
        var products = pairs.Select(pair => pair.ProductId).Distinct().ToArray();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var existing = (await connection.QueryAsync<(int ProductId, int UnitId)>(new CommandDefinition("""
            SELECT pu.codpro, pu.coduni
            FROM Duke_Comun.dbo.invdbfproductosunidad AS pu
            INNER JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = pu.codpro AND p.nulo = 0
            WHERE pu.codpro IN @Products AND pu.nulo = 0;
            """, new { Products = products }, cancellationToken: cancellationToken))).ToHashSet();
        return pairs.All(existing.Contains);
    }

    public Task<Result<int>> CreateAsync(SavePriceListCommand command, CancellationToken cancellationToken) =>
        WriteAsync(async (connection, transaction) =>
        {
            var number = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT ISNULL(MAX(numreg), 0) + 1 FROM Duke_Comun.dbo.invdbflistaprecios WITH (UPDLOCK, HOLDLOCK);",
                transaction: transaction, cancellationToken: cancellationToken));
            await connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO Duke_Comun.dbo.invdbflistaprecios (numreg, fecreg, desreg, nulo)
                VALUES (@Number, @Date, @Description, 0);
                """, new { Number = number, Date = command.Date.ToDateTime(TimeOnly.MinValue), Description = command.Description.Trim() },
                transaction, cancellationToken: cancellationToken));
            await InsertLinesAsync(connection, transaction, number, command.Lines, cancellationToken);
            return Result<int>.Success(number);
        }, cancellationToken);

    public Task<Result<int>> UpdateAsync(int number, SavePriceListCommand command, CancellationToken cancellationToken) =>
        WriteAsync(async (connection, transaction) =>
        {
            var state = await StateAsync(connection, transaction, number, cancellationToken);
            if (state is null) return Result<int>.Failure(PriceListErrors.NotFound);
            if (state != 0) return Result<int>.Failure(PriceListErrors.Canceled);
            await connection.ExecuteAsync(new CommandDefinition("""
                UPDATE Duke_Comun.dbo.invdbflistaprecios SET fecreg = @Date, desreg = @Description WHERE numreg = @Number;
                DELETE FROM Duke_Comun.dbo.invdbfdetlistaprecios WHERE numreg = @Number;
                """, new { Number = number, Date = command.Date.ToDateTime(TimeOnly.MinValue), Description = command.Description.Trim() },
                transaction, cancellationToken: cancellationToken));
            await InsertLinesAsync(connection, transaction, number, command.Lines, cancellationToken);
            return Result<int>.Success(number);
        }, cancellationToken);

    public Task<Result<int>> CancelAsync(int number, CancellationToken cancellationToken) =>
        WriteAsync(async (connection, transaction) =>
        {
            var state = await StateAsync(connection, transaction, number, cancellationToken);
            if (state is null) return Result<int>.Failure(PriceListErrors.NotFound);
            if (state != 0) return Result<int>.Failure(PriceListErrors.Canceled);
            var rows = await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE Duke_Comun.dbo.invdbflistaprecios SET nulo = 1 WHERE numreg = @Number AND nulo = 0;",
                new { Number = number }, transaction, cancellationToken: cancellationToken));
            return rows == 1 ? Result<int>.Success(number) : Result<int>.Failure(PriceListErrors.Concurrency);
        }, cancellationToken);

    public async Task<PagedResult<ProductUnitPrices>> ListUnitPricesAsync(string? search, bool onlySpecial, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        const string filter = """
            FROM Duke_Comun.dbo.invdbfproductosunidad AS pu
            INNER JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = pu.codpro AND p.nulo = 0
            LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = pu.coduni
            WHERE pu.nulo = 0
              AND (@Search IS NULL OR p.despro LIKE N'%' + @Search + N'%' OR p.refpro LIKE @Search + N'%' OR CAST(p.codpro AS nvarchar(20)) = @Search)
              AND (@OnlySpecial = 0 OR pu.preesp <> pu.precon OR ISNULL(pu.preesp2, 0) <> 0 OR ISNULL(pu.preesp3, 0) <> 0 OR ISNULL(pu.preesp4, 0) <> 0)
            """;
        var sql = $"""
            SELECT pu.codpro AS ProductId, LTRIM(RTRIM(p.despro)) AS ProductDescription, pu.coduni AS UnitId,
                LTRIM(RTRIM(ISNULL(u.desuni, N''))) AS UnitDescription, CAST(CASE WHEN p.coduni = pu.coduni THEN 1 ELSE 0 END AS bit) AS IsBaseUnit,
                pu.precon AS CashPrice, pu.precre AS CreditPrice, pu.preesp AS Special1, ISNULL(pu.preesp2, 0) AS Special2,
                ISNULL(pu.preesp3, 0) AS Special3, ISNULL(pu.preesp4, 0) AS Special4
            {filter}
            ORDER BY p.despro, pu.codpro, pu.coduni OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            SELECT COUNT(1) {filter};
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(sql,
            new { Search = search, OnlySpecial = onlySpecial ? 1 : 0, Offset = (page - 1) * pageSize, PageSize = pageSize },
            cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<ProductUnitPrices>()).AsList();
        var total = await multi.ReadSingleAsync<int>();
        return new(items, page, pageSize, total, total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize));
    }

    /// <summary>
    /// Actualiza preesp/preesp2-4 de la unidad con control optimista. En la unidad base también se actualiza
    /// InvdbfProductos.preesp para conservar la igualdad producto/unidad que mantiene «Cambio de precio» (704).
    /// </summary>
    public async Task<Result<int>> UpdateSpecialPricesAsync(IReadOnlyList<SpecialPriceChange> changes, CancellationToken cancellationToken)
    {
        const string unitSql = """
            UPDATE Duke_Comun.dbo.invdbfproductosunidad
            SET preesp = @Special1, preesp2 = @Special2, preesp3 = @Special3, preesp4 = @Special4
            WHERE codpro = @ProductId AND coduni = @UnitId AND nulo = 0
              AND preesp = @PreviousSpecial1 AND ISNULL(preesp2, 0) = @PreviousSpecial2
              AND ISNULL(preesp3, 0) = @PreviousSpecial3 AND ISNULL(preesp4, 0) = @PreviousSpecial4;
            """;
        const string productSql = """
            UPDATE Duke_Comun.dbo.InvdbfProductos SET preesp = @Special1
            WHERE codpro = @ProductId AND coduni = @UnitId AND nulo = 0;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, PriceLock, cancellationToken);
            foreach (var change in changes)
            {
                var rows = await connection.ExecuteAsync(new CommandDefinition(unitSql, change, transaction, cancellationToken: cancellationToken));
                if (rows != 1)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return Result<int>.Failure(PriceListErrors.Concurrency);
                }

                await connection.ExecuteAsync(new CommandDefinition(productSql, change, transaction, cancellationToken: cancellationToken));
            }

            await transaction.CommitAsync(cancellationToken);
            return Result<int>.Success(changes.Count);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<PriceLookup?> LookupAsync(int customerId, int productId, int unitId, int? listNumber, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var level = await connection.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT ISNULL(tippre, 0) FROM Duke_Comun.dbo.cxcdbfclientes WHERE codcli = @CustomerId AND nulo = 0;",
            new { CustomerId = customerId }, cancellationToken: cancellationToken));
        if (level is null) return null;
        var prices = await connection.QuerySingleOrDefaultAsync<ProductUnitPrices>(new CommandDefinition("""
            SELECT pu.codpro AS ProductId, LTRIM(RTRIM(p.despro)) AS ProductDescription, pu.coduni AS UnitId,
                LTRIM(RTRIM(ISNULL(u.desuni, N''))) AS UnitDescription, CAST(CASE WHEN p.coduni = pu.coduni THEN 1 ELSE 0 END AS bit) AS IsBaseUnit,
                pu.precon AS CashPrice, pu.precre AS CreditPrice, pu.preesp AS Special1, ISNULL(pu.preesp2, 0) AS Special2,
                ISNULL(pu.preesp3, 0) AS Special3, ISNULL(pu.preesp4, 0) AS Special4
            FROM Duke_Comun.dbo.invdbfproductosunidad AS pu
            INNER JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = pu.codpro AND p.nulo = 0
            LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = pu.coduni
            WHERE pu.codpro = @ProductId AND pu.coduni = @UnitId AND pu.nulo = 0;
            """, new { ProductId = productId, UnitId = unitId }, cancellationToken: cancellationToken));
        if (prices is null) return null;
        decimal? listPrice = null;
        if (listNumber is > 0)
        {
            listPrice = await connection.QueryFirstOrDefaultAsync<decimal?>(new CommandDefinition("""
                SELECT TOP (1) d.prepro
                FROM Duke_Comun.dbo.invdbfdetlistaprecios AS d
                INNER JOIN Duke_Comun.dbo.invdbflistaprecios AS l ON l.numreg = d.numreg AND l.nulo = 0
                WHERE d.numreg = @ListNumber AND d.codpro = @ProductId AND d.coduni = @UnitId AND d.prepro IS NOT NULL
                ORDER BY d.orden;
                """, new { ListNumber = listNumber, ProductId = productId, UnitId = unitId }, cancellationToken: cancellationToken));
        }

        return new PriceLookup(level.Value, prices, listPrice);
    }

    private async Task<Result<int>> WriteAsync(Func<DbConnection, DbTransaction, Task<Result<int>>> work, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, ListLock, cancellationToken);
            var result = await work(connection, transaction);
            if (result.IsSuccess) await transaction.CommitAsync(cancellationToken);
            else await transaction.RollbackAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static Task<int?> StateAsync(DbConnection connection, DbTransaction transaction, int number, CancellationToken cancellationToken) =>
        connection.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT nulo FROM Duke_Comun.dbo.invdbflistaprecios WITH (UPDLOCK) WHERE numreg = @Number;",
            new { Number = number }, transaction, cancellationToken: cancellationToken));

    private static async Task InsertLinesAsync(DbConnection connection, DbTransaction transaction, int number,
        IReadOnlyList<PriceListLineInput> lines, CancellationToken cancellationToken)
    {
        var rows = lines.Select((line, index) => new { Number = number, line.ProductId, line.UnitId, line.Price, Order = index + 1 });
        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO Duke_Comun.dbo.invdbfdetlistaprecios (numreg, codpro, coduni, prepro, orden)
            VALUES (@Number, @ProductId, @UnitId, @Price, @Order);
            """, rows, transaction, cancellationToken: cancellationToken));
    }

    private static async Task<PriceListDetail?> ReadAsync(DbConnection connection, DbTransaction? transaction, int number,
        CancellationToken cancellationToken)
    {
        var header = await connection.QuerySingleOrDefaultAsync<PriceListSummary>(new CommandDefinition("""
            SELECT l.numreg AS Number, l.fecreg AS Date, LTRIM(RTRIM(l.desreg)) AS Description,
                CAST(CASE WHEN l.nulo = 0 THEN 0 ELSE 1 END AS bit) AS IsCanceled, 0 AS Products
            FROM Duke_Comun.dbo.invdbflistaprecios AS l WHERE l.numreg = @Number;
            """, new { Number = number }, transaction, cancellationToken: cancellationToken));
        if (header is null) return null;
        var lines = (await connection.QueryAsync<PriceListLine>(new CommandDefinition("""
            SELECT d.codpro AS ProductId, d.coduni AS UnitId, ISNULL(d.prepro, 0) AS Price, d.orden AS [Order],
                LTRIM(RTRIM(ISNULL(p.despro, N''))) AS ProductDescription, LTRIM(RTRIM(ISNULL(u.desuni, N''))) AS UnitDescription
            FROM Duke_Comun.dbo.invdbfdetlistaprecios AS d
            LEFT JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = d.codpro
            LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u ON u.coduni = d.coduni
            WHERE d.numreg = @Number ORDER BY d.orden, d.codpro;
            """, new { Number = number }, transaction, cancellationToken: cancellationToken))).AsList();
        return new PriceListDetail(header.Number, header.Date, header.Description, header.IsCanceled, lines);
    }
}
