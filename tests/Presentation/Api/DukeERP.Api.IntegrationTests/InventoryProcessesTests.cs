using System.Globalization;
using System.Reflection;
using System.Xml.Linq;
using DukeERP.Api.Controllers;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class InventoryProcessesTests
{
    private static readonly DateOnly Today = new(2026, 11, 5);

    [Theory]
    [InlineData("F000000002", 2)]
    [InlineData("F000012345", 12345)]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("F000000000", 0)]
    public void PurchaseOrderReferenceFitsTheIntegerOrdfacColumn(string? orderNumber, int expected)
    {
        // QA real 2026-11-05: invdbfcompras.ordfac es int; enviar "F000000002" hacía fallar pa_Inv_compras.
        Assert.Equal(expected, PurchasingXml.OrderReference(orderNumber));
    }

    [Fact]
    public void PurchaseCalculatorReproducesStoredHistoricalPurchaseLines()
    {
        // Renglones guardados de G000010650 (ITBIS sumado): Monimp, Monitb y Moncos.
        var result = PurchaseCalculator.Calculate(
        [
            new(415, 1, "A", 320m, 94m, 0m, 18m, 1m),
            new(1, 1, "B", 60m, 446.14m, 0.26m, 18m, 1m),
            new(2, 1, "C", 2m, 850m, 0.01m, 18m, 1m),
        ], PurchaseTaxMode.Added, 0m);
        Assert.Equal([30080.00m, 26768.40m, 1700.00m], result.Lines.Select(line => line.Gross));
        Assert.Equal([5414.40m, 4818.27m, 306.00m], result.Lines.Select(line => line.Tax));
        Assert.Equal([110.92m, 526.44m, 1003.00m], result.Lines.Select(line => line.UnitCost));
        var totals = result.Totals;
        Assert.Equal(totals.Subtotal - totals.Discount + totals.Tax + totals.Freight, totals.Total);
        Assert.Equal(totals.Subtotal - totals.Discount, totals.Taxed);
    }

    [Fact]
    public void IncludedTaxReproducesTheStoredPurchaseOrder()
    {
        var result = PurchaseCalculator.Calculate([new(1837, 2, "Aceite", 900m, 1m, 0m, 18m, 1m)], PurchaseTaxMode.Included, 0m);
        Assert.Equal(137.29m, result.Totals.Tax);
        Assert.Equal(762.71m, result.Totals.Subtotal);
        Assert.Equal(900m, result.Totals.Total);
        var none = PurchaseCalculator.Calculate([new(1, 1, "X", 300m, 10.16m, 1.20m, 18m, 1m)], PurchaseTaxMode.None, 5m);
        Assert.Equal(0m, none.Totals.Tax);
        Assert.Equal(10.16m, none.Lines[0].UnitCost);
        Assert.Equal(3048m - 1.20m + 5m, none.Totals.Total);
    }

    [Fact]
    public async Task PurchaseIsSentToTheLegacyProcedureWithInvariantXmlAndServerTotals()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("es-ES");
        try
        {
            var (service, _, executor) = Purchasing();
            var result = await service.CreatePurchaseAsync(new PurchaseCommand
            {
                Date = Today, SupplierId = 8, SupplierInvoice = "PB-1", Ncf = "E310000000001", WarehouseId = 1,
                DueDate = Today.AddDays(30), Lines = [new() { ProductId = 415, UnitId = 1, Quantity = 320m, UnitPrice = 94m }],
            });
            Assert.True(result.IsSuccess, result.Error.Description);
            Assert.Equal("G000000001", result.Value!.Number);
            var call = Assert.Single(executor.Calls);
            Assert.Equal("dbo.pa_Inv_compras", call.Procedure);
            Assert.Equal(["cDetalle_xml", "Contabilidad_xml", "OrdenCompra_xml"], call.Parameters.Select(parameter => parameter.Name));
            var xml = XElement.Parse((string)call.Parameters[0].Value!);
            Assert.Equal(35494.40m, D(xml.Element("Totfac")));
            Assert.Equal("1", xml.Element("Tipfac")!.Value);
            Assert.Equal("7", xml.Element("Codusu")!.Value);
            Assert.Equal("E310000000001", xml.Element("Ncffac")!.Value);
            var line = xml.Element("Detalle")!;
            Assert.Equal("320", line.Element("Cantidad")!.Value);
            Assert.Equal(110.92m, D(line.Element("Precio")));
            Assert.Equal(5414.40m, D(line.Element("Monitb")));
            Assert.Equal("<Encabezado />", call.Parameters[2].Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task PurchaseValidationRunsBeforeTheProcedure()
    {
        var (service, _, executor) = Purchasing();
        var noNcf = await service.CreatePurchaseAsync(new PurchaseCommand
        {
            Date = Today, SupplierId = 8, Lines = [new() { ProductId = 415, UnitId = 1, Quantity = 1m, UnitPrice = 1m }],
        });
        var repeated = await service.CreatePurchaseAsync(new PurchaseCommand
        {
            Date = Today, SupplierId = 8, Ncf = "B0100000001",
            Lines = [new() { ProductId = 415, UnitId = 1, Quantity = 1m, UnitPrice = 1m }, new() { ProductId = 415, UnitId = 1, Quantity = 2m, UnitPrice = 1m }],
        });
        var scale = await service.CreatePurchaseAsync(new PurchaseCommand
        {
            Date = Today, SupplierId = 8, Ncf = "B0100000001",
            Lines = [new() { ProductId = 415, UnitId = 1, Quantity = 1.001m, UnitPrice = 1m }],
        });
        var unknown = await service.CreatePurchaseAsync(new PurchaseCommand
        {
            Date = Today, SupplierId = 8, Ncf = "B0100000001",
            Lines = [new() { ProductId = 999, UnitId = 1, Quantity = 1m, UnitPrice = 1m }],
        });
        Assert.All([noNcf, repeated, scale, unknown], result => Assert.Equal(ErrorType.Validation, result.Error.Type));
        Assert.Empty(executor.Calls);
    }

    [Theory]
    [InlineData(1, 0, "", "")]
    [InlineData(0, 1, "G000000009", "G000000009")]
    public async Task OrderUpdateRejectsCanceledOrProcessedOrdersBeforeTheProcedure(int status, int orderStatus, string linked, string processed)
    {
        var (service, store, executor) = Purchasing();
        store.Order = Order() with { RawStatus = status, OrderStatus = orderStatus, LinkedPurchase = linked, Processed = processed };
        var result = await service.UpdateOrderAsync("F000000001", OrderCommand());
        Assert.Equal("PurchaseOrders.NotEditable", result.Error.Code);
        Assert.Empty(executor.Calls);
        store.Order = Order();
        var currency = await service.UpdateOrderAsync("F000000001", OrderCommand() with { CurrencyId = 2 });
        Assert.Equal("PurchaseOrders.CurrencyLocked", currency.Error.Code);
        Assert.Empty(executor.Calls);
    }

    [Fact]
    public async Task LegacyOrdersWithUnknownTaxModeAreNotRecalculated()
    {
        var (service, store, executor) = Purchasing();
        store.Order = Order() with { TaxMode = 0 };
        var editable = await service.GetEditableOrderAsync("F000000001");
        Assert.False(editable.Value!.CanEdit);
        Assert.False(editable.Value.CanReceive);
        Assert.Equal("PurchaseOrders.NotEditable", (await service.UpdateOrderAsync("F000000001", OrderCommand())).Error.Code);
        Assert.Empty(executor.Calls);
    }

    [Fact]
    public async Task OrderUpdateSendsModifyWithTheExistingNumber()
    {
        var (service, store, executor) = Purchasing();
        store.Order = Order();
        executor.Next = new("F000000001", null, false);
        var result = await service.UpdateOrderAsync("F000000001", OrderCommand());
        Assert.True(result.IsSuccess, result.Error.Description);
        var xml = XElement.Parse((string)Assert.Single(executor.Calls).Parameters[0].Value!);
        Assert.Equal("MODIFICAR", xml.Element("Proceso")!.Value);
        Assert.Equal("F000000001", xml.Element("Numord")!.Value);
        Assert.Equal("1", xml.Element("Detalle")!.Element("Orden")!.Value);
    }

    [Fact]
    public async Task ReturnUsesStoredPurchaseValuesAndRespectsAvailableQuantity()
    {
        var (service, store, executor) = Purchasing();
        store.Purchase = new("G000010650", Today, 8, "CASTALOSA", "E310000356862", 3, 1, 1, 1m, 1, 0, 1, 35494.40m,
            [new(1, 415, 1, "Filtro", 320m, 20m, 94m, 0m, 18m, 5414.40m, 110.92m, 1m)], 1);
        var exceeded = await service.CreateReturnAsync(new PurchaseReturnCommand
        {
            Date = Today, PurchaseNumber = "G000010650", Note = "Defecto", Lines = [new() { ProductId = 415, Quantity = 301m }],
        });
        Assert.Equal("PurchaseReturns.QuantityExceeded", exceeded.Error.Code);
        Assert.Empty(executor.Calls);
        executor.Next = new("H000000033", null, false);
        var result = await service.CreateReturnAsync(new PurchaseReturnCommand
        {
            Date = Today, PurchaseNumber = "G000010650", Note = "Defecto", CreditNoteNcf = "E340000000001",
            Lines = [new() { ProductId = 415, Quantity = 10m }],
        });
        Assert.True(result.IsSuccess, result.Error.Description);
        var xml = XElement.Parse((string)Assert.Single(executor.Calls).Parameters[0].Value!);
        Assert.Equal("G000010650", xml.Element("Refdev")!.Value);
        Assert.Equal(1109.20m, D(xml.Element("Totdev")));
        Assert.Equal(1109.20m, D(xml.Element("Totcre")));
        Assert.Equal(940.00m, D(xml.Element("Detalle")!.Element("Monimp")));
        Assert.Equal(169.20m, D(xml.Element("Detalle")!.Element("Monitb")));
    }

    [Theory]
    [InlineData(CancellableDocument.Purchase, "dbo.pa_Inv_compras_cancelacion", "Numfac,Notcan,Feccan,Usucan,Codanu,Sucursal")]
    [InlineData(CancellableDocument.PurchaseReturn, "dbo.pa_Inv_devoluciones_compras_cancelacion", "Numdev,Notcan,Feccan,Usucan,Sucursal,Refdev")]
    [InlineData(CancellableDocument.Invoice, "dbo.pa_inv_factura_cancelacion", "Numfac,Notcan,Feccan,Usucan,Codanu,Sucursal")]
    [InlineData(CancellableDocument.DeliveryNote, "dbo.pa_inv_conduces_cancelacion", "Numcon,Numfac,Notcan,Feccan,Usucan,Codanu,Sucursal")]
    public async Task CancellationsCallTheLegacyProcedureWithItsExactParameters(CancellableDocument document, string procedure, string names)
    {
        var store = new FakeStore { Header = new(1, 0, 2, "G000000001") };
        var executor = new FakeExecutor { Next = new("X000000001", null, false) };
        var service = new DocumentCancellationService(store, executor, new Context());
        var result = await service.CancelAsync(document, "X000000001", new CancelDocumentCommand { Date = Today, Reason = "Error de captura" });
        Assert.True(result.IsSuccess, result.Error.Description);
        var call = Assert.Single(executor.Calls);
        Assert.Equal(procedure, call.Procedure);
        Assert.Equal(names.Split(','), call.Parameters.Select(parameter => parameter.Name));
        Assert.Equal(7, call.Parameters.Single(parameter => parameter.Name == "Usucan").Value);
        Assert.Equal((byte)2, call.Parameters.Single(parameter => parameter.Name == "Sucursal").Value);
    }

    [Fact]
    public async Task CancellationRejectsCanceledAmbiguousAndInvalidRequestsBeforeTheProcedure()
    {
        var executor = new FakeExecutor();
        var store = new FakeStore { Header = new(1, 1, 1, "") };
        var service = new DocumentCancellationService(store, executor, new Context());
        Assert.Equal("Purchases.AlreadyCanceled", (await service.CancelAsync(CancellableDocument.Purchase, "G1", new CancelDocumentCommand { Date = Today, Reason = "x" })).Error.Code);
        store.Header = new(2, 0, 1, "");
        Assert.Equal("Purchases.AmbiguousNumber", (await service.CancelAsync(CancellableDocument.Purchase, "G1", new CancelDocumentCommand { Date = Today, Reason = "x" })).Error.Code);
        Assert.Equal(ErrorType.Validation, (await service.CancelAsync(CancellableDocument.Purchase, "G1", new CancelDocumentCommand { Date = Today, Reason = " " })).Error.Type);
        Assert.Empty(executor.Calls);
    }

    [Fact]
    public void ProcedureOutcomesAreClassifiedWithoutLeakingTechnicalDetails()
    {
        Assert.Equal("X.ProcedureFailed", ProcessRules.Interpret(new(null, "Invalid column name", true), "X").Error.Code);
        var rejected = ProcessRules.Interpret(new("", "Error: El código del suplidor no es válido.", false), "X");
        Assert.Equal("X.Rejected", rejected.Error.Code);
        Assert.Contains("suplidor", rejected.Error.Description, StringComparison.Ordinal);
        Assert.Equal("X.InconsistentResult", ProcessRules.Interpret(new("A1", null, false, Verified: false), "X").Error.Code);
        Assert.Equal("X.Rejected", ProcessRules.Interpret(new("B1", null, false), "X", "A1").Error.Code);
        Assert.Equal("A1", ProcessRules.Interpret(new("A1", null, false), "X", "A1").Value);
    }

    [Fact]
    public void OpeningMovementsBringStockToTheCountedQuantity()
    {
        var movements = OpeningInventoryRules.Movements(
        [
            new(1, 10, 1, "A", "UND", 12m, 0m, 1m, 1m, 50m),
            new(2, 20, 3, "B", "CAJA", 2m, 0m, 12m, 1m, 120m),
            new(3, 30, 1, "C", "UND", 5m, 0m, 1m, 1m, 7m),
        ], new Dictionary<int, decimal> { [10] = 15m, [20] = 10m, [30] = 5m }, new Dictionary<int, int> { [20] = 1 });
        Assert.Equal(2, movements.Count);
        var exit = movements.Single(item => item.ProductId == 10);
        Assert.False(exit.IsEntry);
        Assert.Equal(3m, exit.Quantity);
        var entry = movements.Single(item => item.ProductId == 20);
        Assert.True(entry.IsEntry);
        Assert.Equal(14m, entry.Quantity);
        Assert.Equal(1, entry.BaseUnitId);
        Assert.Equal(10m, entry.UnitCost);
        var xml = XElement.Parse(OpeningInventoryRules.RegistryXml(movements));
        Assert.Equal(2, xml.Elements("Detalle").Count());
    }

    [Fact]
    public void CashCountTotalsFollowTheProcedureInputs()
    {
        var command = new CashCountCommand { Date = Today, Count2000 = 1, Count100 = 3, Count1 = 7, OpeningCash = 500m, Checks = 100m, Dollars = 10m, DollarRate = 59.5m };
        var totals = CashClosingRules.Calculate(command);
        Assert.Equal(2307m, totals.Cash);
        Assert.Equal(595m, totals.DollarTotal);
        Assert.Equal(2307m - 500m + 100m + 595m, totals.Declared);
        var xml = XElement.Parse(CashClosingRules.Xml(command, new(7, 1), totals));
        Assert.Equal(2502m, D(xml.Element("Totcua")));
        Assert.False(CashClosingRules.IsValid(command with { Count5 = -1 }));
    }

    [Fact]
    public async Task DeliveryNoteRequiresPendingInvoiceQuantity()
    {
        var store = new DeliveryStore();
        var executor = new FakeExecutor { Next = new("C000000001", null, false) };
        var service = new DeliveryNoteService(store, executor, new Context());
        var exceeded = await service.CreateAsync(new DeliveryNoteCommand { Date = Today, InvoiceNumber = "A1", Lines = [new() { Position = 1, Quantity = 4m }] });
        Assert.Equal("DeliveryNotes.QuantityExceeded", exceeded.Error.Code);
        Assert.Empty(executor.Calls);
        var result = await service.CreateAsync(new DeliveryNoteCommand { Date = Today, InvoiceNumber = "A1", Lines = [new() { Position = 1, Quantity = 2m }] });
        Assert.True(result.IsSuccess, result.Error.Description);
        var xml = XElement.Parse((string)Assert.Single(executor.Calls).Parameters[0].Value!);
        Assert.Equal("A1", xml.Element("Numfac")!.Value);
        Assert.Equal("1", xml.Element("Detalle")!.Element("Posicion")!.Value);
        Assert.Equal(200.00m, D(xml.Element("Detalle")!.Element("Monimp")));
    }

    [Fact]
    public async Task StatisticsRejectInvalidRanges()
    {
        var service = new SalesStatisticsService(new StatisticsQueries());
        Assert.Equal(ErrorType.Validation, (await service.GetAsync(new SalesStatisticsFilter { From = Today, To = Today.AddDays(-1) })).Error.Type);
        Assert.Equal(ErrorType.Validation, (await service.GetAsync(new SalesStatisticsFilter { From = Today, To = Today, GroupBy = "x" })).Error.Type);
        var ok = await service.GetAsync(new SalesStatisticsFilter { From = Today, To = Today });
        Assert.Equal(30m, ok.Value!.Totals.Margin);
    }

    [Theory]
    [InlineData(typeof(PurchasingProcessesController), "CreateOrder", 12, Capability.Crear)]
    [InlineData(typeof(PurchasingProcessesController), "UpdateOrder", 12, Capability.Modificar)]
    [InlineData(typeof(PurchasingProcessesController), "CreatePurchase", 13, Capability.Crear)]
    [InlineData(typeof(PurchasingProcessesController), "CancelPurchase", 13, Capability.Cancelar)]
    [InlineData(typeof(PurchasingProcessesController), "CreateReturn", 14, Capability.Crear)]
    [InlineData(typeof(PurchasingProcessesController), "CancelReturn", 14, Capability.Cancelar)]
    [InlineData(typeof(OpeningInventoryProcessController), "Process", 15, Capability.Modificar)]
    [InlineData(typeof(CashClosingController), "Create", 101, Capability.Crear)]
    [InlineData(typeof(CashClosingController), "GetPending", 105, Capability.Consultar)]
    [InlineData(typeof(DeliveryNotesController), "Cancel", 36, Capability.Cancelar)]
    [InlineData(typeof(DeliveryNotesController), "Print", 36, Capability.Imprimir)]
    [InlineData(typeof(SalesStatisticsController), "Get", 111, Capability.Consultar)]
    [InlineData(typeof(InvoiceCancellationController), "Cancel", 100, Capability.Cancelar)]
    public void ProcessActionsUseTheLegacyPermissionCodes(Type controller, string action, int code, Capability capability)
    {
        var attribute = controller.GetMethod(action)!.GetCustomAttribute<RequireAccessAttribute>()!;
        Assert.Equal(code, attribute.Code);
        Assert.Equal(capability, attribute.Capability);
    }

    [Fact]
    public void EveryNewProcessActionDeclaresAPositivePermission()
    {
        Type[] controllers = [typeof(PurchasingProcessesController), typeof(OpeningInventoryProcessController), typeof(CashClosingController),
            typeof(DeliveryNotesController), typeof(SalesStatisticsController), typeof(InvoiceCancellationController)];
        foreach (var method in controllers.SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)))
        {
            var attribute = method.GetCustomAttribute<RequireAccessAttribute>();
            Assert.True(attribute is { Code: > 0 }, $"{method.DeclaringType!.Name}.{method.Name} sin permiso legacy.");
        }
        var consult = typeof(PurchasingController).GetMethod("GetOrders")!.GetCustomAttribute<RequireAccessAttribute>()!;
        Assert.Contains(102, consult.AlternativeCodes);
        Assert.Contains(37, typeof(PurchasingController).GetMethod("GetReceipts")!.GetCustomAttribute<RequireAccessAttribute>()!.AlternativeCodes);
        Assert.Contains(38, typeof(PurchasingController).GetMethod("GetReturns")!.GetCustomAttribute<RequireAccessAttribute>()!.AlternativeCodes);
    }

    private static decimal D(XElement? element) => decimal.Parse(element!.Value, CultureInfo.InvariantCulture);

    private static PurchaseOrderCommand OrderCommand() => new()
    {
        Date = Today, SupplierId = 8, CurrencyId = 1, Lines = [new() { ProductId = 415, UnitId = 1, Quantity = 2m, UnitPrice = 10m }],
    };

    private static StoredOrder Order() => new("F000000001", Today, "", 8, "CASTALOSA", 3, 1, "", 0m, 23.6m, 0, 0, "", "", 1,
        [new(1, 415, 1, "Filtro", 2m, 10m, 0m, 3.6m, 20m, 1m, 0m)], 1);

    private static (PurchasingProcessService Service, FakeStore Store, FakeExecutor Executor) Purchasing()
    {
        var store = new FakeStore();
        var executor = new FakeExecutor { Next = new("G000000001", null, false) };
        return (new PurchasingProcessService(store, executor, new Context()), store, executor);
    }

    private sealed class Context : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("7", "1", "TEST", "1", true));
    }

    private sealed class FakeExecutor : IProcedureExecutor
    {
        public List<ProcedureCall> Calls { get; } = [];
        public ProcedureOutcome Next { get; set; } = new(null, "No configurado", false);
        public Task<ProcedureOutcome> ExecuteAsync(ProcedureCall call, CancellationToken cancellationToken = default)
        {
            Calls.Add(call);
            return Task.FromResult(Next);
        }
    }

    private sealed class FakeStore : IPurchasingProcessStore
    {
        public StoredOrder? Order { get; set; }
        public StoredPurchase? Purchase { get; set; }
        public CancellationHeader? Header { get; set; }
        public Task<IReadOnlyList<SupplierOption>> SearchSuppliersAsync(string? search, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SupplierOption>>([new(8, "CASTALOSA", "1", 3, 9, true)]);
        public Task<SupplierOption?> GetSupplierAsync(int supplierId, CancellationToken cancellationToken = default) =>
            Task.FromResult<SupplierOption?>(supplierId == 8 ? new(8, "CASTALOSA", "1", 3, 9, true) : null);
        public Task<IReadOnlyList<ProductOption>> SearchProductsAsync(string? search, int? warehouseId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProductOption>>([]);
        public Task<IReadOnlyList<ProductUnitInfo>> GetUnitsAsync(IReadOnlyCollection<int> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProductUnitInfo>>([new(415, 1, "UND", 1m, 90m, 94m, 120m, "Filtro", true, true)]);
        public Task<IReadOnlyList<CatalogOption>> GetWarehousesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogOption>>([new(1, "PRINCIPAL")]);
        public Task<decimal> GetTaxRateAsync(CancellationToken cancellationToken = default) => Task.FromResult(18m);
        public Task<StoredOrder?> GetOrderAsync(string number, CancellationToken cancellationToken = default) => Task.FromResult(Order);
        public Task<StoredPurchase?> GetPurchaseAsync(string number, CancellationToken cancellationToken = default) => Task.FromResult(Purchase);
        public Task<CancellationHeader?> GetCancellationHeaderAsync(CancellableDocument document, string number, CancellationToken cancellationToken = default) =>
            Task.FromResult(Header);
    }

    private sealed class DeliveryStore : IDeliveryNoteStore
    {
        public Task<PagedResult<DeliveryNoteSummary>> GetAllAsync(DeliveryNoteFilter filter, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<DeliveryNoteSummary>([], 1, 20, 0, 0));
        public Task<DeliveryNoteDocument?> GetAsync(string number, CancellationToken cancellationToken = default) => Task.FromResult<DeliveryNoteDocument?>(null);
        public Task<DeliverableInvoice?> GetDeliverableInvoiceAsync(string invoiceNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult<DeliverableInvoice?>(new("A1", new DateTime(2026, 11, 1), 5, "CLIENTE", 2, 1, 0,
                [new(1, 34, 1, "Aceite", 5m, 3m, 118m, 0m, 500m, 90m, 1m, 60m, 18m)], 1));
    }

    private sealed class StatisticsQueries : ISalesStatisticsQueries
    {
        public Task<IReadOnlyList<SalesStatisticsRow>> GetAsync(SalesStatisticsFilter filter, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SalesStatisticsRow>>([new("1", "A", 2, 3m, 100m, 0m, 18m, 80m, 20m), new("2", "B", 1, 1m, 30m, 0m, 5m, 20m, 10m)]);
    }
}
