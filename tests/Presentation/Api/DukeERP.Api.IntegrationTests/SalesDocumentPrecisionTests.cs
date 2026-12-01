using System.Data.Common;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.Quotes;
using DukeERP.Application.Modules.SalesOrders;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.Quotes;
using DukeERP.Infrastructure.Modules.SalesOrders;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class SalesDocumentPrecisionTests
{
    public static TheoryData<decimal, decimal, decimal> InvalidPrecision => new()
    {
        { 0.125m, 1m, 0m },
        { 1m, 1.005m, 0m },
        { 1m, 1m, 0.001m },
        { 0.0000000000000000000000000001m, 1m, 0m },
        { 1m, 999999998.999m, 0m },
        { 1m, 1m, 99.999m },
    };

    public static TheoryData<decimal, decimal, decimal> ExactPrecision => new()
    {
        { 0.12m, 1.23m, 0.01m },
        { 0.1200m, 1.2300m, 0.0100m },
        { 99999999m, 999999999m, 100m },
        { 0.01m, 0m, 0m },
    };

    [Theory]
    [MemberData(nameof(InvalidPrecision))]
    public async Task CreateAndUpdateRejectUnrepresentableInputsBeforeOpeningSql(decimal quantity, decimal price, decimal discount)
    {
        var factory = new UnavailableFactory();
        var orders = new SalesOrderService(factory, new Context());
        var quotes = new QuoteService(factory, new Context());
        var order = Order(quantity, price, discount);
        var quote = Quote(quantity, price, discount);

        Assert.Equal(SalesOrderErrors.InvalidLine, (await orders.CreateAsync(order)).Error);
        Assert.Equal(SalesOrderErrors.InvalidLine, (await orders.UpdateAsync("G000000001", order)).Error);
        Assert.Equal(QuoteErrors.InvalidLine, (await quotes.CreateAsync(quote)).Error);
        Assert.Equal(QuoteErrors.InvalidLine, (await quotes.UpdateAsync("E000000001", quote)).Error);
        Assert.Equal(0, factory.Opened);
    }

    [Theory]
    [MemberData(nameof(ExactPrecision))]
    public async Task ExactValuesIncludingTrailingZerosPassValidationWithoutBeingRounded(decimal quantity, decimal price, decimal discount)
    {
        var factory = new UnavailableFactory();
        var orders = new SalesOrderService(factory, new Context());
        var quotes = new QuoteService(factory, new Context());
        var order = Order(quantity, price, discount);
        var quote = Quote(quantity, price, discount);

        await Assert.ThrowsAsync<ConnectionReachedException>(() => orders.CreateAsync(order));
        await Assert.ThrowsAsync<ConnectionReachedException>(() => orders.UpdateAsync("G000000001", order));
        await Assert.ThrowsAsync<ConnectionReachedException>(() => quotes.CreateAsync(quote));
        await Assert.ThrowsAsync<ConnectionReachedException>(() => quotes.UpdateAsync("E000000001", quote));
        Assert.Equal(4, factory.Opened);
    }

    private static SaveSalesOrderCommand Order(decimal quantity, decimal price, decimal discount) => new()
    {
        CustomerId = 1, ConditionId = 1,
        Lines = [new() { ProductId = 1, Quantity = quantity, UnitPrice = price, DiscountPercent = discount }]
    };

    private static SaveQuoteCommand Quote(decimal quantity, decimal price, decimal discount) => new()
    {
        CustomerId = 1, ConditionId = 1,
        Lines = [new() { ProductId = 1, Quantity = quantity, UnitPrice = price, DiscountPercent = discount }]
    };

    private sealed class Context : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("7", "1", "TEST", null, true));
    }

    private sealed class ConnectionReachedException : Exception;

    private sealed class UnavailableFactory : ISqlConnectionFactory
    {
        public int Opened { get; private set; }
        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            Opened++;
            throw new ConnectionReachedException();
        }
    }
}
