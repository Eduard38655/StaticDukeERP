using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Vehiculos;

public sealed class CicloCambioQueries : ICicloCambioQueries
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public CicloCambioQueries(ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public async Task<PagedResult<CicloCambioDto>> GetAllAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        const string sql = """
            SELECT codcam AS CodCam, descam AS DesCam, kmscam AS KmsCam,
                   milcam AS MilCam, tiecam AS TieCam, nulo AS Nulo
            FROM dbo.vehdbfcambios
            WHERE nulo = 0 AND (@Search IS NULL OR descam LIKE N'%' + @Search + N'%')
            ORDER BY codcam
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;

            SELECT COUNT(1)
            FROM dbo.vehdbfcambios
            WHERE nulo = 0 AND (@Search IS NULL OR descam LIKE N'%' + @Search + N'%');
            """;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(
            sql, new { Search = normalizedSearch, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<CicloCambioDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<CicloCambioDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<CicloCambioDto?> GetByIdAsync(int cycleId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT codcam AS CodCam, descam AS DesCam, kmscam AS KmsCam,
                   milcam AS MilCam, tiecam AS TieCam, nulo AS Nulo
            FROM dbo.vehdbfcambios WHERE codcam = @CycleId;
            """;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<CicloCambioDto>(new CommandDefinition(
            sql, new { CycleId = cycleId }, cancellationToken: cancellationToken));
    }

    public async Task<Result<CicloCambioDto>> CreateAsync(string description, int kms, int miles, int time, CancellationToken cancellationToken = default)
    {
        var error = Validate(description, kms, miles, time, null);
        if (error is not null) return Result<CicloCambioDto>.Failure(error);
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfcambios:write",
                cancellationToken);

            var normalized = description.Trim();
            var duplicate = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.vehdbfcambios WHERE nulo = 0 AND UPPER(LTRIM(RTRIM(descam))) = UPPER(@Description)) THEN 1 ELSE 0 END;",
                new { Description = normalized }, transaction, cancellationToken: cancellationToken)) > 0;
            if (duplicate)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<CicloCambioDto>.Failure(VehiculoErrors.CycleDuplicateDescription);
            }
            var cycleId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT ISNULL(MAX(codcam), 0) + 1 FROM dbo.vehdbfcambios;",
                transaction: transaction, cancellationToken: cancellationToken));
            await connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.vehdbfcambios (codcam, descam, kmscam, milcam, tiecam, nulo)
                VALUES (@CodCam, @DesCam, @KmsCam, @MilCam, @TieCam, 0);
                """, new { CodCam = cycleId, DesCam = normalized, KmsCam = kms, MilCam = miles, TieCam = time }, transaction, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            return Result<CicloCambioDto>.Success(new CicloCambioDto { CodCam = cycleId, DesCam = normalized, KmsCam = kms, MilCam = miles, TieCam = time, Nulo = 0 });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result<CicloCambioDto>> UpdateAsync(int cycleId, string description, int kms, int miles, int time, int nulo, CancellationToken cancellationToken = default)
    {
        var error = Validate(description, kms, miles, time, nulo);
        if (error is not null) return Result<CicloCambioDto>.Failure(error);
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfcambios:write",
                cancellationToken);

            var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.vehdbfcambios WHERE codcam = @CycleId) THEN 1 ELSE 0 END;",
                new { CycleId = cycleId }, transaction, cancellationToken: cancellationToken)) > 0;
            if (!exists)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<CicloCambioDto>.Failure(VehiculoErrors.CycleNotFound(cycleId));
            }
            var normalized = description.Trim();
            var duplicate = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.vehdbfcambios
                    WHERE codcam <> @CycleId AND nulo = 0
                      AND UPPER(LTRIM(RTRIM(descam))) = UPPER(@Description))
                THEN 1 ELSE 0 END;
                """, new { CycleId = cycleId, Description = normalized }, transaction, cancellationToken: cancellationToken)) > 0;
            if (duplicate && nulo == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<CicloCambioDto>.Failure(VehiculoErrors.CycleDuplicateDescription);
            }
            await connection.ExecuteAsync(new CommandDefinition("""
                UPDATE dbo.vehdbfcambios
                SET descam = @DesCam, kmscam = @KmsCam, milcam = @MilCam, tiecam = @TieCam, nulo = @Nulo
                WHERE codcam = @CodCam;
                """, new { CodCam = cycleId, DesCam = normalized, KmsCam = kms, MilCam = miles, TieCam = time, Nulo = nulo }, transaction, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            return Result<CicloCambioDto>.Success(new CicloCambioDto { CodCam = cycleId, DesCam = normalized, KmsCam = kms, MilCam = miles, TieCam = time, Nulo = nulo });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result> DeleteAsync(int cycleId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.vehdbfcambios SET nulo = 1 WHERE codcam = @CycleId AND nulo = 0;",
            new { CycleId = cycleId }, cancellationToken: cancellationToken));
        return affected > 0 ? Result.Success() : Result.Failure(VehiculoErrors.CycleNotFound(cycleId));
    }

    private static DukeERP.Domain.Common.Errors.Error? Validate(string description, int kms, int miles, int time, int? nulo)
    {
        if (string.IsNullOrWhiteSpace(description)) return VehiculoErrors.CycleDescriptionRequired;
        if (description.Trim().Length > 140) return VehiculoErrors.CycleDescriptionTooLong;
        if (kms < 0 || miles < 0 || time < 0) return VehiculoErrors.CycleInvalidNumber;
        return nulo.HasValue && nulo.Value is not 0 and not 1 ? VehiculoErrors.CycleInvalidStatus : null;
    }
}
