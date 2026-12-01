using Dapper;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.SalesReturns;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.SalesReturns;
using DukeERP.Infrastructure.Persistence;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class SalesReturnSqlReadOnlyTests
{
    [SqlReadOnlyFact]
    public async Task InvoiceAndReturnQueriesExecuteAgainstVerifiedSqlContracts()
    {
        var factory = new SqlConnectionFactory(new SqlConnectionOptions
        {
            ConnectionString = Environment.GetEnvironmentVariable("DUKEERP_SQL_READONLY_CONNECTION")
        });
        var service = new SalesReturnService(factory, new ReadContext());
        var invoices = await service.GetInvoicesAsync(null, 1, 5);
        Assert.InRange(invoices.Items.Count, 0, 5);
        foreach (var summary in invoices.Items)
        {
            var invoice = await service.GetInvoiceAsync(summary.Number);
            Assert.NotNull(invoice);
            Assert.Equal(summary.Number, invoice.Number);
            Assert.All(invoice.Lines, line => Assert.True(line.AvailableQuantity >= 0));
        }

        var returns = await service.GetReturnsAsync(null, 1, 5);
        Assert.InRange(returns.Items.Count, 0, 5);
        foreach (var summary in returns.Items)
        {
            var document = await service.GetForPrintAsync(summary.Number);
            Assert.NotNull(document);
            Assert.Equal(summary.IsCanceled, document.IsCanceled);
            Assert.Equal(summary.Total, document.Total);
        }
        Assert.Null(await service.GetForPrintAsync("__MISSING_"));
        Assert.Null(await service.GetInvoiceAsync("__MISSING_"));
    }

    private sealed class ReadContext : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("1", "1", "TEST", "1", true));
    }

    [Fact(Skip = "La cancelación se valida exclusivamente con mocks/fakes; no se invocan comandos de cancelación contra SQL real.")]
    public async Task CancellationRejectsAnAlreadyCanceledDocumentWithoutInvokingTheProcedure()
    {
        var factory = new SqlConnectionFactory(new SqlConnectionOptions
        {
            ConnectionString = Environment.GetEnvironmentVariable("DUKEERP_SQL_READONLY_CONNECTION")
        });
        await using var connection = await factory.OpenConnectionAsync();
        var number = await connection.QuerySingleOrDefaultAsync<string>(
            "SELECT TOP (1) LTRIM(RTRIM(numdev)) FROM dbo.invdbfdevventas WHERE nulo = 1 ORDER BY numdev DESC;");
        Assert.False(string.IsNullOrWhiteSpace(number), "Esta comprobación requiere una devolución ya anulada en la base de pruebas.");
        var service = new SalesReturnService(factory, new ReadContext());
        var result = await service.CancelAsync(number!, new CancelSalesReturnCommand
        {
            Date = new DateTime(2026, 10, 2), Reason = "Verificación de doble anulación"
        });
        Assert.Equal(SalesReturnErrors.AlreadyCanceled, result.Error);
        var missing = await service.CancelAsync("__MISSING_", new CancelSalesReturnCommand
        {
            Date = new DateTime(2026, 10, 2), Reason = "Verificación de documento inexistente"
        });
        Assert.Equal(SalesReturnErrors.ReturnNotFound("__MISSING_"), missing.Error);
    }
}

public sealed class SqlReadOnlyFactAttribute : FactAttribute
{
    public SqlReadOnlyFactAttribute()
    {
        Skip = DevelopmentSqlReadOnlyTestSettings.GetSkipReason("DUKEERP_SQL_READONLY_CONNECTION");
    }
}
