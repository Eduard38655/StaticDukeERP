using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.TipoAnulacion;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;
using TipoAnulacionEntity = DukeERP.Domain.Entities.TipoAnulacion;

namespace DukeERP.Infrastructure.Modules.TipoAnulacion;

public sealed class TipoAnulacionQueries : ITipoAnulacionQueries
{
    private const string TableName = "Duke_Comun.dbo.invdbfanulacion";
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public TipoAnulacionQueries(ISqlConnectionFactory sqlConnectionFactory)
    {
        ArgumentNullException.ThrowIfNull(sqlConnectionFactory);
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<PagedResult<TipoAnulacionEntity>> GetAllAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        const string sql = $"""
            SELECT
                CodTip,
                Destip,
                Nulo
            FROM {TableName}
            WHERE Nulo = 0
              AND (@Search IS NULL OR Destip LIKE N'%' + @Search + N'%')
            ORDER BY Destip, CodTip
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(1)
            FROM {TableName}
            WHERE Nulo = 0
              AND (@Search IS NULL OR Destip LIKE N'%' + @Search + N'%');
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

        var items = (await multi.ReadAsync<TipoAnulacionEntity>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<TipoAnulacionEntity>(
            items,
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    public async Task<TipoAnulacionEntity?> GetByIdAsync(
        int codigo,
        CancellationToken cancellationToken = default)
    {
        const string sql = $"""
            SELECT CodTip, Destip, Nulo
            FROM {TableName}
            WHERE CodTip = @Codigo;
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<TipoAnulacionEntity>(
            new CommandDefinition(
                sql,
                new { Codigo = codigo },
                cancellationToken: cancellationToken));
    }

    public async Task<Result<TipoAnulacionEntity>> CreateAsync(
        string descripcion,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateDescription(descripcion);
        if (validationError is not null)
        {
            return Result<TipoAnulacionEntity>.Failure(validationError);
        }

        var normalizedDescription = descripcion.Trim();
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:invdbfanulacion:write",
                cancellationToken);

            var duplicateCount = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    $"""
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM {TableName}
                        WHERE UPPER(LTRIM(RTRIM(Destip))) = UPPER(@Description))
                    THEN 1 ELSE 0 END;
                    """,
                    new { Description = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken));

            if (duplicateCount > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<TipoAnulacionEntity>.Failure(TipoAnulacionErrors.DuplicateDescription);
            }

            var codigo = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    $"""
                    DECLARE @CodTip int;

                    SELECT @CodTip = ISNULL(MAX(CodTip), 0) + 1
                    FROM {TableName};

                    INSERT INTO {TableName} (CodTip, Destip, Nulo)
                    VALUES (@CodTip, @Description, 0);

                    SELECT @CodTip;
                    """,
                    new { Description = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<TipoAnulacionEntity>.Success(new TipoAnulacionEntity
            {
                CodTip = codigo,
                Destip = normalizedDescription,
                Nulo = 0
            });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result<TipoAnulacionEntity>> UpdateAsync(
        int codigo,
        string descripcion,
        int nulo,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateDescription(descripcion);
        if (validationError is not null)
        {
            return Result<TipoAnulacionEntity>.Failure(validationError);
        }

        if (nulo is not 0 and not 1)
        {
            return Result<TipoAnulacionEntity>.Failure(TipoAnulacionErrors.InvalidStatus);
        }

        var normalizedDescription = descripcion.Trim();
        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:invdbfanulacion:write",
                cancellationToken);

            var exists = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    $"""
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM {TableName} WHERE CodTip = @Codigo)
                    THEN 1 ELSE 0 END;
                    """,
                    new { Codigo = codigo },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (!exists)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<TipoAnulacionEntity>.Failure(TipoAnulacionErrors.NotFound(codigo));
            }

            var duplicateCount = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    $"""
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM {TableName}
                        WHERE CodTip <> @Codigo
                          AND UPPER(LTRIM(RTRIM(Destip))) = UPPER(@Description))
                    THEN 1 ELSE 0 END;
                    """,
                    new { Codigo = codigo, Description = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken));

            if (duplicateCount > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<TipoAnulacionEntity>.Failure(TipoAnulacionErrors.DuplicateDescription);
            }

            await connection.ExecuteAsync(
                new CommandDefinition(
                    $"""
                    UPDATE {TableName}
                    SET Destip = @Description,
                        Nulo = @Nulo
                    WHERE CodTip = @Codigo;
                    """,
                    new
                    {
                        Codigo = codigo,
                        Description = normalizedDescription,
                        Nulo = nulo
                    },
                    transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<TipoAnulacionEntity>.Success(new TipoAnulacionEntity
            {
                CodTip = codigo,
                Destip = normalizedDescription,
                Nulo = nulo
            });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result> DeleteAsync(
        int codigo,
        CancellationToken cancellationToken = default)
    {
        var affectedRows = await ExecuteDeleteAsync(codigo, cancellationToken);
        return affectedRows > 0
            ? Result.Success()
            : Result.Failure(TipoAnulacionErrors.NotFound(codigo));
    }

    private async Task<int> ExecuteDeleteAsync(
        int codigo,
        CancellationToken cancellationToken)
    {
        const string sql = $"""
            UPDATE {TableName}
            SET Nulo = 1
            WHERE CodTip = @Codigo
              AND Nulo = 0;
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { Codigo = codigo },
                cancellationToken: cancellationToken));
    }

    private static Error? ValidateDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return TipoAnulacionErrors.DescriptionRequired;
        }

        return description.Trim().Length > 100
            ? TipoAnulacionErrors.DescriptionTooLong
            : null;
    }
}
