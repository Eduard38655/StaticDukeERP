using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Color;
using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Color;

public sealed class ColorQueries : IColorQueries
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public ColorQueries(ISqlConnectionFactory sqlConnectionFactory)
    {
        ArgumentNullException.ThrowIfNull(sqlConnectionFactory);
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<PagedResult<ColorDto>> GetAllColorsAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        const string sql = """
            SELECT
                codcol AS CodCol,
                descol AS DesCol,
                nulo AS Nulo
            FROM dbo.vehdbfcolor
            WHERE nulo = 0
              AND (
                    @Search IS NULL
                    OR descol LIKE N'%' + @Search + N'%'
                    OR CAST(codcol AS nvarchar(20)) LIKE N'%' + @Search + N'%'
                  )
            ORDER BY descol, codcol
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(1)
            FROM dbo.vehdbfcolor
            WHERE nulo = 0
              AND (
                    @Search IS NULL
                    OR descol LIKE N'%' + @Search + N'%'
                    OR CAST(codcol AS nvarchar(20)) LIKE N'%' + @Search + N'%'
                  );
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        var items = (await multi.ReadAsync<ColorDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<ColorDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<ColorDto?> GetColorByIdAsync(
        int colorId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                codcol AS CodCol,
                descol AS DesCol,
                nulo AS Nulo
            FROM dbo.vehdbfcolor
            WHERE codcol = @ColorId;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<ColorDto>(
            new CommandDefinition(sql, new { ColorId = colorId }, cancellationToken: cancellationToken));
    }

    public async Task<Result<ColorDto>> CreateColorAsync(
        string description,
        CancellationToken cancellationToken = default)
    {
        var validationError = Validate(description, null);
        if (validationError is not null)
        {
            return Result<ColorDto>.Failure(validationError);
        }

        var normalizedDescription = description.Trim();
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfcolor:write",
                cancellationToken);

            var duplicate = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    """
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.vehdbfcolor
                        WHERE nulo = 0
                          AND UPPER(LTRIM(RTRIM(descol))) = UPPER(@Description))
                    THEN 1 ELSE 0 END;
                    """,
                    new { Description = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (duplicate)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<ColorDto>.Failure(ColorErrors.DuplicateDescription);
            }

            var colorId = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    """
                    SELECT ISNULL(MAX(codcol), 0) + 1
                    FROM dbo.vehdbfcolor;
                    """,
                    transaction: transaction,
                    cancellationToken: cancellationToken));

            await connection.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO dbo.vehdbfcolor (codcol, descol, nulo)
                    VALUES (@CodCol, @Description, 0);
                    """,
                    new { CodCol = colorId, Description = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<ColorDto>.Success((await GetColorByIdAsync(colorId, cancellationToken))!);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result<ColorDto>> UpdateColorAsync(
        int colorId,
        string description,
        int nulo,
        CancellationToken cancellationToken = default)
    {
        var validationError = Validate(description, nulo);
        if (validationError is not null)
        {
            return Result<ColorDto>.Failure(validationError);
        }

        var normalizedDescription = description.Trim();
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfcolor:write",
                cancellationToken);

            var exists = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.vehdbfcolor WHERE codcol = @ColorId) THEN 1 ELSE 0 END;",
                    new { ColorId = colorId },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (!exists)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<ColorDto>.Failure(ColorErrors.NotFound(colorId));
            }

            var duplicate = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    """
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.vehdbfcolor
                        WHERE codcol <> @ColorId
                          AND nulo = 0
                          AND UPPER(LTRIM(RTRIM(descol))) = UPPER(@Description))
                    THEN 1 ELSE 0 END;
                    """,
                    new { ColorId = colorId, Description = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (duplicate && nulo == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<ColorDto>.Failure(ColorErrors.DuplicateDescription);
            }

            await connection.ExecuteAsync(
                new CommandDefinition(
                    """
                    UPDATE dbo.vehdbfcolor
                    SET descol = @Description,
                        nulo = @Nulo
                    WHERE codcol = @ColorId;
                    """,
                    new { ColorId = colorId, Description = normalizedDescription, Nulo = nulo },
                    transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<ColorDto>.Success((await GetColorByIdAsync(colorId, cancellationToken))!);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result> DeleteColorAsync(
        int colorId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.vehdbfcolor
            SET nulo = 1
            WHERE codcol = @ColorId;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var affectedRows = await connection.ExecuteAsync(
            new CommandDefinition(sql, new { ColorId = colorId }, cancellationToken: cancellationToken));

        return affectedRows > 0
            ? Result.Success()
            : Result.Failure(ColorErrors.NotFound(colorId));
    }

    private static Error? Validate(string description, int? nulo)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return ColorErrors.DescriptionRequired;
        }

        if (description.Trim().Length > 100)
        {
            return ColorErrors.DescriptionTooLong;
        }

        return nulo.HasValue && nulo.Value is not (0 or 1)
            ? ColorErrors.InvalidStatus
            : null;
    }
}
