using System.Globalization;
using System.Xml.Linq;

namespace DukeERP.Application.Modules.InventoryProcesses;

/// <summary>XML exacto que leen pa_inv_ordenes_compras, pa_Inv_compras y pa_Inv_devoluciones_compras.</summary>
public static class PurchasingXml
{
    public static string Order(string number, bool modify, PurchaseOrderCommand command, ProcessActor actor, PurchaseCalculation calculation)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(calculation);
        var totals = calculation.Totals;
        return new XElement("Encabezado",
            new XElement("Numord", number),
            new XElement("Proceso", modify ? "MODIFICAR" : "INSERTAR"),
            new XElement("Fecord", ProcessRules.Date(command.Date)),
            new XElement("Reford", command.Reference.Trim()),
            new XElement("Codsup", command.SupplierId),
            new XElement("Tipord", 0),
            new XElement("Codusu", actor.UserId),
            new XElement("Sucursal", actor.Branch),
            new XElement("Moneda", command.CurrencyId),
            new XElement("Tipitb", command.TaxMode),
            new XElement("Comord", command.Comment.Trim()),
            new XElement("Totord", totals.Total),
            new XElement("Totdes", totals.Discount),
            new XElement("Totitb", totals.Tax),
            new XElement("Totfle", totals.Freight),
            new XElement("Subtot", totals.Subtotal),
            new XElement("Totcos", totals.Cost),
            calculation.Lines.Select(line => new XElement("Detalle",
                new XElement("Codpro", line.ProductId),
                new XElement("Canord", line.Quantity),
                new XElement("Preord", line.UnitPrice),
                new XElement("Mondes", line.Discount),
                new XElement("Coduni", line.UnitId),
                new XElement("Monitb", line.Tax),
                new XElement("Moncos", line.UnitCost),
                new XElement("Monimp", line.Gross),
                new XElement("Orden", line.Position),
                new XElement("Pordes", line.DiscountPercent),
                new XElement("Despro", Truncate(line.Description, 200)),
                new XElement("Conuni", line.Factor),
                new XElement("Contenido", line.Content))))
            .ToString(SaveOptions.DisableFormatting);
    }

    public static string Purchase(PurchaseCommand command, SupplierOption supplier, ProcessActor actor, PurchaseCalculation calculation)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(supplier);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(calculation);
        var totals = calculation.Totals;
        var due = command.Credit ? command.DueDate ?? command.Date : command.Date;
        return new XElement("Encabezado",
            new XElement("Numfac", ""),
            new XElement("Proceso", "INSERTAR"),
            new XElement("Tipo_ncf", command.GenerateInformalNcf ? "11" : ""),
            new XElement("Nomsup", Truncate(supplier.Name, 100)),
            new XElement("Codtra", ""),
            new XElement("Ncffac", command.GenerateInformalNcf ? "" : command.Ncf.Trim()),
            new XElement("Ordfac", OrderReference(command.OrderNumber)),
            new XElement("Fecfac", ProcessRules.Date(command.Date)),
            new XElement("Reffac", command.SupplierInvoice.Trim()),
            new XElement("Codsup", supplier.Id),
            new XElement("Codcon", supplier.ConditionId),
            new XElement("Codusu", actor.UserId),
            new XElement("Tipitb", command.TaxMode),
            new XElement("Tipfac", command.Credit ? 1 : 0),
            new XElement("Sucursal", actor.Branch),
            new XElement("Moneda", command.CurrencyId),
            new XElement("Codalm", command.WarehouseId),
            new XElement("NoAfectaInventario", 0),
            new XElement("Generarncf_informal", command.GenerateInformalNcf ? 1 : 0),
            new XElement("Venfac", ProcessRules.Date(due)),
            new XElement("Totfac", totals.Total),
            new XElement("Totdes", totals.Discount),
            new XElement("Totitb", totals.Tax),
            new XElement("Totfle", totals.Freight),
            new XElement("Totcos", totals.Cost),
            new XElement("Comfac", command.Comment.Trim()),
            new XElement("Subtot", totals.Subtotal),
            new XElement("Feccan", "1900-01-01"),
            new XElement("Notcan", ""),
            new XElement("Usucan", 0),
            new XElement("Totdev", 0),
            new XElement("Totcxp", totals.Total),
            new XElement("Codgas", supplier.ExpenseCode),
            new XElement("Tasa", command.ExchangeRate),
            new XElement("Cierre", 0),
            new XElement("Sumfle", 0),
            new XElement("Confac", ""),
            new XElement("Refreg", ""),
            new XElement("Totgra", totals.Taxed),
            new XElement("Totgraesp", 0),
            new XElement("Totexe", totals.Exempt),
            new XElement("Totalrecargo", 0),
            new XElement("Totalisrretenido", 0),
            new XElement("Totalitbisretenido", 0),
            new XElement("Notre1", ""), new XElement("Notre2", ""), new XElement("Notre3", ""),
            calculation.Lines.Select(line => new XElement("Detalle",
                new XElement("Codpro", line.ProductId),
                new XElement("Cancom", line.Quantity),
                new XElement("Precom", line.UnitPrice),
                new XElement("Mondes", line.Discount),
                new XElement("Coduni", line.UnitId),
                new XElement("Monitb", line.Tax),
                new XElement("Moncos", line.UnitCost),
                new XElement("Monimp", line.Gross),
                new XElement("Numord", line.Position),
                new XElement("Pordes", line.DiscountPercent),
                new XElement("Tasa_itbis", line.TaxRate),
                new XElement("Canent", 0),
                new XElement("Contenido", line.Content),
                new XElement("Conuni", line.Factor),
                new XElement("Montoitbisretenido", 0),
                new XElement("Montoisrretenido", 0),
                new XElement("Recargomonto", 0),
                new XElement("Recargoporcentaje", 0),
                // pa_inv_registros lee Cantidad/Precio: el historial de COMPRAS guarda cantidad comprada y costo unitario.
                new XElement("Cantidad", line.Quantity),
                new XElement("Precio", line.UnitCost))))
            .ToString(SaveOptions.DisableFormatting);
    }

    public static string OrderLinks(string? orderNumber) => string.IsNullOrWhiteSpace(orderNumber)
        ? "<Encabezado />"
        : new XElement("Encabezado", new XElement("Detalle", new XElement("Numord", orderNumber.Trim()))).ToString(SaveOptions.DisableFormatting);

    /// <summary>XML de contabilidad vacío: sin Codtip el procedimiento no genera asiento (pendiente documentado).</summary>
    public const string EmptyAccounting = "<Encabezado />";

    public static string Return(PurchaseReturnCommand command, StoredPurchase purchase, ProcessActor actor,
        IReadOnlyList<ReturnLineCalculation> lines, ReturnTotals totals)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(purchase);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(totals);
        var credit = purchase.Credit == 1;
        return new XElement("Encabezado",
            new XElement("Fecdev", ProcessRules.Date(command.Date)),
            new XElement("Refdev", purchase.Number),
            new XElement("Ncfdev", command.CreditNoteNcf.Trim()),
            new XElement("Ncffac", purchase.Ncf),
            new XElement("Notdev", command.Note.Trim()),
            new XElement("Nomsup", Truncate(purchase.SupplierName, 100)),
            new XElement("Codsup", purchase.SupplierId),
            new XElement("Codusu", actor.UserId),
            new XElement("Sucursal", actor.Branch),
            new XElement("Codalm", purchase.WarehouseId),
            new XElement("Moneda", purchase.CurrencyId),
            new XElement("Tasa", purchase.ExchangeRate),
            new XElement("Tipfac", purchase.Credit),
            new XElement("Tipdev", 3),
            new XElement("Totdev", totals.Total),
            new XElement("Totitb", totals.Tax),
            new XElement("Totimp", totals.Gross),
            new XElement("Totgra", totals.Taxed),
            new XElement("Totgraesp", 0),
            new XElement("Totexe", totals.Exempt),
            new XElement("Totcos", totals.Cost),
            new XElement("Totefe", 0),
            new XElement("Totvou", credit ? 0 : totals.Total),
            new XElement("Totcre", credit ? totals.Total : 0),
            lines.Select(line => new XElement("Detalle",
                new XElement("Codpro", line.ProductId),
                new XElement("Candev", line.Quantity),
                new XElement("Predev", line.UnitPrice),
                new XElement("Coduni", line.UnitId),
                new XElement("Monitb", line.Tax),
                new XElement("Monimp", line.Gross),
                new XElement("Moncos", line.UnitCost),
                new XElement("Contenido", line.Content),
                new XElement("Conuni", line.Factor),
                new XElement("Tasa_itbis", line.TaxRate),
                new XElement("Mondes", line.Discount),
                new XElement("Pordes", line.DiscountPercent),
                new XElement("Mongra", line.TaxRate > 0 ? line.Gross - line.Discount : 0),
                new XElement("Mongraesp", 0),
                new XElement("Monexe", line.TaxRate > 0 ? 0 : line.Gross - line.Discount),
                new XElement("Numord", line.Position),
                new XElement("Itbpro", line.TaxRate > 0 ? 1 : 0),
                // pa_inv_registros: el historial "DEV. DE COMPRA" guarda cantidad devuelta y Predev como precio.
                new XElement("Cantidad", line.Quantity),
                new XElement("Precio", line.UnitPrice))))
            .ToString(SaveOptions.DisableFormatting);
    }

    internal static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];

    /// <summary>
    /// invdbfcompras.ordfac es int y pa_Inv_compras copia ahí Ordfac: se envía la parte numérica del número de orden
    /// (F000000002 → 2). Regla inferida (QA real 2026-11-05: el número completo hacía fallar el SP); el vínculo efectivo
    /// con la orden lo marca OrdenCompra_xml.
    /// </summary>
    public static int OrderReference(string? orderNumber)
    {
        var digits = new string((orderNumber ?? string.Empty).Where(char.IsAsciiDigit).ToArray()).TrimStart('0');
        return digits.Length is > 0 and <= 9 ? int.Parse(digits, CultureInfo.InvariantCulture) : 0;
    }
}

public sealed record ReturnLineCalculation(
    int Position, int ProductId, int UnitId, decimal Quantity, decimal UnitPrice, decimal Gross, decimal Discount,
    decimal DiscountPercent, decimal TaxRate, decimal Tax, decimal UnitCost, decimal Factor, decimal Content);

public sealed record ReturnTotals(decimal Gross, decimal Discount, decimal Tax, decimal Total, decimal Taxed, decimal Exempt, decimal Cost);
