using DukeERP.Application.Modules.InventoryAdjustments;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.InventoryAdjustments;
using DukeERP.Infrastructure.Persistence;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class AdjustmentSqlReadOnlyTests
{
    private static readonly int[] ExpectedTypes = [2, 3, 4];
    [SqlReadOnlyFact]
    public async Task QueriesExecuteAgainstVerifiedSqlWithoutWriting()
    {
        var service = new AdjustmentService(new SqlConnectionFactory(new SqlConnectionOptions
        {
            ConnectionString = Environment.GetEnvironmentVariable("DUKEERP_SQL_READONLY_CONNECTION")
        }), new ReadContext(), new AdjustmentSettings { CancellationEnabled = false });
        var options = await service.GetOptionsAsync();
        Assert.Equal(ExpectedTypes, options.Types.Select(type => type.Id));
        Assert.False(options.CancellationEnabled);
        Assert.NotEmpty(options.Warehouses);
        var warehouse = options.Warehouses[0];
        var products = await service.GetProductsAsync(null, warehouse.Id);
        Assert.InRange(products.Count, 1, 50);
        foreach (var product in products.Take(3))
        {
            var units = await service.GetUnitsAsync(product.Id);
            Assert.All(units, unit => Assert.Equal(1m, unit.Factor));
        }
        var history = await service.GetAllAsync(new() { PageSize = 5 });
        Assert.InRange(history.Items.Count, 1, 5);
        foreach (var item in history.Items)
        {
            var document = await service.GetByIdAsync(item.Number);
            Assert.NotNull(document);
            Assert.Equal(item.Number, document.Header.Number);
            Assert.Equal(item.Total, document.Lines.Sum(line => line.Amount));
            Assert.NotEmpty(document.Lines);
        }
        var canceled = await service.GetAllAsync(new() { IsCanceled = true, PageSize = 5 });
        Assert.All(canceled.Items, item => Assert.True(item.IsCanceled));
        var filtered = await service.GetAllAsync(new() { Search = history.Items[0].Number, WarehouseId = history.Items[0].WarehouseId, TypeId = history.Items[0].TypeId, From = history.Items[0].Date.Date, To = history.Items[0].Date.Date });
        Assert.Contains(filtered.Items, item => item.Number == history.Items[0].Number);
        Assert.Null(await service.GetByIdAsync("__MISSING_"));
    }

    [Fact(Skip = "La cancelación se valida exclusivamente con mocks/fakes; no se invocan comandos de cancelación contra SQL real.")]
    public async Task ConfigurationAloneCannotEnableUnpatchedCancellation()
    {
        var service = new AdjustmentService(new SqlConnectionFactory(new SqlConnectionOptions
        {
            ConnectionString = Environment.GetEnvironmentVariable("DUKEERP_SQL_READONLY_CONNECTION")
        }), new ReadContext(), new AdjustmentSettings { CancellationEnabled = true });
        var options = await service.GetOptionsAsync();
        // The missing document is verified read-only first, so no branch can invoke a mutating procedure.
        Assert.Null(await service.GetByIdAsync("__MISSING_"));
        var result = await service.CancelAsync("__MISSING_", new CancelAdjustmentCommand
        {
            Date = new DateTime(2026, 10, 2), Reason = "Comprobar bloqueo de cancelación"
        });
        Assert.Equal(options.CancellationEnabled ? AdjustmentErrors.NotFound("__MISSING_") : AdjustmentErrors.CancellationDisabled, result.Error);
    }

    private sealed class ReadContext : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("1", "1", "TEST", "1", true));
    }
}
