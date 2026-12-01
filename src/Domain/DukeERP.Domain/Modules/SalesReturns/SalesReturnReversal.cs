namespace DukeERP.Domain.Modules.SalesReturns;

public sealed record InvoiceReturnBalance(int Order, int ProductId, int UnitId, decimal Quantity, decimal Cost);

public sealed record ReturnedLine(int Order, int ProductId, int UnitId, decimal Quantity, decimal Cost);

public static class SalesReturnReversal
{
    public static IReadOnlyList<InvoiceReturnBalance>? Calculate(
        IReadOnlyList<InvoiceReturnBalance> invoice,
        IReadOnlyList<ReturnedLine> returned)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(returned);
        if (returned.Count == 0 || invoice.Select(line => line.Order).Distinct().Count() != invoice.Count ||
            returned.Any(line => line.Order <= 0 || line.Quantity <= 0 || line.Cost < 0))
        {
            return null;
        }

        var balances = invoice.ToDictionary(line => line.Order);
        foreach (var line in returned)
        {
            if (!balances.TryGetValue(line.Order, out var balance) || balance.ProductId != line.ProductId ||
                balance.UnitId != line.UnitId || balance.Quantity < line.Quantity)
            {
                return null;
            }

            // cosdev is numeric(18,4); each addition by the legacy procedure is rounded to that scale.
            var cost = decimal.Round(line.Cost, 4, MidpointRounding.AwayFromZero);
            if (balance.Cost < cost) return null;
            balances[line.Order] = balance with { Quantity = balance.Quantity - line.Quantity, Cost = balance.Cost - cost };
        }

        return invoice.Select(line => balances[line.Order]).ToArray();
    }
}
