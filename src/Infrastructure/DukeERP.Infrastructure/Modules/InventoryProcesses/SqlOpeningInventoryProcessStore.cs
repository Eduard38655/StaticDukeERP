using System.Data;
using System.Data.Common;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;

namespace DukeERP.Infrastructure.Modules.InventoryProcesses;

/// <summary>Inventario inicial: tablas compartidas Duke_comun.dbo.Invdbfinventarioinicial/Invdbfdetinventarioinicial.</summary>
public sealed class SqlOpeningInventoryProcessStore(ISqlConnectionFactory connectionFactory) : IOpeningInventoryProcessStore
{
    private const int TimeoutSeconds = 60;
    private const string LockResource = "DukeERP:opening-inventory";

    public async Task<IReadOnlyDictionary<int, decimal>> GetStocksAsync(IReadOnlyCollection<int> productIds, int warehouseId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(productIds);
        if (productIds.Count == 0) return new Dictionary<int, decimal>();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await ReadStocksAsync(connection, null, productIds, warehouseId, false, cancellationToken);
    }

    public async Task<StoredOpening?> GetOpeningAsync(string number, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await ReadOpeningAsync(connection, null, number, false, cancellationToken);
    }

    public async Task<Result<OpeningProcessed>> ProcessAsync(string number, ProcessActor actor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var committed = false;
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, LockResource, cancellationToken);
            var opening = await ReadOpeningAsync(connection, transaction, number, true, cancellationToken);
            if (opening is null) return Result<OpeningProcessed>.Failure(Error.NotFound("OpeningInventory.NotFound", "No se encontró el inventario inicial."));
            if (opening.HeaderCount > 1) return Result<OpeningProcessed>.Failure(Error.Conflict("OpeningInventory.AmbiguousNumber", "El número identifica más de un inventario inicial."));
            if (OpeningInventoryRules.LockReason(opening) is { } locked) return Result<OpeningProcessed>.Failure(Error.Conflict("OpeningInventory.NotProcessable", locked));
            if (opening.Lines.Count == 0) return Result<OpeningProcessed>.Failure(Error.Conflict("OpeningInventory.Empty", "El inventario inicial no tiene renglones."));
            if (opening.WarehouseId is < 1 or > 255) return Result<OpeningProcessed>.Failure(Error.Conflict("OpeningInventory.InvalidWarehouse", "El almacén del documento no es válido."));

