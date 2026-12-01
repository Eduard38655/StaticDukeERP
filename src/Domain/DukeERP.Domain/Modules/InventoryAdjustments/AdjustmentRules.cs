namespace DukeERP.Domain.Modules.InventoryAdjustments;

public static class AdjustmentRules
{
    public const decimal MaximumValue = 9_999_999_999_999_999.99m;

    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static bool IsValidLine(decimal quantity, decimal price) =>
        quantity > 0 && quantity <= MaximumValue && price >= 0 && price <= MaximumValue &&
        quantity == Round(quantity) && price == Round(price) &&
        (price == 0 || quantity <= MaximumValue / price);

    public static bool HasStock(decimal balance, decimal quantity, bool isEntry) =>
        isEntry || balance >= quantity;
}
