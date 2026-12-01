using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.InventoryTransfers;
using DukeERP.Infrastructure.Modules.InventoryProcesses;

namespace DukeERP.Infrastructure.Modules.InventoryTransfers;

/// <summary>
/// Transferencias: duke.dbo.Invdbftransferencia / InvDbfdetTransferencia (vacías en la base verificada). Almacenes,
/// productos y unidades se leen de Duke_Comun; el usuario de nomdbfempleados (el SP valida codemp).
/// </summary>
public sealed class SqlInventoryTransferStore(ISqlConnectionFactory connectionFactory) : IInventoryTransferStore
{
    private const int TimeoutSeconds = 15;

    private const string SummarySelect = """
        RTRIM(t.numtra) AS Number, t.fectra AS Date, ISNULL(t.almori, 0) AS OriginId, COALESCE(LTRIM(RTRIM(ao.desalm)), '') AS OriginName,
        ISNULL(t.almdes, 0) AS DestinationId, COALESCE(LTRIM(RTRIM(ad.desalm)), '') AS DestinationName, COALESCE(LTRIM(RTRIM(t.nottra)), '') AS Note,
        CONVERT(decimal(18,2), ISNULL(t.tottra, 0)) AS Total, ISNULL(t.nulo, 0) AS RawStatus, ISNULL(t.esttra, 0) AS ReceptionStatus, t.sucursal AS BranchId
        """;

    private const string Joins = """
        LEFT JOIN Duke_comun.dbo.invdbfalmacenes ao ON ao.codalm = t.almori
        LEFT JOIN Duke_comun.dbo.invdbfalmacenes ad ON ad.codalm = t.almdes
        """;

    public async Task<PagedResult<TransferSummary>> GetAllAsync(TransferFilter filter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        const string where = """
            WHERE (@Search IS NULL OR t.numtra LIKE '%' + @Search + '%' OR t.nottra LIKE '%' + @Search + '%')
                AND (@From IS NULL OR t.fectra >= @From) AND (@To IS NULL OR t.fectra < DATEADD(day, 1, @To))
                AND (@RawStatus IS NULL OR t.nulo = @RawStatus)
            """;
        var parameters = new
        {
            Search = SqlPurchasingProcessStore.Like(filter.Search),
            From = filter.From?.ToDateTime(TimeOnly.MinValue), To = filter.To?.ToDateTime(TimeOnly.MinValue), filter.RawStatus,
            Offset = (filter.Page - 1) * filter.PageSize, filter.PageSize,
        };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var results = await connection.QueryMultipleAsync(new CommandDefinition($"""
            SELECT COUNT(*) FROM dbo.Invdbftransferencia t {where};
            SELECT {SummarySelect} FROM dbo.Invdbftransferencia t {Joins} {where}
            ORDER BY t.fectra DESC, t.numtra DESC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, parameters, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
        var count = await results.ReadSingleAsync<int>();
        var items = (await results.ReadAsync<SummaryRow>()).Select(row => row.ToSummary()).ToList();
        return new(items, filter.Page, filter.PageSize, count, (int)Math.Ceiling(count / (double)filter.PageSize));
    }

    public async Task<TransferDocument?> GetAsync(string number, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var results = await connection.QueryMultipleAsync(new CommandDefinition($"""
            SELECT TOP (2) {SummarySelect}, ISNULL(t.codusu, 0) AS UserId, COALESCE(LTRIM(RTRIM(e.nomemp)), '') AS UserName,
                CASE WHEN t.nulo <> 0 THEN t.feccan END AS CanceledAt, COALESCE(LTRIM(RTRIM(t.notcan)), '') AS CancellationReason
            FROM dbo.Invdbftransferencia t {Joins}
            LEFT JOIN dbo.nomdbfempleados e ON e.codemp = t.codusu
            WHERE t.numtra = @Number;
            SELECT ISNULL(d.numord, 0) AS Position, d.codpro AS ProductId,
                COALESCE(LTRIM(RTRIM(p.despro)), CONVERT(nvarchar(20), d.codpro)) AS Description, d.coduni AS UnitId,
                COALESCE(LTRIM(RTRIM(u.desuni)), CONVERT(nvarchar(20), d.coduni)) AS UnitName,
                CONVERT(decimal(18,2), ISNULL(d.cantra, 0)) AS Quantity, CONVERT(decimal(18,2), ISNULL(d.pretra, 0)) AS UnitCost,
                CONVERT(decimal(18,4), ISNULL(d.conuni, 0)) AS Factor,
                CONVERT(decimal(18,2), ROUND(ISNULL(d.cantra, 0) * ISNULL(d.pretra, 0), 2)) AS Amount
            FROM dbo.InvDbfdetTransferencia d
            LEFT JOIN Duke_comun.dbo.InvdbfProductos p ON p.codpro = d.codpro
            LEFT JOIN Duke_comun.dbo.invdbfunidades u ON u.coduni = d.coduni
            WHERE d.numtra = @Number ORDER BY d.numord, d.codpro;
            """, new { Number = number }, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
        var headers = (await results.ReadAsync<DetailRow>()).AsList();
        var lines = (await results.ReadAsync<TransferLine>()).AsList();
        if (headers.Count != 1) return null;
        var h = headers[0];
        return new(h.ToSummary(), h.UserId, h.UserName, h.CanceledAt, h.CancellationReason, lines);
    }

    public async Task<TransferCancellationHeader?> GetCancellationHeaderAsync(string number, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<TransferCancellationHeader>(new CommandDefinition("""
            SELECT COUNT(*) AS Count, ISNULL(MAX(t.nulo), 0) AS RawStatus, ISNULL(MAX(t.esttra), 0) AS ReceptionStatus, MAX(t.sucursal) AS BranchId
            FROM dbo.Invdbftransferencia t WHERE t.numtra = @Number;
            """, new { Number = number }, commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
    }

    private class SummaryRow
    {
        public string Number { get; init; } = "";
        public DateTime Date { get; init; }
        public int OriginId { get; init; }
        public string OriginName { get; init; } = "";
        public int DestinationId { get; init; }
        public string DestinationName { get; init; } = "";
        public string Note { get; init; } = "";
        public decimal Total { get; init; }
        public int RawStatus { get; init; }
        public int ReceptionStatus { get; init; }
        public int? BranchId { get; init; }

        public TransferSummary ToSummary() => new(Number, Date, OriginId, OriginName, DestinationId, DestinationName, Note, Total,
            RawStatus, ReceptionStatus, BranchId);
    }

    private sealed class DetailRow : SummaryRow
    {
        public int UserId { get; init; }
        public string UserName { get; init; } = "";
        public DateTime? CanceledAt { get; init; }
        public string CancellationReason { get; init; } = "";
    }
}
