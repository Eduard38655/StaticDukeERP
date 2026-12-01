using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.MarcaVehiculo;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.MarcaVehiculo;

public sealed class MarcaVehiculoQueries : IMarcaVehiculoQueries
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public MarcaVehiculoQueries(ISqlConnectionFactory sqlConnectionFactory)
    {
        ArgumentNullException.ThrowIfNull(sqlConnectionFactory);
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<PagedResult<MarcaVehiculoDto>> GetAllAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        const string sql = """
            SELECT codmar AS CodMar, desmar AS DesMar, nulo AS Nulo
            FROM dbo.vehdbfmarcas
            WHERE nulo = 0
              AND (
                    @Search IS NULL
                    OR desmar LIKE N'%' + @Search + N'%'
                    OR CAST(codmar AS nvarchar(20)) LIKE N'%' + @Search + N'%'
                  )
            ORDER BY desmar, codmar
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(1)
            FROM dbo.vehdbfmarcas
            WHERE nulo = 0
              AND (
                    @Search IS NULL
                    OR desmar LIKE N'%' + @Search + N'%'
                    OR CAST(codmar AS nvarchar(20)) LIKE N'%' + @Search + N'%'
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

        var items = (await multi.ReadAsync<MarcaVehiculoDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<MarcaVehiculoDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<MarcaVehiculoDto?> GetByIdAsync(
        int marcaId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT codmar AS CodMar, desmar AS DesMar, nulo AS Nulo
            FROM dbo.vehdbfmarcas
            WHERE codmar = @MarcaId;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<MarcaVehiculoDto>(
            new CommandDefinition(sql, new { MarcaId = marcaId }, cancellationToken: cancellationToken));
    }

    public async Task<Result<MarcaVehiculoDto>> CreateAsync(
        string desMar,
        CancellationToken cancellationToken = default)
    {
        var validationError = Validate(desMar, null);
        if (validationError is not null)
        {
            return Result<MarcaVehiculoDto>.Failure(validationError);
        }

        var normalizedDescription = desMar.Trim();
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfmarcas:write",
                cancellationToken);

            var duplicate = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    """
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.vehdbfmarcas
                        WHERE nulo = 0
                          AND UPPER(LTRIM(RTRIM(desmar))) = UPPER(@Description))
                    THEN 1 ELSE 0 END;
                    """,
                    new { Description = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (duplicate)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<MarcaVehiculoDto>.Failure(MarcaVehiculoErrors.DuplicateDescription);
            }

            var marcaId = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    "SELECT ISNULL(MAX(codmar), 0) + 1 FROM dbo.vehdbfmarcas;",
                    transaction: transaction,
                    cancellationToken: cancellationToken));

            await connection.ExecuteAsync(
                new CommandDefinition(
                    "INSERT INTO dbo.vehdbfmarcas (codmar, desmar, nulo) VALUES (@CodMar, @DesMar, 0);",
                    new { CodMar = marcaId, DesMar = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<MarcaVehiculoDto>.Success(new MarcaVehiculoDto
            {
                CodMar = marcaId,
                DesMar = normalizedDescription,
                Nulo = 0
            });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result<MarcaVehiculoDto>> UpdateAsync(
        int codMar,
        string desMar,
        int nulo,
        CancellationToken cancellationToken = default)
    {
        var validationError = Validate(desMar, nulo);
        if (validationError is not null)
        {
            return Result<MarcaVehiculoDto>.Failure(validationError);
        }

        var normalizedDescription = desMar.Trim();
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfmarcas:write",
                cancellationToken);

            var exists = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.vehdbfmarcas WHERE codmar = @CodMar) THEN 1 ELSE 0 END;",
                    new { CodMar = codMar },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (!exists)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<MarcaVehiculoDto>.Failure(MarcaVehiculoErrors.NotFound(codMar));
            }

            var duplicate = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    """
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.vehdbfmarcas
                        WHERE codmar <> @CodMar
                          AND nulo = 0
                          AND UPPER(LTRIM(RTRIM(desmar))) = UPPER(@Description))
                    THEN 1 ELSE 0 END;
                    """,
                    new { CodMar = codMar, Description = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (duplicate && nulo == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<MarcaVehiculoDto>.Failure(MarcaVehiculoErrors.DuplicateDescription);
            }

            await connection.ExecuteAsync(
                new CommandDefinition(
                    "UPDATE dbo.vehdbfmarcas SET desmar = @DesMar, nulo = @Nulo WHERE codmar = @CodMar;",
                    new { CodMar = codMar, DesMar = normalizedDescription, Nulo = nulo },
                    transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<MarcaVehiculoDto>.Success(new MarcaVehiculoDto
            {
                CodMar = codMar,
                DesMar = normalizedDescription,
                Nulo = nulo
            });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result> DeleteAsync(int codMar, CancellationToken cancellationToken = default)
    {
        const string sql = "UPDATE dbo.vehdbfmarcas SET nulo = 1 WHERE codmar = @CodMar AND nulo = 0;";
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var affectedRows = await connection.ExecuteAsync(
            new CommandDefinition(sql, new { CodMar = codMar }, cancellationToken: cancellationToken));
        return affectedRows > 0 ? Result.Success() : Result.Failure(MarcaVehiculoErrors.NotFound(codMar));
    }

    private static Error? Validate(string description, int? nulo)
    {
        if (string.IsNullOrWhiteSpace(description)) return MarcaVehiculoErrors.DescriptionRequired;
        if (description.Trim().Length > 100) return MarcaVehiculoErrors.DescriptionTooLong;
        return nulo.HasValue && nulo.Value is not (0 or 1)
            ? MarcaVehiculoErrors.InvalidStatus
            : null;
    }
}
