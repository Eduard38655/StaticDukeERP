using DukeERP.Domain.Modules.SalesReturns;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class SalesReturnRulesTests
{
    [Fact]
    public void RepeatedPartialReturnsPreserveTheRoundedOriginalSubtotal()
    {
        var parts = Enumerable.Range(0, 3).Select(previous =>
            SalesReturnAmounts.Calculate(3, previous, 1, 0.335m, 0, 0, 0, true)).ToArray();
        Assert.Equal(1.01m, parts.Sum(line => line.Subtotal));
    }

    [Fact]
    public void PartialReturnsAllocateEveryCentOfDiscountTaxAndCost()
    {
        var parts = Enumerable.Range(0, 3).Select(previous =>
            SalesReturnAmounts.Calculate(3, previous, 1, 10, 1, 5, 7, true)).ToArray();
        Assert.Equal(1, parts.Sum(line => line.Discount));
        Assert.Equal(29, parts.Sum(line => line.Subtotal));
        Assert.Equal(5, parts.Sum(line => line.Tax));
        Assert.Equal(7, parts.Sum(line => line.Cost));
    }

    [Fact]
    public void ReturnWithoutTaxPreservesDiscountAndSubtotal()
    {
        var amounts = SalesReturnAmounts.Calculate(4, 0, 2, 100, 20, 68.4m, 200, false);
        Assert.Equal(190, amounts.Subtotal);
        Assert.Equal(10, amounts.Discount);
        Assert.Equal(0, amounts.Tax);
        Assert.Equal(100, amounts.Cost);
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(3, 2, 2)]
    [InlineData(3, 0, 0)]
    public void InvalidQuantitiesCannotBeCalculated(decimal sold, decimal previous, decimal quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SalesReturnAmounts.Calculate(sold, previous, quantity, 10, 0, 0, 0, true));
    }

    [Fact]
    public void CancellationRestoresOnlyTheOriginalLineForRepeatedProducts()
    {
        InvoiceReturnBalance[] invoice = [new(1, 20, 1, 4, 40), new(2, 20, 1, 3, 30)];
        ReturnedLine[] returned = [new(2, 20, 1, 2, 20)];
        var result = SalesReturnReversal.Calculate(invoice, returned)!;
        Assert.Equal(invoice[0], result[0]);
        Assert.Equal(new InvoiceReturnBalance(2, 20, 1, 1, 10), result[1]);
    }

    [Fact]
    public void CancellationSubtractsTotalCostAndPreservesOtherReturns()
    {
        var result = SalesReturnReversal.Calculate([new(1, 20, 1, 5, 125)], [new(1, 20, 1, 3, 75)])!;
        Assert.Equal(2, result[0].Quantity);
        Assert.Equal(50, result[0].Cost);
    }

    [Theory]
    [InlineData(0, 20, 1, 2, 20)]
    [InlineData(1, 21, 1, 2, 20)]
    [InlineData(1, 20, 2, 2, 20)]
    [InlineData(1, 20, 1, 5, 20)]
    [InlineData(1, 20, 1, 2, 50)]
    public void CancellationRejectsAmbiguousOrInsufficientBalances(int order, int product, int unit, decimal quantity, decimal cost)
    {
        Assert.Null(SalesReturnReversal.Calculate([new(1, 20, 1, 4, 40)], [new(order, product, unit, quantity, cost)]));
    }

    [Fact]
    public void SecondReversalCannotConsumeTheSameQuantityAgain()
    {
        ReturnedLine[] returned = [new(1, 20, 1, 2, 20)];
        var first = SalesReturnReversal.Calculate([new(1, 20, 1, 2, 20)], returned)!;
        Assert.Null(SalesReturnReversal.Calculate(first, returned));
    }
}
