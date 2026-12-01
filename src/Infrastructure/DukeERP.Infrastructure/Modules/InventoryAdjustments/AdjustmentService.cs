using System.Data;
using System.Data.Common;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.InventoryAdjustments;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.InventoryAdjustments;
using DukeERP.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;

namespace DukeERP.Infrastructure.Modules.InventoryAdjustments;

public sealed class AdjustmentService(
    ISqlConnectionFactory connectionFactory,
    IOperationalContextAccessor contextAccessor,
    AdjustmentSettings settings) : IAdjustmentService
{
    private const string HeaderSelect = """
        SELECT LTRIM(RTRIM(v.numaju)) AS Number, v.fecaju AS Date,
            v.codaju AS TypeId, LTRIM(RTRIM(v.destip)) AS TypeName, v.funtip AS Direction,
            ISNULL(a.codalm, 0) AS WarehouseId, COALESCE(LTRIM(RTRIM(w.desalm)), '') AS WarehouseName,
            ISNULL(a.Sucursal, 0) AS Branch, LTRIM(RTRIM(v.comaju)) AS Comment,
            LTRIM(RTRIM(v.refaju)) AS Reference, v.totaju AS Total,
            CAST(CASE WHEN v.nulo <> 0 THEN 1 ELSE 0 END AS bit) AS IsCanceled,
            CASE WHEN v.nulo <> 0 THEN v.feccan END AS CancellationDate,
            LTRIM(RTRIM(v.notcan)) AS CancellationReason
        FROM dbo.view_inv_ajustes v
        INNER JOIN dbo.invdbfajustes a ON a.numaju = v.numaju
        LEFT JOIN dbo.View_invdbfalmacenes w ON w.codalm = a.codalm
        """;

    public async Task<AdjustmentOptions> GetOptionsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var types = (await connection.QueryAsync<AdjustmentType>(new CommandDefinition(
            "SELECT codtip AS Id, LTRIM(RTRIM(destip)) AS Name, funtip AS Direction FROM dbo.invdbftipos WHERE codtip IN (2,3,4) AND nulo = 0 ORDER BY codtip;",
            cancellationToken: cancellationToken))).AsList();
        var warehouses = (await connection.QueryAsync<AdjustmentChoice>(new CommandDefinition(
            "SELECT codalm AS Id, LTRIM(RTRIM(desalm)) AS Name FROM dbo.View_invdbfalmacenes WHERE nulo = 0 AND codalm BETWEEN 1 AND 255 ORDER BY codalm;",
            cancellationToken: cancellationToken))).AsList();
        return new(types, warehouses, await CanCancelAsync(connection, null, cancellationToken));
    }

    public async Task<IReadOnlyList<AdjustmentProduct>> GetProductsAsync(
        string? search, int warehouseId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<AdjustmentProduct>(new CommandDefinition("""
            SELECT TOP (50) p.codpro AS Id, LTRIM(RTRIM(p.despro)) AS Name,
                COALESCE(LTRIM(RTRIM(p.refpro)), '') AS Reference,
                COALESCE(LTRIM(RTRIM(p.barpro)), '') AS Barcode,
                ISNULL(s.acumulado, 0) AS Stock
            FROM Duke_comun.dbo.InvdbfProductos p
            LEFT JOIN dbo.View_inv_productos_almacen s ON s.codigo_producto = p.codpro AND s.almacen = @WarehouseId
            WHERE p.nulo = 0 AND (@Search IS NULL OR p.despro LIKE '%' + @Search + '%'
                OR p.refpro LIKE '%' + @Search + '%' OR p.barpro LIKE '%' + @Search + '%'
                OR CONVERT(varchar(20), p.codpro) = @Search)
            ORDER BY p.despro, p.codpro;
            """, new { Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(), WarehouseId = warehouseId },
            cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<AdjustmentUnit>> GetUnitsAsync(int productId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<AdjustmentUnit>(new CommandDefinition("""
            SELECT u.coduni AS Id, LTRIM(RTRIM(u.desuni)) AS Name,
                LTRIM(RTRIM(u.abruni)) AS Abbreviation, u.conuni AS Factor, u.cospro AS Cost
            FROM dbo.view_inv_productos_Unidades u
            INNER JOIN Duke_comun.dbo.InvdbfProductos p ON p.codpro = u.codpro
            INNER JOIN Duke_comun.dbo.invdbfunidades m ON m.coduni = u.coduni
            WHERE u.codpro = @ProductId AND u.nulo = 0 AND p.nulo = 0 AND m.nulo = 0 AND u.conuni = 1
            ORDER BY u.coduni;
            """, new { ProductId = productId }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<PagedResult<AdjustmentSummary>> GetAllAsync(AdjustmentFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var page = Math.Clamp(filter.Page, 1, 1_000_000);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        const string where = """
            WHERE (@Search IS NULL OR v.numaju LIKE '%' + @Search + '%' OR v.comaju LIKE '%' + @Search + '%' OR v.refaju LIKE '%' + @Search + '%')
                AND (@From IS NULL OR v.fecaju >= @From)
                AND (@To IS NULL OR CONVERT(date, v.fecaju) <= @To)
                AND (@TypeId IS NULL OR v.codaju = @TypeId)
                AND (@WarehouseId IS NULL OR a.codalm = @WarehouseId)
                AND (@IsCanceled IS NULL OR CASE WHEN v.nulo <> 0 THEN 1 ELSE 0 END = @IsCanceled)
            """;
        var parameters = new
        {
            Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim(),
            From = filter.From?.Date, To = filter.To?.Date,
            filter.TypeId, filter.WarehouseId, filter.IsCanceled, Offset = (page - 1) * pageSize, PageSize = pageSize
        };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var count = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM dbo.view_inv_ajustes v INNER JOIN dbo.invdbfajustes a ON a.numaju = v.numaju " + where,
            parameters, cancellationToken: cancellationToken));
        var items = (await connection.QueryAsync<AdjustmentSummary>(new CommandDefinition(
            HeaderSelect + "\n" + where + " ORDER BY v.fecaju DESC, v.numaju DESC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;",
            parameters, cancellationToken: cancellationToken))).AsList();
        return new(items, page, pageSize, count, (int)Math.Ceiling(count / (double)pageSize));
    }

    public async Task<AdjustmentDocument?> GetByIdAsync(string number, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var header = await connection.QuerySingleOrDefaultAsync<AdjustmentSummary>(new CommandDefinition(
            HeaderSelect + " WHERE v.numaju = @Number;", new { Number = number.Trim() }, cancellationToken: cancellationToken));
        if (header is null) return null;
        // The verified detail view uses INNER JOINs and can hide historical lines whose masters were removed.
        // Preserve every stored line and use LEFT JOINs for its display labels instead.
        var lines = (await connection.QueryAsync<AdjustmentLine>(new CommandDefinition("""
            SELECT d.numord AS [Order], d.codpro AS ProductId, d.coduni AS UnitId,
                COALESCE(LTRIM(RTRIM(p.despro)), CONVERT(nvarchar(20), d.codpro)) AS Description,
                COALESCE(LTRIM(RTRIM(u.abruni)), CONVERT(nvarchar(20), d.coduni)) AS Unit,
                d.canven AS Quantity, d.preven AS UnitPrice, d.monimp AS Amount, ISNULL(d.conuni, 0) AS Factor
            FROM dbo.invdbfdetajustes d
            LEFT JOIN Duke_comun.dbo.InvdbfProductos p ON p.codpro = d.codpro
            LEFT JOIN Duke_comun.dbo.invdbfunidades u ON u.coduni = d.coduni
            WHERE d.numaju = @Number ORDER BY d.numord;
            """, new { Number = number.Trim() }, cancellationToken: cancellationToken))).AsList();
        return new(header, lines);
    }

    public async Task<Result<AdjustmentCreated>> CreateAsync(CreateAdjustmentCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!ValidCommand(command)) return Result<AdjustmentCreated>.Failure(AdjustmentErrors.InvalidRequest);
        var context = contextAccessor.GetContext();
        if (!context.IsSuccess || context.Value is null || !context.Value.Validado ||
            !int.TryParse(context.Value.Usuario, out var userId) || userId is <= 0 or > short.MaxValue ||
            !int.TryParse(context.Value.Sucursal, out var branch) || branch is <= 0 or > byte.MaxValue)
            return Result<AdjustmentCreated>.Failure(AdjustmentErrors.InvalidContext);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            var direction = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
                "SELECT funtip FROM dbo.invdbftipos WITH (HOLDLOCK) WHERE codtip = @TypeId AND codtip IN (2,3,4) AND nulo = 0;",
                new { command.TypeId }, transaction, cancellationToken: cancellationToken));
            var warehouse = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM Duke_comun.dbo.invdbfalmacenes WITH (HOLDLOCK) WHERE codalm = @WarehouseId AND nulo = 0;",
                new { command.WarehouseId }, transaction, cancellationToken: cancellationToken));
            // The verified legacy procedure generates sequence 10 for branch 1 regardless of the document branch.
            var sequence = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM dbo.Invdbfsecuencias WITH (UPDLOCK, HOLDLOCK) WHERE numero = 10 AND sucursal = 1 AND ultsec BETWEEN 0 AND 999999998;",
                transaction: transaction, cancellationToken: cancellationToken));
            if (direction is not (1 or 2) || warehouse != 1 || sequence != 1)
                return Result<AdjustmentCreated>.Failure(AdjustmentErrors.InvalidCatalog);

            foreach (var line in command.Lines)
            {
                var valid = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(*) FROM Duke_comun.dbo.invdbfproductosunidad u WITH (HOLDLOCK)
                    INNER JOIN Duke_comun.dbo.InvdbfProductos p WITH (HOLDLOCK) ON p.codpro = u.codpro
                    INNER JOIN Duke_comun.dbo.invdbfunidades m WITH (HOLDLOCK) ON m.coduni = u.coduni
                    WHERE u.codpro = @ProductId AND u.coduni = @UnitId AND u.conuni = 1
                        AND u.nulo = 0 AND p.nulo = 0 AND m.nulo = 0;
                    """, line, transaction, cancellationToken: cancellationToken));
                if (valid != 1) return Result<AdjustmentCreated>.Failure(AdjustmentErrors.InvalidCatalog);
            }

            var before = new Dictionary<int, StockSnapshot>();
            foreach (var group in command.Lines.GroupBy(line => line.ProductId).OrderBy(group => group.Key))
            {
                var snapshot = await LockStockAsync(connection, transaction, group.Key, command.WarehouseId, cancellationToken);
                if (!snapshot.IsUsable) return Result<AdjustmentCreated>.Failure(AdjustmentErrors.StockNeedsReview);
                if (!AdjustmentRules.HasStock(snapshot.Balance, group.Sum(line => line.Quantity), direction == 1))
                    return Result<AdjustmentCreated>.Failure(AdjustmentErrors.InsufficientStock);
                before.Add(group.Key, snapshot);
            }

            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", AdjustmentXml.Build(command, userId, branch, direction.Value), DbType.Xml);
            var result = await ExecuteLegacyAsync(connection, transaction, "dbo.pa_inv_ajustes", parameters, cancellationToken);
            if (result.Error is not null || string.IsNullOrWhiteSpace(result.Number) || result.Number == "0")
                return Result<AdjustmentCreated>.Failure(AdjustmentErrors.ProcedureFailed(result.Error ?? "SQL no confirmó el registro."));
            var total = command.Lines.Sum(line => AdjustmentRules.Round(line.Quantity * line.UnitPrice));
            var saved = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM dbo.invdbfajustes WHERE numaju = @Number AND nulo = 0 AND totaju = @Total;",
                new { result.Number, Total = total }, transaction, cancellationToken: cancellationToken));
            var detailCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM dbo.invdbfdetajustes WHERE numaju = @Number;",
                new { result.Number }, transaction, cancellationToken: cancellationToken));
            if (saved != 1 || detailCount != command.Lines.Count ||
                !await VerifyMovementsAsync(connection, transaction, result.Number!, command.WarehouseId, command.Lines, before, direction.Value, cancellationToken))
                return Result<AdjustmentCreated>.Failure(AdjustmentErrors.ProcedureFailed("El ajuste o sus movimientos no coinciden; se revirtió la operación."));
            await transaction.CommitAsync(cancellationToken);
            return Result<AdjustmentCreated>.Success(new(result.Number!, total));
        }
        catch (SqlException exception)
        {
            return Result<AdjustmentCreated>.Failure(AdjustmentErrors.ProcedureFailed(exception.Message));
        }
        finally
        {
            if (transaction.Connection is not null) await transaction.RollbackAsync(CancellationToken.None);
        }
    }

    public async Task<Result<AdjustmentCanceled>> CancelAsync(string number, CancelAdjustmentCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (string.IsNullOrWhiteSpace(number) || number.Length > 10 || command.Date < new DateTime(1753, 1, 1) ||
            string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Length > 100)
            return Result<AdjustmentCanceled>.Failure(AdjustmentErrors.InvalidRequest);
        if (!settings.CancellationEnabled) return Result<AdjustmentCanceled>.Failure(AdjustmentErrors.CancellationDisabled);
        var context = contextAccessor.GetContext();
        if (!context.IsSuccess || context.Value is null || !context.Value.Validado ||
            !int.TryParse(context.Value.Usuario, out var userId) || userId <= 0 ||
            !int.TryParse(context.Value.Sucursal, out var branch) || branch is <= 0 or > byte.MaxValue)
            return Result<AdjustmentCanceled>.Failure(AdjustmentErrors.InvalidContext);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            if (!await CanCancelAsync(connection, transaction, cancellationToken))
                return Result<AdjustmentCanceled>.Failure(AdjustmentErrors.CancellationDisabled);
            var header = await connection.QuerySingleOrDefaultAsync<CancellationHeader>(new CommandDefinition("""
                SELECT a.nulo AS IsCanceled, a.codalm AS WarehouseId, a.Sucursal AS Branch, t.funtip AS Direction
                FROM dbo.invdbfajustes a WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.invdbftipos t ON t.codtip = a.codaju WHERE a.numaju = @Number;
                """, new { Number = number.Trim() }, transaction, cancellationToken: cancellationToken));
            if (header is null) return Result<AdjustmentCanceled>.Failure(AdjustmentErrors.NotFound(number));
            if (header.IsCanceled != 0) return Result<AdjustmentCanceled>.Failure(AdjustmentErrors.AlreadyCanceled);
            if (header.Branch != branch || header.WarehouseId is <= 0 or > byte.MaxValue || header.Direction is not (1 or 2))
                return Result<AdjustmentCanceled>.Failure(AdjustmentErrors.InvalidContext);
            // Decisión del propietario: se llama dbo.pa_inv_ajustes_cancelacion tal cual. Ese procedimiento revierte
            // inventario con Candev (no Canven) y la misma dirección del ajuste, y registra "CANC. DEV. VENTAS"; por eso
            // la API ya no exige movimientos inversos exactos. Sí bloquea el encabezado y confirma Nulo = 1.
            var lineCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM dbo.invdbfdetajustes WITH (HOLDLOCK) WHERE numaju = @Number;",
                new { Number = number.Trim() }, transaction, cancellationToken: cancellationToken));
            if (lineCount == 0) return Result<AdjustmentCanceled>.Failure(AdjustmentErrors.InvalidRequest);
            var parameters = new DynamicParameters();
            parameters.Add("Numaju", number.Trim(), DbType.AnsiString, size: 10);
            parameters.Add("Notcan", command.Reason.Trim(), DbType.AnsiString, size: 100);
            parameters.Add("Feccan", command.Date.Date, DbType.Date);
            parameters.Add("Usucan", userId, DbType.Int32);
            parameters.Add("Codanu", 0, DbType.Byte); // Verified unused legacy parameter.
            parameters.Add("Sucursal", header.Branch, DbType.Byte);
            var result = await ExecuteLegacyAsync(connection, transaction, "dbo.pa_inv_ajustes_cancelacion", parameters, cancellationToken);
            if (result.Error is not null || result.Number != number.Trim())
                return Result<AdjustmentCanceled>.Failure(AdjustmentErrors.ProcedureFailed(result.Error ?? "SQL no confirmó la cancelación."));
            var saved = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM dbo.invdbfajustes WHERE numaju = @Number AND nulo = 1;",
                new { Number = number.Trim() }, transaction, cancellationToken: cancellationToken));
            if (saved != 1)
                return Result<AdjustmentCanceled>.Failure(AdjustmentErrors.ProcedureFailed("SQL no confirmó la cancelación; se revirtió la operación."));
            await transaction.CommitAsync(cancellationToken);
            return Result<AdjustmentCanceled>.Success(new(number.Trim(), command.Date.Date, command.Reason.Trim()));
        }
        catch (SqlException exception)
        {
            return Result<AdjustmentCanceled>.Failure(AdjustmentErrors.ProcedureFailed(exception.Message));
        }
        finally
        {
            if (transaction.Connection is not null) await transaction.RollbackAsync(CancellationToken.None);
        }
    }

    // Ya no se exige el marcador DukeERP_AdjustmentCancellation_v1: se usa el procedimiento legacy existente tal cual.
    private Task<bool> CanCancelAsync(DbConnection connection, DbTransaction? transaction, CancellationToken cancellationToken)
    {
        _ = connection;
        _ = transaction;
        _ = cancellationToken;
        return Task.FromResult(settings.CancellationEnabled);
    }

    private static bool ValidCommand(CreateAdjustmentCommand command)
    {
        if (command.Date < new DateTime(1753, 1, 1) || command.TypeId is not (2 or 3 or 4) ||
            command.WarehouseId is <= 0 or > byte.MaxValue || string.IsNullOrWhiteSpace(command.Comment) ||
            command.Comment.Length > 100 || command.Reference is null || command.Reference.Length > 15 ||
            command.Lines is null || command.Lines.Count is 0 or > 500 ||
            command.Lines.Any(line => line is null || line.ProductId <= 0 || line.UnitId <= 0 || !AdjustmentRules.IsValidLine(line.Quantity, line.UnitPrice)))
            return false;
        var total = command.Lines.Sum(line => AdjustmentRules.Round(line.Quantity * line.UnitPrice));
        return total > 0 && total <= AdjustmentRules.MaximumValue;
    }

    private static async Task<StockSnapshot> LockStockAsync(DbConnection connection, DbTransaction transaction, int productId, int warehouseId, CancellationToken cancellationToken)
    {
        // HOLDLOCK locks the upper range as well as the current row, including a product with no movements.
        // Writers from legacy clients are therefore serialized by SQL locks, without requiring application-lock cooperation.
        return await connection.QuerySingleOrDefaultAsync<StockSnapshot>(new CommandDefinition("""
            SELECT TOP (1) registro AS Register, acumulado AS Balance,
                CAST(CASE WHEN nulo = 0 AND recalcular = 0 THEN 1 ELSE 0 END AS bit) AS IsUsable
            FROM Duke_comun.dbo.invdbfregistros WITH (UPDLOCK, HOLDLOCK)
            WHERE codigo_producto = @ProductId AND almacen = @WarehouseId ORDER BY registro DESC;
            """, new { ProductId = productId, WarehouseId = warehouseId }, transaction, cancellationToken: cancellationToken))
            ?? new StockSnapshot { IsUsable = true };
    }

    private static async Task<bool> VerifyMovementsAsync(
        DbConnection connection, DbTransaction transaction, string number, int warehouseId,
        IReadOnlyList<AdjustmentLineInput> lines, Dictionary<int, StockSnapshot> before, int direction, CancellationToken cancellationToken)
    {
        foreach (var group in lines.GroupBy(line => line.ProductId))
        {
            var expected = group.Sum(line => line.Quantity) * (direction == 1 ? 1 : -1);
            var movements = (await connection.QueryAsync<MovementCheck>(new CommandDefinition("""
                SELECT cantidad AS Quantity, acumulado AS Balance FROM Duke_comun.dbo.invdbfregistros
                WHERE codigo_producto = @ProductId AND almacen = @WarehouseId AND registro > @Register
                    AND documento = @Number AND nulo = 0 AND recalcular = 0 ORDER BY registro;
                """, new { ProductId = group.Key, WarehouseId = warehouseId, before[group.Key].Register, Number = number },
                transaction, cancellationToken: cancellationToken))).AsList();
            if (movements.Count != group.Count() || movements.Sum(row => row.Quantity) != expected ||
                movements[^1].Balance != before[group.Key].Balance + expected) return false;
        }
        return true;
    }

    private static async Task<ProcedureOutcome> ExecuteLegacyAsync(
        DbConnection connection, DbTransaction transaction, string procedure, DynamicParameters parameters, CancellationToken cancellationToken)
    {
        string? number = null;
        string? error = null;
        using var reader = await connection.QueryMultipleAsync(new CommandDefinition(
            procedure, parameters, transaction, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken));
        while (!reader.IsConsumed)
        {
            foreach (var row in await reader.ReadAsync<ProcedureRow>())
            {
                if (!string.IsNullOrWhiteSpace(row.CErrorMessage)) error = row.CErrorMessage;
                if (!string.IsNullOrWhiteSpace(row.Retorno) && row.Retorno.Trim() != "0") number = row.Retorno.Trim();
            }
        }
        return new(number, error);
    }

    private sealed record StockSnapshot
    {
        public decimal Register { get; init; }
        public decimal Balance { get; init; }
        public bool IsUsable { get; init; }
    }
    private sealed record CancellationHeader(int IsCanceled, int WarehouseId, int Branch, int Direction);
    private sealed record MovementCheck(decimal Quantity, decimal Balance);
    private sealed record ProcedureOutcome(string? Number, string? Error);
    private sealed record ProcedureRow
    {
        public string? Retorno { get; init; }
        public string? CErrorMessage { get; init; }
    }
}
