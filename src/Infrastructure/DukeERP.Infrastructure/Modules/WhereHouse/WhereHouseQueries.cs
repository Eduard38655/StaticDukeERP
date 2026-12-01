using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.WhereHouse;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Entities;

namespace DukeERP.Infrastructure.Modules.WhereHouse;

public sealed class WhereHouseQueries : IWhereHouseQuery
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public WhereHouseQueries(ISqlConnectionFactory sqlConnectionFactory)
    {
        ArgumentNullException.ThrowIfNull(sqlConnectionFactory);
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<PagedResult<Almacen>> GetAllWhereHousesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        const string sql = """
            SELECT
                codalm AS CodAlm,
                desalm AS DesAlm,
                nulo AS Nulo
            FROM dbo.View_invdbfalmacenes
            WHERE nulo = 0
              AND (@Search IS NULL OR desalm LIKE N'%' + @Search + N'%')
            ORDER BY desalm, codalm
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(1)
            FROM dbo.View_invdbfalmacenes
            WHERE nulo = 0
              AND (@Search IS NULL OR desalm LIKE N'%' + @Search + N'%');
            """;

        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Search = normalizedSearch,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken));

        var warehouses = (await multi.ReadAsync<Almacen>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<Almacen>(
            warehouses,
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    public async Task<Almacen?> GetWhereHouseByIdAsync(
        int almacenId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                codalm AS CodAlm,
                desalm AS DesAlm,
                nulo AS Nulo
            FROM Duke_Comun.dbo.invdbfalmacenes
            WHERE codalm = @AlmacenId;
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Almacen>(
            new CommandDefinition(
                sql,
                new { AlmacenId = almacenId },
                cancellationToken: cancellationToken));
    }

    public async Task<Result<Almacen>> CreateWhereHouseAsync(
        string description,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateDescription(description);
        if (validationError is not null)
        {
            return Result<Almacen>.Failure(validationError);
        }

        var normalizedDescription = description.Trim();
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            const string duplicateSql = """
                SELECT COUNT(1)
                FROM Duke_Comun.dbo.invdbfalmacenes WITH (UPDLOCK, HOLDLOCK)
                WHERE UPPER(LTRIM(RTRIM(desalm))) = UPPER(@Description);
                """;
            var duplicateCount = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    duplicateSql,
                    new { Description = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken));

            if (duplicateCount > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Almacen>.Failure(WhereHouseErrors.DuplicateDescription);
            }

            const string insertSql = """
                DECLARE @CodAlm int;

                SELECT @CodAlm = ISNULL(MAX(codalm), 0) + 1
                FROM Duke_Comun.dbo.invdbfalmacenes WITH (UPDLOCK, HOLDLOCK);

                INSERT INTO Duke_Comun.dbo.invdbfalmacenes (codalm, desalm, nulo)
                VALUES (@CodAlm, @Description, 0);

                SELECT @CodAlm;
                """;
            var almacenId = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    insertSql,
                    new { Description = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<Almacen>.Success(new Almacen
            {
                CodAlm = almacenId,
                DesAlm = normalizedDescription,
                Nulo = 0
            });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result<Almacen>> UpdateWhereHouseAsync(
        int almacenId,
        string description,
        int nulo,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateDescription(description);
        if (validationError is not null)
        {
            return Result<Almacen>.Failure(validationError);
        }

        if (nulo is not 0 and not 1)
        {
            return Result<Almacen>.Failure(WhereHouseErrors.InvalidStatus);
        }

        var normalizedDescription = description.Trim();
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            const string existsSql = """
                SELECT COUNT(1)
                FROM Duke_Comun.dbo.invdbfalmacenes WITH (UPDLOCK, HOLDLOCK)
                WHERE codalm = @AlmacenId;
                """;
            var exists = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    existsSql,
                    new { AlmacenId = almacenId },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (!exists)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Almacen>.Failure(WhereHouseErrors.NotFound(almacenId));
            }

            const string duplicateSql = """
                SELECT COUNT(1)
                FROM Duke_Comun.dbo.invdbfalmacenes WITH (UPDLOCK, HOLDLOCK)
                WHERE codalm <> @AlmacenId
                  AND UPPER(LTRIM(RTRIM(desalm))) = UPPER(@Description);
                """;
            var duplicateCount = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    duplicateSql,
                    new { AlmacenId = almacenId, Description = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken));

            if (duplicateCount > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Almacen>.Failure(WhereHouseErrors.DuplicateDescription);
            }

            const string updateSql = """
                UPDATE Duke_Comun.dbo.invdbfalmacenes
                SET desalm = @Description,
                    nulo = @Nulo
                WHERE codalm = @AlmacenId;
                """;
            await connection.ExecuteAsync(
                new CommandDefinition(
                    updateSql,
                    new
                    {
                        AlmacenId = almacenId,
                        Description = normalizedDescription,
                        Nulo = nulo
                    },
                    transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<Almacen>.Success(new Almacen
            {
                CodAlm = almacenId,
                DesAlm = normalizedDescription,
                Nulo = nulo
            });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result> DeleteWhereHouseAsync(
        int almacenId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE Duke_Comun.dbo.invdbfalmacenes
            SET nulo = 1
            WHERE codalm = @AlmacenId;
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var affectedRows = await connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { AlmacenId = almacenId },
                cancellationToken: cancellationToken));

        return affectedRows > 0
            ? Result.Success()
            : Result.Failure(WhereHouseErrors.NotFound(almacenId));
    }

    private static Error? ValidateDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return WhereHouseErrors.DescriptionRequired;
        }

        return description.Trim().Length > 50
            ? WhereHouseErrors.DescriptionTooLong
            : null;
    }
}
