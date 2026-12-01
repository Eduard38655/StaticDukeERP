using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.InventoryProcesses;

/// <summary>
/// Órdenes de compra (12/102), compras (13/37) y devoluciones de compras (14/38). Llama a los procedimientos legacy
/// existentes tal cual (decisión del propietario), incluso con sus defectos documentados en
/// specs/migration/inventario-procesos-spec.md. La API calcula todos los importes; el navegador nunca envía totales.
/// </summary>
public sealed class PurchasingProcessService(
    IPurchasingProcessStore store,
    IProcedureExecutor executor,
    IOperationalContextAccessor contextAccessor)
{
    private const int MaximumLines = 300;

    public Task<IReadOnlyList<SupplierOption>> SearchSuppliersAsync(string? search, CancellationToken cancellationToken = default) =>
        store.SearchSuppliersAsync(Clean(search), cancellationToken);

    public Task<IReadOnlyList<ProductOption>> SearchProductsAsync(string? search, int? warehouseId, CancellationToken cancellationToken = default) =>
        store.SearchProductsAsync(Clean(search), warehouseId is > 0 and <= 255 ? warehouseId : null, cancellationToken);

    public async Task<IReadOnlyList<ProductUnitInfo>> GetUnitsAsync(int productId, CancellationToken cancellationToken = default) =>
        productId <= 0 ? [] : (await store.GetUnitsAsync([productId], cancellationToken)).Where(unit => unit.IsActive && unit.Factor > 0).ToArray();

    public Task<IReadOnlyList<CatalogOption>> GetWarehousesAsync(CancellationToken cancellationToken = default) =>
        store.GetWarehousesAsync(cancellationToken);

    public async Task<Result<EditablePurchaseOrder>> GetEditableOrderAsync(string number, CancellationToken cancellationToken = default)
    {
        if (!ProcessRules.ValidNumber(number)) return Result<EditablePurchaseOrder>.Failure(InvalidNumber("PurchaseOrders"));
        var order = await store.GetOrderAsync(number.Trim(), cancellationToken);
        if (IdentityError(order?.HeaderCount ?? 0, "PurchaseOrders", "la orden de compra") is { } error)
            return Result<EditablePurchaseOrder>.Failure(error);
        var reason = OrderLockReason(order!);
        return Result<EditablePurchaseOrder>.Success(new(order!.Number, order.Date, order.Reference, order.SupplierId, order.SupplierName,
            order.TaxMode, order.CurrencyId, order.Comment, order.Freight, order.Total, order.RawStatus, reason is null,
            reason is null, reason, order.Lines));
    }

    public async Task<Result<PurchaseQuote>> QuoteAsync(int taxMode, decimal freight, IReadOnlyList<PurchaseLineInput>? lines, CancellationToken cancellationToken = default)
    {
        var calculation = await CalculateAsync(taxMode, freight, lines, cancellationToken);
        return calculation.IsSuccess
            ? Result<PurchaseQuote>.Success(new(calculation.Value!.Totals, calculation.Value.Lines))
            : Result<PurchaseQuote>.Failure(calculation.Error);
    }

    public Task<Result<PurchaseDocumentSaved>> CreateOrderAsync(PurchaseOrderCommand command, CancellationToken cancellationToken = default) =>
        SaveOrderAsync(null, command, cancellationToken);

    public Task<Result<PurchaseDocumentSaved>> UpdateOrderAsync(string number, PurchaseOrderCommand command, CancellationToken cancellationToken = default) =>
        ProcessRules.ValidNumber(number) ? SaveOrderAsync(number.Trim(), command, cancellationToken)
            : Task.FromResult(Result<PurchaseDocumentSaved>.Failure(InvalidNumber("PurchaseOrders")));

    private async Task<Result<PurchaseDocumentSaved>> SaveOrderAsync(string? number, PurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Date < new DateOnly(1753, 1, 1) || command.SupplierId <= 0 || command.CurrencyId is < 1 or > 255
            || !ProcessRules.ValidText(command.Reference, 15) || !ProcessRules.ValidText(command.Comment, 200)
            || command.Freight < 0 || !ProcessRules.HasScale(command.Freight, 2))
            return Result<PurchaseDocumentSaved>.Failure(Invalid("PurchaseOrders", "Revise fecha, suplidor, moneda, referencia (15), comentario (200) y flete."));
        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<PurchaseDocumentSaved>.Failure(actor.Error);
        var supplier = await store.GetSupplierAsync(command.SupplierId, cancellationToken);
        if (supplier is null || !supplier.IsActive)
            return Result<PurchaseDocumentSaved>.Failure(Error.Validation("PurchaseOrders.InvalidSupplier", "El suplidor no existe o está inactivo."));
        if (number is not null)
        {
            var current = await store.GetOrderAsync(number, cancellationToken);
            if (IdentityError(current?.HeaderCount ?? 0, "PurchaseOrders", "la orden de compra") is { } identity)
                return Result<PurchaseDocumentSaved>.Failure(identity);
            // OC-B01/OC-B02: el SP reabre órdenes y no actualiza la moneda; la API rechaza esos casos antes de llamarlo.
            if (OrderLockReason(current!) is { } locked)
                return Result<PurchaseDocumentSaved>.Failure(Error.Conflict("PurchaseOrders.NotEditable", locked));
            if (current!.CurrencyId != command.CurrencyId)
                return Result<PurchaseDocumentSaved>.Failure(Error.Conflict("PurchaseOrders.CurrencyLocked",
                    "La moneda de una orden guardada no se puede cambiar (el procedimiento legacy no la actualiza)."));
        }
        var calculation = await CalculateAsync(command.TaxMode, command.Freight, command.Lines, cancellationToken);
        if (!calculation.IsSuccess) return Result<PurchaseDocumentSaved>.Failure(calculation.Error);
        var xml = PurchasingXml.Order(number ?? "", number is not null, command, actor.Value!, calculation.Value!);
        var outcome = await executor.ExecuteAsync(new ProcedureCall("dbo.pa_inv_ordenes_compras",
            [ProcedureParameter.Xml("cDetalle_xml", xml)], "DukeERP:purchase-orders",
            "SELECT COUNT(*) FROM dbo.invdbfordenes WHERE numord = @Number AND nulo = 0;", null), cancellationToken);
        var saved = ProcessRules.Interpret(outcome, "PurchaseOrders", number);
        return saved.IsSuccess
            ? Result<PurchaseDocumentSaved>.Success(new(saved.Value!, calculation.Value!.Totals, calculation.Value.Lines))
            : Result<PurchaseDocumentSaved>.Failure(saved.Error);
    }

    public async Task<Result<PurchaseDocumentSaved>> CreatePurchaseAsync(PurchaseCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Date < new DateOnly(1753, 1, 1) || command.SupplierId <= 0 || command.CurrencyId is < 1 or > 255
            || command.WarehouseId is < 1 or > 255 || command.ExchangeRate <= 0 || !ProcessRules.HasScale(command.ExchangeRate, 2)
            || !ProcessRules.ValidText(command.SupplierInvoice, 15) || !ProcessRules.ValidText(command.Ncf, 19)
            || !ProcessRules.ValidText(command.Comment, 200) || command.Freight < 0 || !ProcessRules.HasScale(command.Freight, 2)
            || (command.Credit && command.DueDate is { } due && due < command.Date)
            || (command.OrderNumber is not null && command.OrderNumber.Trim().Length > 10))
            return Result<PurchaseDocumentSaved>.Failure(Invalid("Purchases",
                "Revise fecha, suplidor, almacén, moneda/tasa, factura del suplidor (15), NCF (19), comentario (200), flete y vencimiento."));
        if (!command.GenerateInformalNcf && string.IsNullOrWhiteSpace(command.Ncf))
            return Result<PurchaseDocumentSaved>.Failure(Invalid("Purchases", "Indique el NCF del suplidor o genere un comprobante de compras."));
        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<PurchaseDocumentSaved>.Failure(actor.Error);
        var supplier = await store.GetSupplierAsync(command.SupplierId, cancellationToken);
        if (supplier is null || !supplier.IsActive || string.IsNullOrWhiteSpace(supplier.Name))
            return Result<PurchaseDocumentSaved>.Failure(Error.Validation("Purchases.InvalidSupplier", "El suplidor no existe o está inactivo."));
        if (!string.IsNullOrWhiteSpace(command.OrderNumber))
        {
            var order = await store.GetOrderAsync(command.OrderNumber.Trim(), cancellationToken);
            if (IdentityError(order?.HeaderCount ?? 0, "Purchases", "la orden de compra") is { } identity)
                return Result<PurchaseDocumentSaved>.Failure(identity);
            if (OrderLockReason(order!) is { } locked)
                return Result<PurchaseDocumentSaved>.Failure(Error.Conflict("Purchases.OrderNotReceivable", locked));
            if (order!.SupplierId != command.SupplierId)
                return Result<PurchaseDocumentSaved>.Failure(Error.Conflict("Purchases.OrderSupplierMismatch", "La orden pertenece a otro suplidor."));
        }
        var calculation = await CalculateAsync(command.TaxMode, command.Freight, command.Lines, cancellationToken);
        if (!calculation.IsSuccess) return Result<PurchaseDocumentSaved>.Failure(calculation.Error);
        if (calculation.Value!.Totals.Total <= 0)
            return Result<PurchaseDocumentSaved>.Failure(Invalid("Purchases", "El total de la compra debe ser mayor que cero."));
        var xml = PurchasingXml.Purchase(command, supplier, actor.Value!, calculation.Value);
        var outcome = await executor.ExecuteAsync(new ProcedureCall("dbo.pa_Inv_compras",
            [ProcedureParameter.Xml("cDetalle_xml", xml), ProcedureParameter.Xml("Contabilidad_xml", PurchasingXml.EmptyAccounting),
             ProcedureParameter.Xml("OrdenCompra_xml", PurchasingXml.OrderLinks(command.OrderNumber))],
            "DukeERP:purchases", "SELECT COUNT(*) FROM dbo.invdbfcompras WHERE numfac = @Number AND nulo = 0;", null), cancellationToken);
        var saved = ProcessRules.Interpret(outcome, "Purchases");
        return saved.IsSuccess
            ? Result<PurchaseDocumentSaved>.Success(new(saved.Value!, calculation.Value.Totals, calculation.Value.Lines))
            : Result<PurchaseDocumentSaved>.Failure(saved.Error);
    }

    public async Task<Result<ReturnablePurchase>> GetReturnableAsync(string purchaseNumber, CancellationToken cancellationToken = default)
    {
        if (!ProcessRules.ValidNumber(purchaseNumber)) return Result<ReturnablePurchase>.Failure(InvalidNumber("PurchaseReturns"));
        var purchase = await store.GetPurchaseAsync(purchaseNumber.Trim(), cancellationToken);
        if (IdentityError(purchase?.HeaderCount ?? 0, "PurchaseReturns", "la compra") is { } error)
            return Result<ReturnablePurchase>.Failure(error);
        var lines = Returnable(purchase!);
        var reason = purchase!.RawStatus != 0 ? "La compra está anulada."
            : lines.All(line => line.Available <= 0 || !line.Unique) ? "La compra no tiene cantidades disponibles para devolver." : null;
        return Result<ReturnablePurchase>.Success(new(purchase.Number, purchase.Date, purchase.SupplierId, purchase.SupplierName,
            purchase.Ncf, purchase.TaxMode, purchase.Credit == 1, purchase.CurrencyId, purchase.Total, reason is null, reason, lines));
    }

    public async Task<Result<PurchaseDocumentSaved>> CreateReturnAsync(PurchaseReturnCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Date < new DateOnly(1753, 1, 1) || !ProcessRules.ValidNumber(command.PurchaseNumber)
            || !ProcessRules.ValidText(command.CreditNoteNcf, 19) || !ProcessRules.ValidText(command.Note, 100, required: true)
            || command.Lines is null || command.Lines.Count is 0 or > MaximumLines
            || command.Lines.Any(line => line is null || line.ProductId <= 0 || line.Quantity <= 0
                || !ProcessRules.HasScale(line.Quantity, PurchaseCalculator.QuantityDecimals))
            || command.Lines.GroupBy(line => line.ProductId).Any(group => group.Count() > 1))
            return Result<PurchaseDocumentSaved>.Failure(Invalid("PurchaseReturns",
                "Revise fecha, compra, NCF (19), nota obligatoria (100) y cantidades (dos decimales, sin productos repetidos)."));
        var actor = ProcessRules.ResolveActor(contextAccessor);
        if (!actor.IsSuccess) return Result<PurchaseDocumentSaved>.Failure(actor.Error);
        var purchase = await store.GetPurchaseAsync(command.PurchaseNumber.Trim(), cancellationToken);
        if (IdentityError(purchase?.HeaderCount ?? 0, "PurchaseReturns", "la compra") is { } identity)
            return Result<PurchaseDocumentSaved>.Failure(identity);
        if (purchase!.RawStatus != 0)
            return Result<PurchaseDocumentSaved>.Failure(Error.Conflict("PurchaseReturns.PurchaseCanceled", "La compra está anulada."));
        var returnable = Returnable(purchase).ToDictionary(line => line.ProductId);
        var calculated = new List<ReturnLineCalculation>();
        foreach (var (input, index) in command.Lines.Select((line, index) => (line, index)))
        {
            if (!returnable.TryGetValue(input.ProductId, out var available) || !available.Unique)
                return Result<PurchaseDocumentSaved>.Failure(Error.Conflict("PurchaseReturns.LineNotReturnable",
                    $"El producto {input.ProductId} no se puede devolver desde esta compra."));
            if (input.Quantity > available.Available)
                return Result<PurchaseDocumentSaved>.Failure(Error.Conflict("PurchaseReturns.QuantityExceeded",
                    $"La cantidad a devolver de {available.Description} supera la disponible ({available.Available})."));
            var source = purchase.Lines.Single(line => line.ProductId == input.ProductId);
            calculated.Add(CalculateReturnLine(index + 1, source, input.Quantity, (PurchaseTaxMode)purchase.TaxMode));
        }
        var included = purchase.TaxMode == (int)PurchaseTaxMode.Included;
        var tax = calculated.Sum(line => line.Tax);
        var discount = calculated.Sum(line => line.Discount);
        var gross = calculated.Sum(line => line.Gross) - (included ? tax : 0);
        var totals = new ReturnTotals(gross, discount, tax, gross - discount + tax,
            calculated.Where(line => line.TaxRate > 0).Sum(line => line.Gross - line.Discount - (included ? line.Tax : 0)),
            calculated.Where(line => line.TaxRate == 0).Sum(line => line.Gross - line.Discount),
            calculated.Sum(line => ProcessRules.Round(line.UnitCost * line.Quantity)));
        var xml = PurchasingXml.Return(command, purchase, actor.Value!, calculated, totals);
        var outcome = await executor.ExecuteAsync(new ProcedureCall("dbo.pa_Inv_devoluciones_compras",
            [ProcedureParameter.Xml("cDetalle_xml", xml), ProcedureParameter.Xml("Contabilidad_xml", PurchasingXml.EmptyAccounting)],
            "DukeERP:purchase-returns", "SELECT COUNT(*) FROM dbo.invdbfdevcompras WHERE numdev = @Number AND nulo = 0;", null), cancellationToken);
        var saved = ProcessRules.Interpret(outcome, "PurchaseReturns");
        var lines = calculated.Select(line => new PurchaseLineCalculation(line.Position, line.ProductId, line.UnitId,
            returnable[line.ProductId].Description, line.Quantity, line.UnitPrice, line.Gross, line.Discount, line.DiscountPercent,
            line.TaxRate, line.Tax, line.UnitCost, line.Factor, line.Content, line.Gross - line.Discount)).ToArray();
        return saved.IsSuccess
            ? Result<PurchaseDocumentSaved>.Success(new(saved.Value!, new(totals.Gross, totals.Discount, totals.Tax, 0, totals.Total,
                totals.Taxed, totals.Exempt, totals.Cost), lines))
            : Result<PurchaseDocumentSaved>.Failure(saved.Error);
    }

    public static ReturnLineCalculation CalculateReturnLine(int position, StoredPurchaseLine source, decimal quantity, PurchaseTaxMode mode)
    {
        ArgumentNullException.ThrowIfNull(source);
        var gross = ProcessRules.Round(quantity * source.UnitPrice);
        var discount = source.Quantity == 0 ? 0 : ProcessRules.Round(source.Discount * quantity / source.Quantity);
        var percent = gross == 0 ? 0 : ProcessRules.Round(discount * 100m / gross);
        var rate = mode == PurchaseTaxMode.None ? 0 : source.TaxRate;
        var tax = mode switch
        {
            PurchaseTaxMode.Added => ProcessRules.Round((gross - discount) * rate / 100m),
            PurchaseTaxMode.Included => ProcessRules.Round((gross - discount) - (gross - discount) / (1 + rate / 100m)),
            _ => 0m,
        };
        return new(position, source.ProductId, source.UnitId, quantity, source.UnitPrice, gross, discount, percent, rate, tax,
            source.UnitCost, source.Factor, ProcessRules.Round(quantity * source.Factor, 4));
    }

    private static List<ReturnableLine> Returnable(StoredPurchase purchase) => purchase.Lines
        .GroupBy(line => line.ProductId)
        .Select(group =>
        {
            var line = group.First();
            // pa_Inv_devoluciones_compras acumula Candev por producto sin distinguir renglón; con productos repetidos
            // no puede saberse qué renglón quedó afectado, por eso esos productos no se ofrecen.
            var unique = group.Count() == 1;
            return new ReturnableLine(line.ProductId, line.UnitId, line.Description, line.Quantity, line.Returned,
                unique ? Math.Max(0, line.Quantity - line.Returned) : 0, line.UnitPrice, line.TaxRate, line.UnitCost, unique);
        }).ToList();

    private async Task<Result<PurchaseCalculation>> CalculateAsync(int taxMode, decimal freight, IReadOnlyList<PurchaseLineInput>? lines, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(typeof(PurchaseTaxMode), taxMode) || lines is null || lines.Count is 0 or > MaximumLines
            || freight < 0 || !ProcessRules.HasScale(freight, 2)
            || lines.Any(line => line is null || line.ProductId <= 0 || line.UnitId <= 0 || line.Quantity <= 0 || line.UnitPrice < 0
                || line.Discount < 0 || !ProcessRules.HasScale(line.Quantity, PurchaseCalculator.QuantityDecimals)
                || !ProcessRules.HasScale(line.UnitPrice, PurchaseCalculator.PriceDecimals) || !ProcessRules.HasScale(line.Discount, 2)
                || line.Quantity * line.UnitPrice > ProcessRules.MaximumAmount || line.Discount > ProcessRules.Round(line.Quantity * line.UnitPrice)))
            return Result<PurchaseCalculation>.Failure(Invalid("Purchasing",
                $"Revise tipo de ITBIS y renglones (1 a {MaximumLines}; cantidad positiva con 2 decimales, precio con 5, descuento no mayor que el importe)."));
        // pa_Inv_devoluciones_compras acumula devoluciones por producto: se impiden productos repetidos en un documento.
        if (lines.GroupBy(line => line.ProductId).Any(group => group.Count() > 1))
            return Result<PurchaseCalculation>.Failure(Invalid("Purchasing", "No repita el mismo producto en varios renglones."));
        var units = await store.GetUnitsAsync(lines.Select(line => line.ProductId).Distinct().ToArray(), cancellationToken);
        var rate = await store.GetTaxRateAsync(cancellationToken);
        var sources = new List<PurchaseLineSource>(lines.Count);
        foreach (var line in lines)
        {
            var unit = units.FirstOrDefault(item => item.ProductId == line.ProductId && item.UnitId == line.UnitId);
            if (unit is null || !unit.IsActive || unit.Factor <= 0)
                return Result<PurchaseCalculation>.Failure(Error.Validation("Purchasing.InvalidProduct",
                    $"El producto {line.ProductId} o su unidad {line.UnitId} no existe o está inactivo."));
            sources.Add(new(line.ProductId, line.UnitId, unit.ProductName, line.Quantity, line.UnitPrice, line.Discount,
                unit.Taxed ? rate : 0, unit.Factor));
        }
        return Result<PurchaseCalculation>.Success(PurchaseCalculator.Calculate(sources, (PurchaseTaxMode)taxMode, freight));
    }

    public static string? OrderLockReason(StoredOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        return order.RawStatus != 0 ? "La orden está anulada."
            : order.OrderStatus != 0 || order.LinkedPurchase.Length != 0 || order.Processed.Length != 0
                ? "La orden ya fue recibida o procesada en una compra."
            : order.Lines.Any(line => line.Received != 0) ? "La orden tiene cantidades recibidas."
            // QA real: la orden legacy F000000001 guarda Tipitb 0 (fuera de 1/2/3); recalcularla cambiaría sus importes.
            : !Enum.IsDefined(typeof(PurchaseTaxMode), order.TaxMode)
                ? $"La orden guarda un tipo de ITBIS legacy ({order.TaxMode}) que la web no puede recalcular sin cambiar sus importes."
            : null;
    }

    internal static Error? IdentityError(int count, string prefix, string label) => count switch
    {
        0 => Error.NotFound($"{prefix}.NotFound", $"No se encontró {label}."),
        > 1 => Error.Conflict($"{prefix}.AmbiguousNumber", $"El número identifica más de un documento ({label})."),
        _ => null,
    };

    private static string? Clean(string? search) => string.IsNullOrWhiteSpace(search) ? null : search.Trim()[..Math.Min(search.Trim().Length, 100)];
    private static Error Invalid(string prefix, string message) => Error.Validation($"{prefix}.InvalidRequest", message);
    private static Error InvalidNumber(string prefix) => Error.Validation($"{prefix}.InvalidNumber", "El número del documento no es válido.");
}
