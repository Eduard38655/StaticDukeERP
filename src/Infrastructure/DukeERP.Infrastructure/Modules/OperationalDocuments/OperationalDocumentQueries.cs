using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.OperationalDocuments;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Infrastructure.Modules.OperationalDocuments;

public sealed class OperationalDocumentQueries(ISqlConnectionFactory connectionFactory) : IOperationalDocumentQueries
{
    private const string ReadOnlyReason = "Detalle del documento guardado. El registro de documentos nuevos está pendiente de migración.";
    private const string FilterSql = """
        WHERE (@Search IS NULL OR a.Number LIKE @Search ESCAPE '^'
            OR a.Reference LIKE @Search ESCAPE '^' OR a.PartyName LIKE @Search ESCAPE '^')
            AND (@From IS NULL OR a.Date >= @From)
            AND (@ToExclusive IS NULL OR a.Date < @ToExclusive)
            AND (@RawStatus IS NULL OR a.RawStatus = @RawStatus)
        """;
    private const string SupplierJoin = "\n" + """
        LEFT JOIN (SELECT codsup, CASE WHEN COUNT(*) = 1 THEN MAX(nomsup) END AS Name
            FROM dbo.cxpdbfsuplidor GROUP BY codsup) s ON s.codsup = h.codsup
        """ + "\n";
    private const string LineJoins = "\n" + """
        LEFT JOIN Duke_comun.dbo.InvdbfProductos p ON p.codpro = d.codpro
        LEFT JOIN (SELECT coduni, CASE WHEN COUNT(*) = 1 THEN MAX(desuni) END AS Name
            FROM Duke_comun.dbo.invdbfunidades GROUP BY coduni) u ON u.coduni = d.coduni
        """ + "\n";

