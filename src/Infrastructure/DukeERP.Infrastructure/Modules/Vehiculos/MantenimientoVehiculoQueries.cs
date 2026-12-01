using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Vehiculos;

public sealed class MantenimientoVehiculoQueries : IMantenimientoVehiculoQueries
{
    private static readonly int[] FilterDepartments = [3, 4, 5, 21, 22, 26, 27, 29];
    private readonly ISqlConnectionFactory _connectionFactory;

    public MantenimientoVehiculoQueries(ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    private const string Select = """
        a.codmod AS CodMod,
        a.anoveh AS AnoVeh,
        a.anofin AS AnoFin,
        a.codpro AS CodPro,
        a.canpro AS CanPro,
        a.coddep AS CodDep,
        COALESCE(m.desmod, N'') AS DesMod,
        COALESCE(p.despro, N'') AS DesPro,
        COALESCE(d.desdep, N'') AS DesDep
        """;

    private const string Joins = """
        FROM dbo.vehdbfaceites AS a
        LEFT JOIN dbo.vehdbfmodelos AS m ON m.codmod = a.codmod
        LEFT JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = a.codpro
        LEFT JOIN Duke_Comun.dbo.invdbfdepartamentos AS d ON d.coddep = a.coddep
        """;

    private const string LookupJoins = """
        LEFT JOIN dbo.vehdbfmodelos AS m ON m.codmod = a.codmod
        LEFT JOIN Duke_Comun.dbo.InvdbfProductos AS p ON p.codpro = a.codpro
        LEFT JOIN Duke_Comun.dbo.invdbfdepartamentos AS d ON d.coddep = a.coddep
        """;

    public async Task<PagedResult<MantenimientoVehiculoDto>> GetAllAsync(
        string category,
        string? search,
        int? modelId,
        int? year,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedCategory = NormalizeCategory(category);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        var filters = new List<string> { CategoryWhere };
        if (modelId.HasValue)
        {
            filters.Add("a.codmod = @ModelId");
        }
        if (year.HasValue)
        {
            filters.Add("@Year BETWEEN a.anoveh AND a.anofin");
        }
        if (normalizedSearch is not null)
        {
            filters.Add("""
                (EXISTS (
                    SELECT 1 FROM dbo.vehdbfmodelos AS searchModel
                    WHERE searchModel.codmod = a.codmod
                      AND searchModel.desmod LIKE N'%' + @Search + N'%')
                 OR EXISTS (
                    SELECT 1 FROM Duke_Comun.dbo.InvdbfProductos AS searchProduct
                    WHERE searchProduct.codpro = a.codpro
                      AND searchProduct.despro LIKE N'%' + @Search + N'%')
                 OR EXISTS (
                    SELECT 1 FROM Duke_Comun.dbo.invdbfdepartamentos AS searchDepartment
                    WHERE searchDepartment.coddep = a.coddep
                      AND searchDepartment.desdep LIKE N'%' + @Search + N'%'))
                """);
        }
        var where = $"WHERE {string.Join(" AND ", filters)}";

        var sql = $"""
            WITH MaintenancePage AS
            (
                SELECT a.*
                FROM dbo.vehdbfaceites AS a
                {where}
                ORDER BY a.codmod, a.anoveh, a.anofin, a.coddep, a.codpro
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
            )
            SELECT {Select}, @Category AS Categoria
            FROM MaintenancePage AS a
            {LookupJoins}
            ORDER BY a.codmod, a.anoveh, a.anofin, a.coddep, a.codpro;

            SELECT COUNT(1)
            FROM dbo.vehdbfaceites AS a
            {where};
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new
            {
                Category = normalizedCategory,
                ModelId = modelId,
                Year = year,
                Search = normalizedSearch,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken: cancellationToken));

        var items = (await multi.ReadAsync<MantenimientoVehiculoDto>()).AsList();
        var totalItems = await multi.ReadSingleAsync<int>();
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PagedResult<MantenimientoVehiculoDto>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<IReadOnlyList<ProductoVehiculoDto>> GetProductsAsync(string category, CancellationToken cancellationToken = default)
    {
        var normalizedCategory = NormalizeCategory(category);
        const string sql = """
            SELECT p.codpro AS CodPro, p.despro AS DesPro, p.coddep AS CodDep, d.desdep AS DesDep
            FROM Duke_Comun.dbo.InvdbfProductos AS p
            INNER JOIN Duke_Comun.dbo.invdbfdepartamentos AS d ON d.coddep = p.coddep AND d.nulo = 0
            WHERE p.nulo = 0
              AND ((@Category = N'aceite' AND p.coddep = 1)
                OR (@Category = N'filtro-aceite' AND p.coddep = 2)
                OR (@Category = N'filtros' AND p.coddep IN (3, 4, 5, 21, 22, 26, 27, 29)))
            ORDER BY p.despro, p.codpro;
            """;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ProductoVehiculoDto>(new CommandDefinition(sql, new { Category = normalizedCategory }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<MantenimientoVehiculoDto?> GetByIdAsync(MantenimientoVehiculoKey key, CancellationToken cancellationToken = default)
    {
        var sql = $"""
            SELECT {Select}, CASE
                WHEN a.coddep = 1 THEN N'aceite'
                WHEN a.coddep = 2 THEN N'filtro-aceite'
                ELSE N'filtros'
            END AS Categoria
            {Joins}
            WHERE a.codmod = @CodMod AND a.anoveh = @AnoVeh AND a.anofin = @AnoFin
              AND a.codpro = @CodPro AND a.coddep = @CodDep;
            """;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<MantenimientoVehiculoDto>(new CommandDefinition(
            sql, key, cancellationToken: cancellationToken));
    }

    public async Task<Result<MantenimientoVehiculoDto>> CreateAsync(MantenimientoVehiculoInput input, CancellationToken cancellationToken = default)
    {
        var validation = Validate(input);
        if (validation is not null) return Result<MantenimientoVehiculoDto>.Failure(validation);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfaceites:write",
                cancellationToken);

            if (!await ReferencesAreValidAsync(connection, transaction, input, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<MantenimientoVehiculoDto>.Failure(VehiculoErrors.MaintenanceReferenceNotFound);
            }

            if (await ExistsAsync(connection, transaction, input, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<MantenimientoVehiculoDto>.Failure(VehiculoErrors.MaintenanceDuplicate);
            }

            await connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.vehdbfaceites (codmod, anoveh, anofin, codpro, canpro, coddep)
                VALUES (@CodMod, @AnoVeh, @AnoFin, @CodPro, @CanPro, @CodDep);
                """, input, transaction, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            return Result<MantenimientoVehiculoDto>.Success(new MantenimientoVehiculoDto
            {
                CodMod = input.CodMod, AnoVeh = input.AnoVeh, AnoFin = input.AnoFin,
                CodPro = input.CodPro, CanPro = input.CanPro, CodDep = input.CodDep,
                Categoria = CategoryForDepartment(input.CodDep)
            });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result<MantenimientoVehiculoDto>> UpdateAsync(MantenimientoVehiculoKey key, MantenimientoVehiculoInput input, CancellationToken cancellationToken = default)
    {
        var validation = Validate(input);
        if (validation is not null) return Result<MantenimientoVehiculoDto>.Failure(validation);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfaceites:write",
                cancellationToken);

            if (!await ExistsAsync(connection, transaction, key, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<MantenimientoVehiculoDto>.Failure(VehiculoErrors.MaintenanceNotFound);
            }
            if (!await ReferencesAreValidAsync(connection, transaction, input, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<MantenimientoVehiculoDto>.Failure(VehiculoErrors.MaintenanceReferenceNotFound);
            }
            if (await ExistsAsync(connection, transaction, input, cancellationToken) && !SameKey(key, input))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<MantenimientoVehiculoDto>.Failure(VehiculoErrors.MaintenanceDuplicate);
            }

            await connection.ExecuteAsync(new CommandDefinition("""
                UPDATE dbo.vehdbfaceites
                SET codmod = @NewCodMod, anoveh = @NewAnoVeh, anofin = @NewAnoFin,
                    codpro = @NewCodPro, canpro = @NewCanPro, coddep = @NewCodDep
                WHERE codmod = @CodMod AND anoveh = @AnoVeh AND anofin = @AnoFin
                  AND codpro = @CodPro AND coddep = @CodDep;
                """, new
            {
                key.CodMod,
                key.AnoVeh,
                key.AnoFin,
                key.CodPro,
                key.CodDep,
                NewCodMod = input.CodMod,
                NewAnoVeh = input.AnoVeh,
                NewAnoFin = input.AnoFin,
                NewCodPro = input.CodPro,
                NewCanPro = input.CanPro,
                NewCodDep = input.CodDep
            }, transaction, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            return Result<MantenimientoVehiculoDto>.Success(new MantenimientoVehiculoDto
            {
                CodMod = input.CodMod, AnoVeh = input.AnoVeh, AnoFin = input.AnoFin,
                CodPro = input.CodPro, CanPro = input.CanPro, CodDep = input.CodDep,
                Categoria = CategoryForDepartment(input.CodDep)
            });
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result> DeleteAsync(MantenimientoVehiculoKey key, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition("""
            DELETE FROM dbo.vehdbfaceites
            WHERE codmod = @CodMod AND anoveh = @AnoVeh AND anofin = @AnoFin
              AND codpro = @CodPro AND coddep = @CodDep;
            """, key, cancellationToken: cancellationToken));
        return affected > 0 ? Result.Success() : Result.Failure(VehiculoErrors.MaintenanceNotFound);
    }

    private const string CategoryWhere = """
        ((@Category = N'aceite' AND a.coddep = 1)
         OR (@Category = N'filtro-aceite' AND a.coddep = 2)
         OR (@Category = N'filtros' AND a.coddep IN (3, 4, 5, 21, 22, 26, 27, 29)))
        """;

    private static string NormalizeCategory(string category) => category.Trim().ToLowerInvariant() switch
    {
        "aceite" or "aceites" => "aceite",
        "filtro-aceite" or "filtroaceite" => "filtro-aceite",
        "filtro" or "filtros" => "filtros",
        _ => category.Trim().ToLowerInvariant()
    };

    private static string CategoryForDepartment(int departmentId) => departmentId switch
    {
        1 => "aceite",
        2 => "filtro-aceite",
        _ => "filtros"
    };

    private static bool SameKey(MantenimientoVehiculoKey key, MantenimientoVehiculoInput input) =>
        key.CodMod == input.CodMod && key.AnoVeh == input.AnoVeh && key.AnoFin == input.AnoFin &&
        key.CodPro == input.CodPro && key.CodDep == input.CodDep;

    private static async Task<bool> ExistsAsync(System.Data.Common.DbConnection connection, System.Data.Common.DbTransaction transaction, MantenimientoVehiculoKey key, CancellationToken cancellationToken) =>
        await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM dbo.vehdbfaceites
                WHERE codmod = @CodMod AND anoveh = @AnoVeh AND anofin = @AnoFin
                  AND codpro = @CodPro AND coddep = @CodDep)
            THEN 1 ELSE 0 END;
            """, key, transaction, cancellationToken: cancellationToken)) > 0;

    private static Task<bool> ExistsAsync(System.Data.Common.DbConnection connection, System.Data.Common.DbTransaction transaction, MantenimientoVehiculoInput input, CancellationToken cancellationToken) =>
        ExistsAsync(connection, transaction, new MantenimientoVehiculoKey
        {
            CodMod = input.CodMod, AnoVeh = input.AnoVeh, AnoFin = input.AnoFin, CodPro = input.CodPro, CodDep = input.CodDep
        }, cancellationToken);

    private static async Task<bool> ReferencesAreValidAsync(System.Data.Common.DbConnection connection, System.Data.Common.DbTransaction transaction, MantenimientoVehiculoInput input, CancellationToken cancellationToken) =>
        await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.vehdbfmodelos WHERE codmod = @CodMod AND nulo = 0)
                AND EXISTS (SELECT 1 FROM Duke_Comun.dbo.InvdbfProductos WHERE codpro = @CodPro AND coddep = @CodDep AND nulo = 0)
                AND EXISTS (SELECT 1 FROM Duke_Comun.dbo.invdbfdepartamentos WHERE coddep = @CodDep AND nulo = 0)
                THEN 1 ELSE 0 END;
            """, input, transaction, cancellationToken: cancellationToken)) == 1;

    private static DukeERP.Domain.Common.Errors.Error? Validate(MantenimientoVehiculoInput input)
    {
        if (input.AnoVeh is < 1900 or > 2100 || input.AnoFin is < 1900 or > 2100 || input.AnoVeh > input.AnoFin) return VehiculoErrors.MaintenanceInvalidYearRange;
        if (input.CanPro <= 0) return VehiculoErrors.MaintenanceInvalidQuantity;
        if (input.CodMod <= 0 || input.CodPro <= 0 || !IsSupportedDepartment(input.CodDep)) return VehiculoErrors.MaintenanceInvalidCategory;
        return null;
    }

    private static bool IsSupportedDepartment(int departmentId) => departmentId == 1 || departmentId == 2 || FilterDepartments.Contains(departmentId);
}