            var productIds = opening.Lines.Select(line => line.ProductId).Distinct().ToArray();
            var stocks = await ReadStocksAsync(connection, transaction, productIds, opening.WarehouseId, true, cancellationToken);
            var baseUnits = (await connection.QueryAsync<(int ProductId, int UnitId)>(new CommandDefinition(
                "SELECT codpro, ISNULL(coduni, 0) FROM Duke_comun.dbo.InvdbfProductos WHERE codpro IN @Ids;",
                new { Ids = productIds }, transaction, TimeoutSeconds, cancellationToken: cancellationToken)))
                .GroupBy(row => row.ProductId).ToDictionary(group => group.Key, group => group.First().UnitId);
            var movements = OpeningInventoryRules.Movements(opening.Lines, stocks, baseUnits);
            var branch = opening.BranchId is > 0 and <= 255 ? opening.BranchId.Value : actor.Branch;
            foreach (var (isEntry, group) in new[] { (true, movements.Where(item => item.IsEntry).ToArray()), (false, movements.Where(item => !item.IsEntry).ToArray()) })
            {
                if (group.Length == 0) continue;
                var parameters = new DynamicParameters();
                parameters.Add("cDetalle_xml", OpeningInventoryRules.RegistryXml(group), DbType.Xml);
                parameters.Add("cnumero_documento", opening.Number, DbType.AnsiString, size: 10);
                parameters.Add("cfecha", opening.Date.ToDateTime(TimeOnly.MinValue), DbType.DateTime);
                parameters.Add("cDescripcion", OpeningInventoryRules.MovementType, DbType.AnsiString, size: 100);
                parameters.Add("nAlmacen", (short)opening.WarehouseId, DbType.Int16);
                parameters.Add("nSucursal", (short)branch, DbType.Int16);
                parameters.Add("cTipoDocumento", OpeningInventoryRules.MovementType, DbType.AnsiString, size: 20);
                parameters.Add("Entrada_salida", (byte)(isEntry ? 1 : 2), DbType.Byte);
                var rows = await ProcedureResultReader.ReadAllAsync(connection, new CommandDefinition("dbo.pa_inv_registros", parameters,
                    transaction, TimeoutSeconds, CommandType.StoredProcedure, cancellationToken: cancellationToken), cancellationToken);
                if (rows.Any(row => ProcedureResultReader.Text(row, "cErrorNumber") is not null)) return Failed();
                if (transaction.Connection is null) return Failed();
            }
            // No existe procedimiento legacy de cierre: escritura directa acotada, en la misma transacción y bajo applock.
            var updated = await connection.ExecuteAsync(new CommandDefinition("""
                UPDATE Duke_comun.dbo.Invdbfinventarioinicial SET Procesado = GETDATE()
                WHERE Numero = @Number AND Nulo = 0 AND (Procesado IS NULL OR Procesado <= '19000101');
                """, new { opening.Number }, transaction, TimeoutSeconds, cancellationToken: cancellationToken));
            if (updated != 1) return Failed();
            await transaction.CommitAsync(cancellationToken);
            committed = true;
            return Result<OpeningProcessed>.Success(new(opening.Number, movements.Count(item => item.IsEntry), movements.Count(item => !item.IsEntry)));
        }
        catch (SqlException)
        {
            return Failed();
        }
        finally
        {
            if (!committed && transaction.Connection is not null)
            {
                try { await transaction.RollbackAsync(CancellationToken.None); }
                catch (InvalidOperationException) { /* Rollback interno del SP. */ }
                catch (DbException) { /* La conexión fallida se libera. */ }
            }
        }
    }

    private static Result<OpeningProcessed> Failed() => Result<OpeningProcessed>.Failure(Error.Failure("OpeningInventory.ProcedureFailed",
        "No se pudo procesar el inventario inicial; no se guardaron cambios."));

    private static async Task<StoredOpening?> ReadOpeningAsync(DbConnection connection, DbTransaction? transaction, string number, bool lockRows, CancellationToken cancellationToken)
    {
        var headerLock = lockRows ? "WITH (UPDLOCK, HOLDLOCK)" : "";
        var detailLock = lockRows ? "WITH (HOLDLOCK)" : "";
        using var results = await connection.QueryMultipleAsync(new CommandDefinition($"""
            SELECT TOP (2) RTRIM(h.Numero) AS Number, h.Fecha AS Date, ISNULL(h.Codalm, 0) AS WarehouseId, h.sucursal AS BranchId,
                COALESCE(h.Refreg, '') AS Reference, ISNULL(h.Nulo, 0) AS RawStatus,
                CAST(CASE WHEN h.Procesado > '19000101' THEN 1 ELSE 0 END AS bit) AS Processed, COALESCE(LTRIM(RTRIM(h.codtra)), '') AS AccountingEntry
            FROM Duke_comun.dbo.Invdbfinventarioinicial h {headerLock} WHERE h.Numero = @Number;
            SELECT d.Orden AS Position, d.Codpro AS ProductId, d.Coduni AS UnitId,
                COALESCE(LTRIM(RTRIM(p.despro)), CONVERT(nvarchar(20), d.Codpro)) AS Description,
                COALESCE(LTRIM(RTRIM(u.desuni)), CONVERT(nvarchar(20), d.Coduni)) AS UnitName,
                d.Canpro AS Quantity, d.Canant AS PreviousQuantity, d.Conpro AS Factor, d.conant AS PreviousFactor,
                CONVERT(decimal(18,6), d.Costo) AS Cost
            FROM Duke_comun.dbo.Invdbfdetinventarioinicial d {detailLock}
            LEFT JOIN Duke_comun.dbo.InvdbfProductos p ON p.codpro = d.Codpro
            LEFT JOIN Duke_comun.dbo.invdbfunidades u ON u.coduni = d.Coduni
            WHERE d.Numero = @Number ORDER BY d.Orden, d.Codpro;
            """, new { Number = number }, transaction, TimeoutSeconds, cancellationToken: cancellationToken));
        var headers = (await results.ReadAsync<OpeningRow>()).AsList();
        var lines = (await results.ReadAsync<OpeningLine>()).AsList();
        if (headers.Count == 0) return null;
        var h = headers[0];
        return new(h.Number, DateOnly.FromDateTime(h.Date), h.WarehouseId, h.BranchId, h.Reference, h.RawStatus, h.Processed,
            h.AccountingEntry, lines, headers.Count);
    }

    private static async Task<IReadOnlyDictionary<int, decimal>> ReadStocksAsync(DbConnection connection, DbTransaction? transaction,
        IReadOnlyCollection<int> productIds, int warehouseId, bool lockRows, CancellationToken cancellationToken)
    {
        // pa_inv_registros acumula sobre el último registro (TOP 1 ORDER BY registro DESC) por producto/almacén.
        var hint = lockRows ? "WITH (UPDLOCK, HOLDLOCK)" : "";
        var rows = await connection.QueryAsync<(int ProductId, decimal Stock)>(new CommandDefinition($"""
            SELECT r.codigo_producto, CONVERT(decimal(18,6), ISNULL(r.acumulado, 0))
            FROM Duke_comun.dbo.invdbfregistros r {hint}
            WHERE r.almacen = @WarehouseId AND r.codigo_producto IN @Ids
                AND r.registro = (SELECT MAX(x.registro) FROM Duke_comun.dbo.invdbfregistros x {hint}
                                  WHERE x.codigo_producto = r.codigo_producto AND x.almacen = @WarehouseId);
            """, new { WarehouseId = warehouseId, Ids = productIds.ToArray() }, transaction, TimeoutSeconds, cancellationToken: cancellationToken));
        return rows.GroupBy(row => row.ProductId).ToDictionary(group => group.Key, group => group.First().Stock);
    }

    private sealed record OpeningRow
    {
        public string Number { get; init; } = "";
        public DateTime Date { get; init; }
        public int WarehouseId { get; init; }
        public int? BranchId { get; init; }
        public string Reference { get; init; } = "";
        public int RawStatus { get; init; }
        public bool Processed { get; init; }
        public string AccountingEntry { get; init; } = "";
    }
}
