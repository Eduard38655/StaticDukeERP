using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.PreInvoices;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Entities;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Vehiculos;

public sealed class VehiculoQueries : IVehiculoQueries
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public VehiculoQueries(ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    private const string Select = """
        v.codveh AS CodVeh,
        v.plaveh AS PlaVeh,
        v.codmar AS CodMar,
        v.codmod AS CodMod,
        v.codcol AS CodCol,
        v.anoveh AS AnoVeh,
        v.codcli AS CodCli,
        v.nulo AS Nulo,
        v.desveh AS DesVeh,
        v.kmscam AS KmsCam,
        v.tiecam AS TieCam,
        v.tipcam AS TipCam,
        v.alerta AS Alerta,
        COALESCE(ma.desmar, N'') AS DesMar,
        COALESCE(mo.desmod, N'') AS DesMod,
        COALESCE(co.descol, N'') AS DesCol,
        COALESCE(cl.nomcli, N'') AS NomCli
        """;

    private const string Joins = """
        FROM dbo.vehdbfvehiculos AS v
        LEFT JOIN dbo.vehdbfmarcas AS ma ON ma.codmar = v.codmar
        LEFT JOIN dbo.vehdbfmodelos AS mo ON mo.codmar = v.codmar AND mo.codmod = v.codmod
        LEFT JOIN dbo.vehdbfcolor AS co ON co.codcol = v.codcol
        LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS cl ON cl.codcli = v.codcli
        """;

    public async Task<PagedResult<VehiculoDto>> GetAllAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var matchingIds = normalizedSearch is null
            ? (await connection.QueryAsync<int>(new CommandDefinition(
                "SELECT codveh FROM dbo.vehdbfvehiculos WHERE nulo = 0;",
                cancellationToken: cancellationToken))).AsList()
            : await GetMatchingIdsAsync(connection, normalizedSearch, cancellationToken);

        // La tabla heredada es un heap sin índices. Ordenar únicamente los códigos
        // fuera de SQL evita un sort completo de las filas anchas y mantiene una
        // paginación determinista sin modificar el esquema de la base de datos.
        matchingIds.Sort();

        var totalItems = matchingIds.Count;
        var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);
        var offset = (long)(page - 1) * pageSize;
        if (offset >= totalItems)
        {
            return new PagedResult<VehiculoDto>([], page, pageSize, totalItems, totalPages);
        }

        var pageIds = matchingIds.Skip((int)offset).Take(pageSize).ToArray();
        var sql = $"SELECT {Select} {Joins} WHERE v.codveh IN @VehicleIds ORDER BY v.codveh;";
        var items = (await connection.QueryAsync<VehiculoDto>(new CommandDefinition(
            sql,
            new { VehicleIds = pageIds },
            cancellationToken: cancellationToken))).AsList();

        return new PagedResult<VehiculoDto>(items, page, pageSize, totalItems, totalPages);
    }

    private static async Task<List<int>> GetMatchingIdsAsync(
        System.Data.Common.DbConnection connection,
        string search,
        CancellationToken cancellationToken)
    {
        const string query = """
            SELECT DISTINCT v.codveh
            FROM dbo.vehdbfvehiculos AS v
            LEFT JOIN dbo.vehdbfmarcas AS ma ON ma.codmar = v.codmar
            LEFT JOIN dbo.vehdbfmodelos AS mo
                ON mo.codmar = v.codmar AND mo.codmod = v.codmod
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS cl ON cl.codcli = v.codcli
            WHERE v.nulo = 0
              AND (
                  v.plaveh COLLATE Latin1_General_100_CI_AI LIKE @Pattern
                  OR v.desveh COLLATE Latin1_General_100_CI_AI LIKE @Pattern
                  OR ma.desmar COLLATE Latin1_General_100_CI_AI LIKE @Pattern
                  OR mo.desmod COLLATE Latin1_General_100_CI_AI LIKE @Pattern
                  OR cl.nomcli COLLATE Latin1_General_100_CI_AI LIKE @Pattern
                  OR CONVERT(nvarchar(20), v.codveh) LIKE @Pattern
              );
            """;

        try
        {
            return (await connection.QueryAsync<int>(new CommandDefinition(
                query,
                new { Pattern = $"%{search}%" },
                cancellationToken: cancellationToken))).AsList();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // El usuario siguió escribiendo o cerró el selector antes de que terminara
            // la consulta. Es una búsqueda descartada, no un error del servidor.
            return [];
        }
    }

    public async Task<VehiculoDto?> GetByIdAsync(int vehicleId, CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT {Select} {Joins} WHERE v.codveh = @VehicleId;";
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<VehiculoDto>(new CommandDefinition(
            sql, new { VehicleId = vehicleId }, cancellationToken: cancellationToken));
    }

    public async Task<Result<VehiculoDto>> CreateAsync(Vehiculo vehicle, CancellationToken cancellationToken = default)
    {
        var error = Validate(vehicle);
        if (error is not null) return Result<VehiculoDto>.Failure(error);

        var plate = vehicle.PlaVeh.Trim().ToUpperInvariant();
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfvehiculos:write",
                cancellationToken);

            if (!await ReferencesAreValidAsync(connection, transaction, vehicle, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<VehiculoDto>.Failure(VehiculoErrors.InvalidReference);
            }

            var duplicate = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.vehdbfvehiculos WHERE nulo = 0 AND UPPER(LTRIM(RTRIM(plaveh))) = @Plate) THEN 1 ELSE 0 END;",
                new { Plate = plate }, transaction, cancellationToken: cancellationToken)) > 0;
            if (duplicate)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<VehiculoDto>.Failure(VehiculoErrors.DuplicatePlate);
            }

            var vehicleId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT ISNULL(MAX(codveh), 0) + 1 FROM dbo.vehdbfvehiculos;",
                transaction: transaction, cancellationToken: cancellationToken));

            await connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.vehdbfvehiculos
                    (codveh, plaveh, codmar, codmod, codcol, anoveh, codcli, nulo, desveh, kmscam, tiecam, tipcam, alerta)
                VALUES
                    (@CodVeh, @PlaVeh, @CodMar, @CodMod, @CodCol, @AnoVeh, @CodCli, @Nulo, @DesVeh, @KmsCam, @TieCam, @TipCam, @Alerta);
                """, new
            {
                CodVeh = vehicleId,
                PlaVeh = plate,
                vehicle.CodMar,
                vehicle.CodMod,
                vehicle.CodCol,
                vehicle.AnoVeh,
                vehicle.CodCli,
                Nulo = 0,
                DesVeh = vehicle.DesVeh.Trim(),
                vehicle.KmsCam,
                vehicle.TieCam,
                vehicle.TipCam,
                vehicle.Alerta
            }, transaction, cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<VehiculoDto>.Success(ToDto(vehicle, vehicleId, plate, 0));
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result<VehiculoDto>> UpdateAsync(int vehicleId, Vehiculo vehicle, CancellationToken cancellationToken = default)
    {
        var error = Validate(vehicle);
        if (error is not null) return Result<VehiculoDto>.Failure(error);

        var plate = vehicle.PlaVeh.Trim().ToUpperInvariant();
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:vehdbfvehiculos:write",
                cancellationToken);

            var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.vehdbfvehiculos WHERE codveh = @VehicleId) THEN 1 ELSE 0 END;",
                new { VehicleId = vehicleId }, transaction, cancellationToken: cancellationToken)) > 0;
            if (!exists)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<VehiculoDto>.Failure(VehiculoErrors.NotFound(vehicleId));
            }

            if (!await ReferencesAreValidAsync(connection, transaction, vehicle, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<VehiculoDto>.Failure(VehiculoErrors.InvalidReference);
            }

            var duplicate = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(1)
                FROM dbo.vehdbfvehiculos
                WHERE codveh <> @VehicleId AND nulo = 0
                  AND UPPER(LTRIM(RTRIM(plaveh))) = @Plate;
                """, new { VehicleId = vehicleId, Plate = plate }, transaction, cancellationToken: cancellationToken)) > 0;
            if (duplicate && vehicle.Nulo == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<VehiculoDto>.Failure(VehiculoErrors.DuplicatePlate);
            }

            await connection.ExecuteAsync(new CommandDefinition("""
                UPDATE dbo.vehdbfvehiculos
                SET plaveh = @PlaVeh, codmar = @CodMar, codmod = @CodMod, codcol = @CodCol,
                    anoveh = @AnoVeh, codcli = @CodCli, nulo = @Nulo, desveh = @DesVeh,
                    kmscam = @KmsCam, tiecam = @TieCam, tipcam = @TipCam, alerta = @Alerta
                WHERE codveh = @CodVeh;
                """, new
            {
                CodVeh = vehicleId,
                PlaVeh = plate,
                vehicle.CodMar,
                vehicle.CodMod,
                vehicle.CodCol,
                vehicle.AnoVeh,
                vehicle.CodCli,
                vehicle.Nulo,
                DesVeh = vehicle.DesVeh.Trim(),
                vehicle.KmsCam,
                vehicle.TieCam,
                vehicle.TipCam,
                vehicle.Alerta
            }, transaction, cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return Result<VehiculoDto>.Success(ToDto(vehicle, vehicleId, plate, vehicle.Nulo));
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Result> DeleteAsync(int vehicleId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.vehdbfvehiculos SET nulo = 1 WHERE codveh = @VehicleId AND nulo = 0;",
            new { VehicleId = vehicleId }, cancellationToken: cancellationToken));
        return affected > 0 ? Result.Success() : Result.Failure(VehiculoErrors.NotFound(vehicleId));
    }

    private static async Task<bool> ReferencesAreValidAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction transaction,
        Vehiculo vehicle,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.vehdbfmarcas WHERE codmar = @CodMar AND nulo = 0)
                AND EXISTS (SELECT 1 FROM dbo.vehdbfmodelos WHERE codmar = @CodMar AND codmod = @CodMod AND nulo = 0)
                AND EXISTS (SELECT 1 FROM dbo.vehdbfcolor WHERE codcol = @CodCol AND nulo = 0)
                AND EXISTS (SELECT 1 FROM Duke_Comun.dbo.cxcdbfclientes WHERE codcli = @CodCli AND nulo = 0)
                THEN 1 ELSE 0 END;
            """;
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, vehicle, transaction, cancellationToken: cancellationToken)) == 1;
    }

    private static Error? Validate(Vehiculo vehicle)
    {
        if (string.IsNullOrWhiteSpace(vehicle.PlaVeh)) return VehiculoErrors.PlateRequired;
        if (vehicle.PlaVeh.Trim().Length > 10) return VehiculoErrors.PlateTooLong;
        if (vehicle.DesVeh.Trim().Length > 140) return VehiculoErrors.DescriptionTooLong;
        if (vehicle.CodMar <= 0 || vehicle.CodMod <= 0 || vehicle.CodCol <= 0 || vehicle.CodCli <= 0) return VehiculoErrors.InvalidReference;
        if (vehicle.AnoVeh is < 1900 or > 2100) return VehiculoErrors.InvalidYear;
        if (vehicle.Nulo is not 0 and not 1) return VehiculoErrors.InvalidStatus;
        if (vehicle.KmsCam < 0 || vehicle.TieCam < 0 || vehicle.TipCam < 0 || vehicle.Alerta < 0) return VehiculoErrors.InvalidNumber;
        // El legacy guarda en kmscam/tiecam el código de las listas «Cambios cada» y «Tiempo» (0 = sin definir).
        if ((vehicle.KmsCam != 0 && !OilChangeSchedule.IsValidIntervalCode(vehicle.KmsCam)) ||
            (vehicle.TieCam != 0 && !OilChangeSchedule.IsValidTimeCode(vehicle.TieCam)))
            return VehiculoErrors.InvalidChangeSchedule;
        return null;
    }

    private static VehiculoDto ToDto(Vehiculo vehicle, int id, string plate, int status) => new()
    {
        CodVeh = id, PlaVeh = plate, CodMar = vehicle.CodMar, CodMod = vehicle.CodMod, CodCol = vehicle.CodCol,
        AnoVeh = vehicle.AnoVeh, CodCli = vehicle.CodCli, Nulo = status, DesVeh = vehicle.DesVeh.Trim(),
        KmsCam = vehicle.KmsCam, TieCam = vehicle.TieCam, TipCam = vehicle.TipCam, Alerta = vehicle.Alerta
    };
}
