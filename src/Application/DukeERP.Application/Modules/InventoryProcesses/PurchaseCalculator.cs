namespace DukeERP.Application.Modules.InventoryProcesses;

/// <summary>Tipo de ITBIS de compras/órdenes (pa_Inv_compras: 1 sin ITBIS, 2 incluido, 3 sumado).</summary>
public enum PurchaseTaxMode
{
    None = 1,
    Included = 2,
    Added = 3,
}

public sealed record PurchaseLineSource(
    int ProductId, int UnitId, string Description, decimal Quantity, decimal UnitPrice, decimal Discount,
    decimal TaxRate, decimal Factor);

public sealed record PurchaseLineCalculation(
    int Position, int ProductId, int UnitId, string Description, decimal Quantity, decimal UnitPrice,
    decimal Gross, decimal Discount, decimal DiscountPercent, decimal TaxRate, decimal Tax, decimal UnitCost,
    decimal Factor, decimal Content, decimal Net);

public sealed record PurchaseTotals(
    decimal Subtotal, decimal Discount, decimal Tax, decimal Freight, decimal Total, decimal Taxed, decimal Exempt, decimal Cost);

public sealed record PurchaseCalculation(IReadOnlyList<PurchaseLineCalculation> Lines, PurchaseTotals Totals);

/// <summary>
/// Reglas de importes de compras reconstruidas desde 8.892 renglones históricos de invdbfdetcompras (2024-2026):
/// Monimp = R(cantidad × precio) [confirmada 100 %]; Monitb = R((Monimp − Mondes) × tasa) para ITBIS sumado [93 %];
/// costo unitario = R(precio × (1 + tasa) − Mondes / cantidad) para sumado y R(precio − Mondes / cantidad) para
/// sin ITBIS/incluido (misma fórmula del costo maestro en pa_Inv_compras); Totfac = Subtot − Totdes + Totitb + Totfle
/// [confirmada 100 %]. El modo incluido no tiene historial de compras y se infiere de la única orden guardada.
/// </summary>
public static class PurchaseCalculator
{
    public const int QuantityDecimals = 2;
    public const int PriceDecimals = 5;

    public static PurchaseCalculation Calculate(IReadOnlyList<PurchaseLineSource> lines, PurchaseTaxMode mode, decimal freight)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var results = new List<PurchaseLineCalculation>(lines.Count);
        foreach (var (line, index) in lines.Select((line, index) => (line, index)))
        {
            var gross = ProcessRules.Round(line.Quantity * line.UnitPrice);
            var discount = ProcessRules.Round(line.Discount);
            var percent = gross == 0 ? 0 : ProcessRules.Round(discount * 100m / gross);
            var rate = mode == PurchaseTaxMode.None ? 0m : line.TaxRate;
            var perUnitDiscount = line.Quantity == 0 ? 0 : discount / line.Quantity;
            decimal tax, cost, net;
            switch (mode)
            {
                case PurchaseTaxMode.Added:
                    tax = ProcessRules.Round((gross - discount) * rate / 100m);
                    cost = ProcessRules.Round(line.UnitPrice * (1 + rate / 100m) - perUnitDiscount);
                    net = gross - discount;
                    break;
                case PurchaseTaxMode.Included:
                    var included = gross - discount;
                    tax = ProcessRules.Round(included - included / (1 + rate / 100m));
                    cost = ProcessRules.Round(line.UnitPrice - perUnitDiscount);
                    net = included - tax;
                    break;
                default:
                    tax = 0;
                    cost = ProcessRules.Round(line.UnitPrice - perUnitDiscount);
                    net = gross - discount;
                    break;
            }
            results.Add(new(index + 1, line.ProductId, line.UnitId, line.Description, line.Quantity, line.UnitPrice,
                gross, discount, percent, rate, tax, cost, line.Factor, ProcessRules.Round(line.Quantity * line.Factor, 4), net));
        }

        var grossTotal = results.Sum(line => line.Gross);
        var discountTotal = results.Sum(line => line.Discount);
        var taxTotal = results.Sum(line => line.Tax);
        var subtotal = mode == PurchaseTaxMode.Included ? grossTotal - taxTotal : grossTotal;
        var total = subtotal - discountTotal + taxTotal + freight;
        var taxed = results.Where(line => line.TaxRate > 0).Sum(line => line.Net);
        var exempt = results.Where(line => line.TaxRate == 0).Sum(line => line.Net);
        var totalCost = results.Sum(line => ProcessRules.Round(line.UnitCost * line.Quantity));
        return new(results, new(subtotal, discountTotal, taxTotal, freight, total, taxed, exempt, totalCost));
    }
}
