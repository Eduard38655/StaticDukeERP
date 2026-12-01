using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Modelo;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Modelo;

public sealed class ModeloQueries : IModeloQueries
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public ModeloQueries(ISqlConnectionFactory sqlConnectionFactory)
    {
        ArgumentNullException.ThrowIfNull(sqlConnectionFactory);
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<PagedResult<ModeloDto>> GetAllModelosAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        var where = normalizedSearch is null
            ? """
              WHERE mo.nulo = 0
                AND EXISTS (
                    SELECT 1 FROM dbo.vehdbfmarcas AS activeBrand
                    WHERE activeBrand.codmar = mo.codmar AND activeBrand.nulo = 0)
              """
            : """
              WHERE mo.nulo = 0
                AND EXISTS (
                    SELECT 1 FROM dbo.vehdbfmarcas AS activeBrand
                    WHERE activeBrand.codmar = mo.codmar AND activeBrand.nulo = 0)
                AND (
                      mo.desmod LIKE N'%' + @Search + N'%'
                      OR CONVERT(nvarchar(20), mo.codmod) LIKE N'%' + @Search + N'%'
                      OR EXISTS (
                          SELECT 1 FROM dbo.vehdbfmarcas AS searchBrand
                          WHERE searchBrand.codmar = mo.codmar
                            AND searchBrand.nulo = 0
                            AND searchBrand.desmar LIKE N'%' + @Search + N'%')
                    )
              """;

        var sql = $"""
            WITH ModelPage AS
            (
                SELECT mo.*
                FROM dbo.vehdbfmodelos AS mo
                {where}
                ORDER BY mo.desmod, mo.codmod
                OFFSET @Offset ROWS
                FETCH NEXT @PageSize ROWS ONLY
            )
            SELECT
                mo.codmar AS CodMar,
                mo.codmod AS CodMod,
                mo.desmod AS DesMod,
                mo.nulo AS Nulo,
                COALESCE(ma.desmar, N'') AS DesMar
            FROM ModelPage AS mo
            INNER JOIN dbo.vehdbfmarcas AS ma
                ON ma.codmar = mo.codmar
                AND ma.nulo = 0
            ORDER BY mo.desmod, mo.codmod;

            SELECT COUNT(1)
            FROM dbo.vehdbfmodelos AS mo
            {where};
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

        var items = (await multi.ReadAsync<ModeloDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<ModeloDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<ModeloDto?> GetModeloByIdAsync(
        int modeloId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                mo.codmar AS CodMar,
                mo.codmod AS CodMod,
                mo.desmod AS DesMod,
                mo.nulo AS Nulo,
                COALESCE(ma.desmar, N'') AS DesMar
            FROM dbo.vehdbfmodelos AS mo
            LEFT JOIN dbo.vehdbfmarcas AS ma ON ma.codmar = mo.codmar
            WHERE mo.codmod = @ModeloId;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<ModeloDto>(
            new CommandDefinition(sql, new { ModeloId = modeloId }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<ModeloMarcaDto>> GetMarcasAsync(
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT codmar AS CodMar, desmar AS DesMar
            FROM dbo.vehdbfmarcas
            WHERE nulo = 0
            ORDER BY desmar;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var marcas = await connection.QueryAsync<ModeloMarcaDto>(
            new CommandDefinition(sql, cancellationToken: cancellationToken));
        return marcas.AsList();
    }

    public async Task<Result<ModeloDto>> CreateModeloAsync(
        int codMar,
        string desMod,
        CancellationToken cancellationToken = default)
    {
        var validationError = Validate(codMar, desMod, null);
        if (validationError is not null)
        {
            return Result<ModeloDto>.Failure(validationError);
        }

        var normalizedDescription = desMod.Trim();
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfmodelos:write",
                cancellationToken);

            var brandExists = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    """
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.vehdbfmarcas
                        WHERE codmar = @CodMar AND nulo = 0)
                    THEN 1 ELSE 0 END;
                    """,
                    new { CodMar = codMar },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (!brandExists)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<ModeloDto>.Failure(ModeloErrors.BrandNotFound(codMar));
            }

            var duplicate = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    """
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.vehdbfmodelos
                        WHERE codmar = @CodMar
                          AND nulo = 0
                          AND UPPER(LTRIM(RTRIM(desmod))) = UPPER(@DesMod))
                    THEN 1 ELSE 0 END;
                    """,
                    new { CodMar = codMar, DesMod = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (duplicate)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<ModeloDto>.Failure(ModeloErrors.DuplicateDescription);
            }

            var modelId = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    """
                    SELECT ISNULL(MAX(codmod), 0) + 1
                    FROM dbo.vehdbfmodelos;
                    """,
                    transaction: transaction,
                    cancellationToken: cancellationToken));

            await connection.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO dbo.vehdbfmodelos (codmar, codmod, desmod, nulo)
                    VALUES (@CodMar, @CodMod, @DesMod, 0);
                    """,
                    new
                    {
                        CodMar = codMar,
                        CodMod = modelId,
                        DesMod = normalizedDescription
                    },
                    transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<ModeloDto>.Success((await GetModeloByIdAsync(modelId, cancellationToken))!);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result<ModeloDto>> UpdateModeloAsync(
        int codMod,
        int codMar,
        string desMod,
        int nulo,
        CancellationToken cancellationToken = default)
    {
        var validationError = Validate(codMar, desMod, nulo);
        if (validationError is not null)
        {
            return Result<ModeloDto>.Failure(validationError);
        }

        var normalizedDescription = desMod.Trim();
        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfmodelos:write",
                cancellationToken);

            var modelExists = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.vehdbfmodelos WHERE codmod = @CodMod) THEN 1 ELSE 0 END;",
                    new { CodMod = codMod },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (!modelExists)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<ModeloDto>.Failure(ModeloErrors.NotFound(codMod));
            }

            var brandExists = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    "SELECT COUNT(1) FROM dbo.vehdbfmarcas WHERE codmar = @CodMar AND nulo = 0;",
                    new { CodMar = codMar },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (!brandExists)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<ModeloDto>.Failure(ModeloErrors.BrandNotFound(codMar));
            }

            var duplicate = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    """
                    SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.vehdbfmodelos
                        WHERE codmod <> @CodMod
                          AND codmar = @CodMar
                          AND nulo = 0
                          AND UPPER(LTRIM(RTRIM(desmod))) = UPPER(@DesMod))
                    THEN 1 ELSE 0 END;
                    """,
                    new { CodMod = codMod, CodMar = codMar, DesMod = normalizedDescription },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;

            if (duplicate)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<ModeloDto>.Failure(ModeloErrors.DuplicateDescription);
            }

            await connection.ExecuteAsync(
                new CommandDefinition(
                    """
                    UPDATE dbo.vehdbfmodelos
                    SET codmar = @CodMar, desmod = @DesMod, nulo = @Nulo
                    WHERE codmod = @CodMod;
                    """,
                    new
                    {
                        CodMod = codMod,
                        CodMar = codMar,
                        DesMod = normalizedDescription,
                        Nulo = nulo
                    },
                    transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<ModeloDto>.Success((await GetModeloByIdAsync(codMod, cancellationToken))!);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result> DeleteModeloAsync(
        int codMod,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.vehdbfmodelos
            SET nulo = 1
            WHERE codmod = @CodMod;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var affectedRows = await connection.ExecuteAsync(
            new CommandDefinition(sql, new { CodMod = codMod }, cancellationToken: cancellationToken));

        return affectedRows > 0
            ? Result.Success()
            : Result.Failure(ModeloErrors.NotFound(codMod));
    }

    private static Error? Validate(int codMar, string desMod, int? nulo)
    {
        if (codMar <= 0)
        {
            return ModeloErrors.BrandRequired;
        }

        if (string.IsNullOrWhiteSpace(desMod))
        {
            return ModeloErrors.DescriptionRequired;
        }

        if (desMod.Trim().Length > 100)
        {
            return ModeloErrors.DescriptionTooLong;
        }

        return nulo.HasValue && nulo.Value is not (0 or 1)
            ? ModeloErrors.InvalidStatus
            : null;
    }
}
