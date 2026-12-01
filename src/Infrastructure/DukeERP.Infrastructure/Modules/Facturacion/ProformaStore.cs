using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Facturacion;

namespace DukeERP.Infrastructure.Modules.Facturacion;

/// <summary>Lecturas de ProFormas (dbo.cxcdbfproforma / cxcdbfdetproforma); clientes en Duke_Comun.</summary>
public sealed class ProformaStore(ISqlConnectionFactory connectionFactory) : IProformaStore
{
    public async Task<PagedResult<ProformaSummary>> ListAsync(string? search, DateOnly? from, DateOnly? to, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        const string filter = """
            FROM dbo.cxcdbfproforma AS f
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS c ON c.codcli = f.codcli
            LEFT JOIN dbo.nomdbfempleados AS e ON e.codemp = f.codven
            WHERE (@From IS NULL OR f.fecreg >= @From) AND (@To IS NULL OR f.fecreg < DATEADD(day, 1, @To))
              AND (@Search IS NULL OR CAST(f.numreg AS nvarchar(20)) = @Search OR c.nomcli LIKE N'%' + @Search + N'%'
                   OR f.refreg LIKE @Search + N'%')
            """;
        var sql = $"""
            SELECT f.numreg AS Number, f.fecreg AS Date, LTRIM(RTRIM(f.refreg)) AS Reference, f.codcli AS CustomerId,
                LTRIM(RTRIM(ISNULL(c.nomcli, N''))) AS CustomerName, LTRIM(RTRIM(ISNULL(e.nomemp, N''))) AS SellerName,
                f.totreg AS Total, CAST(CASE WHEN f.nulo = 0 THEN 0 ELSE 1 END AS bit) AS IsCanceled,
                LTRIM(RTRIM(f.numfac)) AS InvoiceNumber
            {filter}
            ORDER BY f.numreg DESC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            SELECT COUNT(1) {filter};
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            Search = search, From = from?.ToDateTime(TimeOnly.MinValue), To = to?.ToDateTime(TimeOnly.MinValue),
            Offset = (page - 1) * pageSize, PageSize = pageSize
        }, cancellationToken: cancellationToken));
        var items = (await multi.ReadAsync<ProformaSummary>()).AsList();
        var total = await multi.ReadSingleAsync<int>();
        return new(items, page, pageSize, total, total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize));
    }

    public async Task<ProformaDetail?> GetAsync(int number, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var header = await connection.QueryFirstOrDefaultAsync<ProformaDetail>(new CommandDefinition("""
            SELECT f.numreg AS Number, f.fecreg AS Date, f.fecven AS DueDate, LTRIM(RTRIM(f.refreg)) AS Reference, f.codcli AS CustomerId,
                LTRIM(RTRIM(ISNULL(c.nomcli, N''))) AS CustomerName, LTRIM(RTRIM(ISNULL(c.rnccli, N''))) AS CustomerTaxId,
                LTRIM(RTRIM(ISNULL(c.dircli, N''))) AS CustomerAddress, f.codven AS SellerId, LTRIM(RTRIM(ISNULL(e.nomemp, N''))) AS SellerName,
                LTRIM(RTRIM(f.notre1)) + LTRIM(RTRIM(f.notre2)) + LTRIM(RTRIM(f.notre3)) AS Notes, ISNULL(f.moneda, 1) AS Currency, f.tasa AS Rate,
                ISNULL(f.totgra, 0) AS Taxed, ISNULL(f.monexc, 0) AS Exempt, ISNULL(f.totdes, 0) AS Discount, f.totitb AS Itbis, f.totreg AS Total,
                CAST(CASE WHEN f.nulo = 0 THEN 0 ELSE 1 END AS bit) AS IsCanceled, LTRIM(RTRIM(f.notcan)) AS CancellationReason,
                LTRIM(RTRIM(f.numfac)) AS InvoiceNumber, ISNULL(f.fecha_registro, f.fecreg) AS RegisteredAt
            FROM dbo.cxcdbfproforma AS f
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes AS c ON c.codcli = f.codcli
            LEFT JOIN dbo.nomdbfempleados AS e ON e.codemp = f.codven
            WHERE f.numreg = @Number;
            """, new { Number = number }, cancellationToken: cancellationToken));
        if (header is null) return null;
        var lines = (await connection.QueryAsync<ProformaLine>(new CommandDefinition("""
            SELECT d.orden AS [Order], d.Codconc AS ConceptId, LTRIM(RTRIM(ISNULL(d.Desconc, N''))) AS Description, d.Canven AS Quantity,
                d.Preven AS Price, d.Pordes AS DiscountPercent, d.mondes AS Discount, d.monimp AS Amount, d.monitb AS Itbis,
                CAST(CASE WHEN ISNULL(d.itbpro, 0) = 1 THEN 1 ELSE 0 END AS bit) AS Taxable
            FROM dbo.cxcdbfdetproforma AS d WHERE d.Numreg = @Number ORDER BY d.orden;
            """, new { Number = number }, cancellationToken: cancellationToken))).AsList();
        return header with { Lines = lines };
    }

    public async Task<IReadOnlyList<ProformaConcept>> ConceptsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ProformaConcept>(new CommandDefinition("""
            SELECT codcon AS Id, LTRIM(RTRIM(descon)) AS Name, CAST(CASE WHEN ISNULL(ItbCon, 0) <> 0 THEN 1 ELSE 0 END AS bit) AS Taxable
            FROM dbo.cxcdbfconceptos WHERE nulo = 0 ORDER BY codcon;
            """, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<ProformaCustomer?> CustomerAsync(int customerId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<ProformaCustomer>(new CommandDefinition("""
            SELECT c.codcli AS Code, LTRIM(RTRIM(ISNULL(c.nomcli, ''))) AS Name, CONVERT(int, ISNULL(c.codcon, 0)) AS ConditionId,
                CONVERT(int, ISNULL(k.candia, 0)) AS ConditionDays, CONVERT(int, ISNULL(c.codven, 0)) AS SellerId
            FROM Duke_Comun.dbo.cxcdbfclientes AS c
            LEFT JOIN Duke_Comun.dbo.cxcdbfcondiciones AS k ON k.CodCon = c.codcon
            WHERE c.codcli = @CustomerId AND c.nulo = 0;
            """, new { CustomerId = customerId }, cancellationToken: cancellationToken));
    }

    public async Task<bool> SellerExistsAsync(int sellerId, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.nomdbfempleados WHERE codemp = @SellerId AND nulo = 0;",
            new { SellerId = sellerId }, cancellationToken: cancellationToken)) == 1;
    }

    public async Task<(int Count, int Canceled, string InvoiceNumber, DateTime RegisteredAt)> StateAsync(int number, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<(int Canceled, string InvoiceNumber, DateTime RegisteredAt)>(new CommandDefinition("""
            SELECT nulo, LTRIM(RTRIM(numfac)), ISNULL(fecha_registro, fecreg) FROM dbo.cxcdbfproforma WHERE numreg = @Number;
            """, new { Number = number }, cancellationToken: cancellationToken))).AsList();
        return rows.Count == 0 ? (0, 0, string.Empty, default) : (rows.Count, rows[0].Canceled, rows[0].InvoiceNumber, rows[0].RegisteredAt);
    }
}
