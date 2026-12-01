namespace DukeERP.Domain.Modules.SalesReturns;

public sealed record SalesReturnAmounts(decimal Discount, decimal Subtotal, decimal Tax, decimal Cost)
{
    public static SalesReturnAmounts Calculate(
        decimal soldQuantity,
        decimal returnedQuantity,
        decimal quantity,
        decimal unitPrice,
        decimal discount,
        decimal tax,
        decimal cost,
        bool returnTax)
    {
        if (soldQuantity <= 0 || returnedQuantity < 0 || quantity <= 0 || quantity > soldQuantity - returnedQuantity)
            throw new ArgumentOutOfRangeException(nameof(quantity));

        // Cumulative proportions allocate the final cent consistently across partial returns.
        var previous = returnedQuantity / soldQuantity;
        var current = (returnedQuantity + quantity) / soldQuantity;
        var returnedDiscount = Proportion(discount, current) - Proportion(discount, previous);
        var originalSubtotal = Round(soldQuantity * unitPrice - discount);
        return new SalesReturnAmounts(returnedDiscount, Proportion(originalSubtotal, current) - Proportion(originalSubtotal, previous),
            returnTax ? Proportion(tax, current) - Proportion(tax, previous) : 0,
            Proportion(cost, current) - Proportion(cost, previous));
    }

    private static decimal Proportion(decimal amount, decimal fraction) => Round(amount * fraction);
    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
