using Dapper;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.PreInvoices;
using DukeERP.Infrastructure.Persistence;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class PreInvoiceSqlReadOnlyTests
{
    [SqlReadOnlyFact]
    public async Task ReadsOpenClosedInvoicedAndCanceledStatesFromVerifiedColumns()
    {
        var factory = new SqlConnectionFactory(new SqlConnectionOptions
        {
            ConnectionString = Environment.GetEnvironmentVariable("DUKEERP_SQL_READONLY_CONNECTION")
        });
        await using var connection = await factory.OpenConnectionAsync();
        var rows = await connection.QueryAsync<StateRow>(
            """
            WITH States AS (
                SELECT numfac AS Number, CAST(nulo AS bit) AS IsCanceled,
                    LTRIM(RTRIM(factura)) AS InvoiceNumber, cierre AS ClosedBy,
                    COUNT(*) OVER (PARTITION BY numfac) AS Occurrences
                FROM dbo.invdbfprefactura
            )
            SELECT TOP (100) Number, IsCanceled, InvoiceNumber, ClosedBy
            FROM States WHERE Occurrences = 1 ORDER BY Number DESC;
            """);
        var service = new PreInvoiceService(factory, new ReadContext());
        foreach (var row in rows.GroupBy(row => (row.IsCanceled, Invoiced: row.InvoiceNumber.Length > 0, Closed: row.ClosedBy != 0)).Select(group => group.First()))
        {
            var document = await service.GetByNumberAsync(row.Number);
            Assert.NotNull(document);
            Assert.Equal(row.InvoiceNumber, document.InvoiceNumber);
            Assert.Equal(!row.IsCanceled && row.InvoiceNumber.Length == 0 && row.ClosedBy == 0, document.IsEditable);
            Assert.Equal(!row.IsCanceled && row.InvoiceNumber.Length == 0, document.CanInvoice);
            Assert.Equal(row.IsCanceled ? "canceled" : row.InvoiceNumber.Length > 0 ? "invoiced" : row.ClosedBy != 0 ? "closed" : "open", document.Status);
        }
        var list = await service.GetPagedAsync(null, 1, 10);
        Assert.All(list.Items, item => Assert.Empty(item.InvoiceNumber));
        Assert.All(list.Items, item => Assert.Equal(item.Status is "open" or "closed", item.CanInvoice));
    }

    private sealed record StateRow(int Number, bool IsCanceled, string InvoiceNumber, int ClosedBy);
    private sealed class ReadContext : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("7", "1", "TEST", "1", true));
    }
}