    public async Task<Result<PagedResult<OperationalDocumentSummary>>> GetAllAsync(
        OperationalDocumentKind kind, OperationalDocumentFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Validate() is { } error) return Result<PagedResult<OperationalDocumentSummary>>.Failure(error);
        var source = GetSource(kind);
        var parameters = new
        {
            Search = string.IsNullOrWhiteSpace(filter.Search) ? null : "%" + EscapeLike(filter.Search.Trim()) + "%",
            From = filter.From?.ToDateTime(TimeOnly.MinValue),
            ToExclusive = filter.To?.AddDays(1).ToDateTime(TimeOnly.MinValue),
            filter.RawStatus,
            Offset = (filter.Page - 1) * filter.PageSize,
            filter.PageSize
        };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        // A single statement supplies both the page and count, including an empty page.
        // READ COMMITTED is retained; no session settings, applocks or durable writes are used.
        var sql = $"""
            WITH documents AS ({source.HeaderSql}), filtered AS (SELECT * FROM documents a {FilterSql}),
            page AS (SELECT * FROM filtered ORDER BY Date DESC, Number, BranchId, Reference
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY)
            SELECT page.*, totals.TotalItems FROM (SELECT COUNT(*) AS TotalItems FROM filtered) totals
            LEFT JOIN page ON 1 = 1 ORDER BY page.Date DESC, page.Number, page.BranchId, page.Reference;
            """;
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, parameters,
            commandTimeout: 15, cancellationToken: cancellationToken))).AsList();
        var total = rows.Count == 0 ? 0 : Value<int>(AsDictionary((object)rows[0]), "TotalItems");
        var items = rows.Select(AsDictionary).Where(row => row["Number"] is not null)
            .Select(ToSummary).ToArray();
        return Result<PagedResult<OperationalDocumentSummary>>.Success(new(items, filter.Page, filter.PageSize,
            total, total == 0 ? 0 : (int)Math.Ceiling(total / (double)filter.PageSize)));
    }

    public async Task<Result<OperationalDocumentDetail>> GetByIdAsync(
        OperationalDocumentKind kind, string number, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(number) || number.Length > 10 ||
            kind == OperationalDocumentKind.CashReconciliation && !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out _))
        {
            return Result<OperationalDocumentDetail>.Failure(Error.Validation("OperationalDocuments.InvalidNumber", "El número de documento no es válido."));
        }
        var source = GetSource(kind);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var sql = $"""
            SELECT TOP (2) * FROM ({source.HeaderSql}) a WHERE a.Number = @Number;
            """;
        var headers = (await connection.QueryAsync(new CommandDefinition(sql, new { Number = number.Trim() },
            commandTimeout: 15, cancellationToken: cancellationToken))).AsList();
        if (headers.Count == 0) return Result<OperationalDocumentDetail>.Failure(
            Error.NotFound("OperationalDocuments.NotFound", "No se encontró el documento."));
        if (headers.Count != 1) return Result<OperationalDocumentDetail>.Failure(
            Error.Conflict("OperationalDocuments.AmbiguousNumber", "Este número identifica más de un documento. No se puede mostrar un detalle inequívoco."));
        var header = AsDictionary((object)headers[0]);
        var lines = (await connection.QueryAsync<OperationalDocumentLine>(new CommandDefinition(source.LinesSql,
            new { Number = number.Trim() }, commandTimeout: 15, cancellationToken: cancellationToken))).AsList();
        // Recheck identity/state after the detail read without holding range locks over legacy writers.
        var finalHeaders = (await connection.QueryAsync(new CommandDefinition(sql, new { Number = number.Trim() },
            commandTimeout: 15, cancellationToken: cancellationToken))).AsList();
        if (finalHeaders.Count != 1 || !SameHeader(header, AsDictionary((object)finalHeaders[0])))
            return Result<OperationalDocumentDetail>.Failure(Error.Conflict("OperationalDocuments.ChangedDuringRead", "El documento cambió durante la consulta. Vuelva a cargarlo."));
        var fields = source.Fields.Select(field => new OperationalDocumentField(field.Key, field.Label,
            FormatValue(header[field.Key]))).ToArray();
        return Result<OperationalDocumentDetail>.Success(new(ToSummary(header), fields, lines, ReadOnlyReason));
    }

    private static bool SameHeader(IDictionary<string, object> before, IDictionary<string, object> after) =>
        before.Count == after.Count && before.All(pair => after.TryGetValue(pair.Key, out var value) && Equals(pair.Value, value));

    private static string EscapeLike(string value) => value.Replace("^", "^^", StringComparison.Ordinal)
        .Replace("%", "^%", StringComparison.Ordinal).Replace("_", "^_", StringComparison.Ordinal).Replace("[", "^[", StringComparison.Ordinal);
    private static IDictionary<string, object> AsDictionary(object row) => (IDictionary<string, object>)row;
    private static T Value<T>(IDictionary<string, object> row, string name) => (T)Convert.ChangeType(row[name], typeof(T), CultureInfo.InvariantCulture);
    private static T? NullableValue<T>(IDictionary<string, object> row, string name) where T : struct =>
        row[name] is null or DBNull ? null : Value<T>(row, name);
    private static string? Text(IDictionary<string, object> row, string name) => row[name] is null or DBNull ? null : Convert.ToString(row[name], CultureInfo.InvariantCulture)?.Trim();
    private static string? FormatValue(object? value) => value switch
    {
        null or DBNull => null,
        DateTime date => date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim()
    };
    private static OperationalDocumentSummary ToSummary(IDictionary<string, object> row) => new(
        Text(row, "Number")!, Value<DateTime>(row, "Date"), Text(row, "Reference"), Text(row, "PartyName"),
        NullableValue<decimal>(row, "Total"), Value<int>(row, "RawStatus"), NullableValue<int>(row, "BranchId"), NullableValue<int>(row, "WarehouseId"), NullableValue<int>(row, "CurrencyId"));

    private sealed record Field(string Key, string Label);
    private sealed record Source(string HeaderSql, string LinesSql, IReadOnlyList<Field> Fields);

    private static Source GetSource(OperationalDocumentKind kind) => kind switch
    {
        OperationalDocumentKind.PurchaseOrder => PurchaseOrder,
        OperationalDocumentKind.PurchaseReceipt => PurchaseReceipt,
        OperationalDocumentKind.PurchaseReturn => PurchaseReturn,
        OperationalDocumentKind.OpeningInventory => OpeningInventory,
        OperationalDocumentKind.CashReconciliation => CashReconciliation,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static readonly Source PurchaseOrder = new(
        """
        SELECT LTRIM(RTRIM(h.numord)) AS Number, h.fecord AS Date, LTRIM(RTRIM(h.reford)) AS Reference,
            LTRIM(RTRIM(s.Name)) AS PartyName, h.totord AS Total, h.nulo AS RawStatus,
            h.Sucursal AS BranchId, CAST(NULL AS int) AS WarehouseId, CAST(h.moneda AS int) AS CurrencyId,
            h.subtot AS subtotal, h.totdes AS discount, h.totitb AS tax, h.totfle AS freight,
            h.moneda AS currency, h.comord AS comment, h.numcom AS linkedPurchase,
            h.procesado AS processed, h.estord AS orderStatus, h.codsup AS supplierId, h.codusu AS userId
        FROM dbo.invdbfordenes h
        """ + SupplierJoin,
        """
        SELECT d.orden AS Position, d.codpro AS ProductId,
            COALESCE(NULLIF(LTRIM(RTRIM(d.despro)), ''), LTRIM(RTRIM(p.despro)), '') AS Description,
            LTRIM(RTRIM(u.Name)) AS UnitName, d.canord AS Quantity, d.preord AS UnitPrice,
            d.mondes AS Discount, d.monitb AS Tax, d.monimp AS Amount,
            CAST(NULL AS decimal(18,6)) AS PreviousQuantity, CAST(NULL AS nvarchar(100)) AS Reference,
            d.conuni AS ConversionFactor, CAST(NULL AS decimal(18,6)) AS PreviousConversionFactor,
            CAST(NULL AS datetime) AS Date, CAST(NULL AS int) AS RawStatus
        FROM dbo.invdbfdetordenes d
        """ + LineJoins + " WHERE d.numord = @Number ORDER BY d.orden, d.codpro, d.coduni;",
        [new("subtotal", "Subtotal guardado"), new("discount", "Descuento"), new("tax", "ITBIS"), new("freight", "Flete"),
            new("currency", "Código de moneda"), new("comment", "Comentario"), new("linkedPurchase", "Compra vinculada"),
            new("processed", "Procesado guardado"), new("orderStatus", "Código de estado de orden"), new("supplierId", "Código de proveedor"), new("userId", "Código de responsable")]);

    private static readonly Source PurchaseReceipt = new(
        """
        SELECT LTRIM(RTRIM(h.numfac)) AS Number, h.fecfac AS Date, LTRIM(RTRIM(h.reffac)) AS Reference,
            LTRIM(RTRIM(s.Name)) AS PartyName, h.totfac AS Total, h.nulo AS RawStatus,
            h.sucursal AS BranchId, h.codalm AS WarehouseId, h.moneda AS CurrencyId,
            h.subtot AS subtotal, h.totdes AS discount, h.totitb AS tax, h.totfle AS freight,
            h.moneda AS currency, h.tasa AS exchangeRate, h.comfac AS comment, h.ncffac AS fiscalNumber,
            h.venfac AS dueDate, h.totdev AS returnedAmount, h.codsup AS supplierId, h.codusu AS userId
        FROM dbo.invdbfcompras h
        """ + SupplierJoin,
        """
        SELECT d.numord AS Position, d.codpro AS ProductId, COALESCE(LTRIM(RTRIM(p.despro)), '') AS Description,
            LTRIM(RTRIM(u.Name)) AS UnitName, d.cancom AS Quantity, d.precom AS UnitPrice,
            d.mondes AS Discount, d.monitb AS Tax, d.monimp AS Amount,
            CAST(NULL AS decimal(18,6)) AS PreviousQuantity, CAST(NULL AS nvarchar(100)) AS Reference,
            d.conuni AS ConversionFactor, CAST(NULL AS decimal(18,6)) AS PreviousConversionFactor,
            CAST(NULL AS datetime) AS Date, CAST(NULL AS int) AS RawStatus
        FROM dbo.invdbfdetcompras d
        """ + LineJoins + " WHERE d.numfac = @Number ORDER BY d.numord, d.codpro, d.coduni;",
        [new("subtotal", "Subtotal guardado"), new("discount", "Descuento"), new("tax", "ITBIS"), new("freight", "Flete"),
            new("currency", "Código de moneda"), new("exchangeRate", "Tasa de cambio"), new("comment", "Comentario"),
            new("fiscalNumber", "NCF"), new("dueDate", "Vencimiento"), new("returnedAmount", "Monto devuelto guardado"), new("supplierId", "Código de proveedor"), new("userId", "Código de responsable")]);

    private static readonly Source PurchaseReturn = new(
        """
        SELECT LTRIM(RTRIM(h.numdev)) AS Number, h.fecdev AS Date, LTRIM(RTRIM(h.refdev)) AS Reference,
            LTRIM(RTRIM(s.Name)) AS PartyName, h.totdev AS Total, h.nulo AS RawStatus,
            h.sucursal AS BranchId, h.codalm AS WarehouseId, h.moneda AS CurrencyId,
            h.totitb AS tax, h.moneda AS currency, h.tasa AS exchangeRate, h.notdev AS comment,
            h.ncfdev AS fiscalNumber, h.ncffac AS purchaseFiscalNumber, h.codsup AS supplierId, h.codusu AS userId
        FROM dbo.invdbfdevcompras h
        """ + SupplierJoin,
        """
        SELECT ISNULL(d.numord, 0) AS Position, d.codpro AS ProductId, COALESCE(LTRIM(RTRIM(p.despro)), '') AS Description,
            LTRIM(RTRIM(u.Name)) AS UnitName, d.candev AS Quantity, d.predev AS UnitPrice,
            d.mondes AS Discount, d.monitb AS Tax, d.monimp AS Amount,
            CAST(NULL AS decimal(18,6)) AS PreviousQuantity, CAST(NULL AS nvarchar(100)) AS Reference,
            d.conuni AS ConversionFactor, CAST(NULL AS decimal(18,6)) AS PreviousConversionFactor,
            CAST(NULL AS datetime) AS Date, CAST(NULL AS int) AS RawStatus
        FROM dbo.invdbfdetdevcompras d
        """ + LineJoins + " WHERE d.numdev = @Number ORDER BY d.numord, d.codpro, d.coduni;",
        [new("tax", "ITBIS"), new("currency", "Código de moneda"), new("exchangeRate", "Tasa de cambio"),
            new("comment", "Comentario"), new("fiscalNumber", "NCF de devolución"), new("purchaseFiscalNumber", "NCF de compra"), new("supplierId", "Código de proveedor"), new("userId", "Código de responsable")]);

    private static readonly Source OpeningInventory = new(
        """
        SELECT LTRIM(RTRIM(h.Numero)) AS Number, h.Fecha AS Date, LTRIM(RTRIM(h.Refreg)) AS Reference,
            CAST(NULL AS nvarchar(100)) AS PartyName, CAST(NULL AS decimal(18,2)) AS Total,
            h.Nulo AS RawStatus, h.sucursal AS BranchId, h.Codalm AS WarehouseId, CAST(NULL AS int) AS CurrencyId,
            h.Procesado AS processedAt, h.Hora AS recordedTime, h.codtra AS accountingReference, h.Codemp AS userId
        FROM Duke_comun.dbo.Invdbfinventarioinicial h
        """,
        """
        SELECT d.Orden AS Position, d.Codpro AS ProductId, COALESCE(LTRIM(RTRIM(p.despro)), '') AS Description,
            LTRIM(RTRIM(u.Name)) AS UnitName, d.Canpro AS Quantity, d.Costo AS UnitPrice,
            CAST(NULL AS decimal(18,2)) AS Discount, CAST(NULL AS decimal(18,2)) AS Tax,
            CAST(NULL AS decimal(18,2)) AS Amount, d.Canant AS PreviousQuantity,
            CAST(NULL AS nvarchar(100)) AS Reference, d.Conpro AS ConversionFactor, d.conant AS PreviousConversionFactor,
            CAST(NULL AS datetime) AS Date, CAST(NULL AS int) AS RawStatus
        FROM Duke_comun.dbo.Invdbfdetinventarioinicial d
        """ + LineJoins + " WHERE d.Numero = @Number ORDER BY d.Orden, d.Codpro;",
        [new("processedAt", "Fecha de procesamiento guardada"), new("recordedTime", "Hora guardada"), new("accountingReference", "Referencia contable"), new("userId", "Código de responsable")]);

    private static readonly Source CashReconciliation = new(
        """
        SELECT CONVERT(varchar(10), h.numcua) AS Number, h.feccua AS Date,
            LTRIM(RTRIM(h.idcaja)) AS Reference, CAST(NULL AS nvarchar(100)) AS PartyName,
            h.totcua AS Total, h.nulo AS RawStatus, CAST(h.Sucursal AS int) AS BranchId,
            CAST(NULL AS int) AS WarehouseId, CAST(NULL AS int) AS CurrencyId, h.turno AS shift, h.hora AS recordedTime,
            h.inicaj AS openingCash, h.totefe AS declaredCash, h.totche AS declaredChecks,
            h.tottar AS declaredCards, h.totdep AS deposits, h.tototr AS declaredOther,
            h.cantidad_us AS dollars, h.tasa_us AS dollarRate, h.total_us AS dollarTotal,
            h.Efectivo AS systemCash, h.Cheque AS systemChecks, h.Tarjeta AS systemCards,
            h.Transferencia AS systemTransfers, h.Creditos AS systemCredits, h.otros AS systemOther,
            h.totven AS sales, h.diferencia AS difference,
            h.cantidad_2000 AS count2000, h.cantidad_1000 AS count1000, h.cantidad_500 AS count500,
            h.cantidad_200 AS count200, h.cantidad_100 AS count100, h.cantidad_50 AS count50,
            h.cantidad_25 AS count25, h.cantidad_20 AS count20, h.cantidad_10 AS count10,
            h.cantidad_5 AS count5, h.cantidad_1 AS count1, h.codusu AS userId
        FROM dbo.invdbfcuadrecaja h
        """,
        """
        SELECT d.iddetalle AS Position, CAST(NULL AS int) AS ProductId, LTRIM(RTRIM(d.nomcli)) AS Description,
            LTRIM(RTRIM(d.tipo)) AS UnitName, CAST(NULL AS decimal(18,6)) AS Quantity,
            CAST(NULL AS decimal(18,6)) AS UnitPrice, CAST(NULL AS decimal(18,2)) AS Discount,
            CAST(NULL AS decimal(18,2)) AS Tax, d.totfac AS Amount,
            CAST(NULL AS decimal(18,6)) AS PreviousQuantity, LTRIM(RTRIM(d.numfac)) AS Reference,
            CAST(NULL AS decimal(18,6)) AS ConversionFactor, CAST(NULL AS decimal(18,6)) AS PreviousConversionFactor,
            d.fecfac AS Date, CAST(d.nulo AS int) AS RawStatus
        FROM dbo.invdbfcuadrecaja_detalle d
        WHERE d.idcuadre = CONVERT(int, @Number) ORDER BY d.iddetalle;
        """,
        [new("userId", "Código de responsable"), new("shift", "Turno"), new("recordedTime", "Hora guardada"), new("openingCash", "Inicial de caja guardado"),
            new("declaredCash", "Efectivo declarado"), new("declaredChecks", "Cheques declarados"), new("declaredCards", "Tarjetas declaradas"),
            new("deposits", "Depósitos guardados"), new("declaredOther", "Otros declarados"), new("dollars", "Cantidad US guardada"),
            new("dollarRate", "Tasa US guardada"), new("dollarTotal", "Total US guardado"), new("systemCash", "Efectivo del sistema"),
            new("systemChecks", "Cheques del sistema"), new("systemCards", "Tarjetas del sistema"), new("systemTransfers", "Transferencias del sistema"),
            new("systemCredits", "Créditos del sistema"), new("systemOther", "Otros del sistema"), new("sales", "Ventas guardadas"), new("difference", "Diferencia guardada"),
            new("count2000", "Cantidad de 2000"), new("count1000", "Cantidad de 1000"), new("count500", "Cantidad de 500"),
            new("count200", "Cantidad de 200"), new("count100", "Cantidad de 100"), new("count50", "Cantidad de 50"),
            new("count25", "Cantidad de 25"), new("count20", "Cantidad de 20"), new("count10", "Cantidad de 10"),
            new("count5", "Cantidad de 5"), new("count1", "Cantidad de 1")]);
}
