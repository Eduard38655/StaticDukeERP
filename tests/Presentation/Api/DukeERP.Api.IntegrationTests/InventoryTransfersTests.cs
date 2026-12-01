using System.Reflection;
using System.Xml.Linq;
using DukeERP.Api.Controllers;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Application.Modules.InventoryReports;
using DukeERP.Application.Modules.InventoryTransfers;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>Ola 3: transferencias entre almacenes (pa_Inv_transferencias tal cual) y reportes INVREPCONDUCES001-004.</summary>
public sealed class InventoryTransfersTests
{
    private static readonly DateOnly Today = new(2026, 11, 5);

    [Fact]
    public async Task CreateSendsBothDetailNodeFamiliesAndIntegerNodes()
    {
        var (service, executor, _) = Service();
        var result = await service.CreateAsync(Command(2.5m));

        Assert.True(result.IsSuccess, result.IsSuccess ? "" : result.Error.Description);
        Assert.Equal("A000000001", result.Value!.Number);
        Assert.Equal(26.25m, result.Value.Total);
        var call = Assert.Single(executor.Calls);
        Assert.Equal("dbo.pa_Inv_transferencias", call.Procedure);
        Assert.Contains("Invdbftransferencia", call.VerificationSql);
        var xml = XElement.Parse((string)call.Parameters.Single().Value!);
        Assert.Equal("1", xml.Element("Almori")!.Value);
        Assert.Equal("2", xml.Element("Almdes")!.Value);
        Assert.Equal("7", xml.Element("Codusu")!.Value);
        Assert.Equal("1", xml.Element("Sucursal")!.Value);
        Assert.Equal("1900-01-01", xml.Element("Fecrec")!.Value);
        Assert.Equal("26.25", xml.Element("Tottra")!.Value);
        var line = Assert.Single(xml.Elements("Detalle"));
        // El INSERT lee Cantra/Pretra; pa_inv_registros lee Cantidad/Precio.
        Assert.Equal("2.5", line.Element("Cantra")!.Value);
        Assert.Equal("2.5", line.Element("Cantidad")!.Value);
        Assert.Equal("10.5", line.Element("Pretra")!.Value);
        Assert.Equal("10.5", line.Element("Precio")!.Value);
        Assert.Equal("10.5", line.Element("Moncos")!.Value);
        Assert.Equal("30", line.Element("Contenido")!.Value);
        Assert.Equal("12", line.Element("Conuni")!.Value);
        Assert.Equal("1", line.Element("Numord")!.Value);
        Assert.Equal("0", line.Element("Tasa_itbis")!.Value);
    }

    [Fact]
    public async Task CreateRejectsSameWarehouseDuplicatesAndUnknownUnitsBeforeTheProcedure()
    {
        var (service, executor, _) = Service();
        Assert.Equal("Transfers.SameWarehouse", (await service.CreateAsync(Command(1m) with { DestinationId = 1 })).Error.Code);
        Assert.Equal("Transfers.DuplicateProduct", (await service.CreateAsync(Command(1m) with
        {
            Lines = [new() { ProductId = 415, UnitId = 3, Quantity = 1m }, new() { ProductId = 415, UnitId = 3, Quantity = 2m }],
        })).Error.Code);
        Assert.Equal("Transfers.InvalidUnit", (await service.CreateAsync(Command(1m) with
        {
            Lines = [new() { ProductId = 415, UnitId = 9, Quantity = 1m }],
        })).Error.Code);
        Assert.Equal("Transfers.InvalidWarehouse", (await service.CreateAsync(Command(1m) with { DestinationId = 8 })).Error.Code);
        Assert.Equal("Transfers.InvalidRequest", (await service.CreateAsync(Command(1.234m))).Error.Code);
        Assert.Empty(executor.Calls);
    }

    [Fact]
    public async Task ProcedureRejectionKeepsTheLegacyMessage()
    {
        var (service, executor, _) = Service();
        executor.Next = new("", "Error: El almacen de origen no es válido.", false);
        var result = await service.CreateAsync(Command(1m));
        Assert.Equal("Transfers.Rejected", result.Error.Code);
        Assert.Contains("almacen de origen", result.Error.Description);
        executor.Next = new("", "boom", true);
        Assert.Equal(ErrorType.Failure, (await service.CreateAsync(Command(1m))).Error.Type);
    }

    [Fact]
    public async Task CancelValidatesStateAndCallsTheProcedureWithDocumentBranch()
    {
        var (service, executor, store) = Service();
        var command = new CancelDocumentCommand { Date = Today, Reason = "Error de captura", CancellationTypeId = 1 };

        store.Header = new(1, 1, 0, 1);
        Assert.Equal("Transfers.AlreadyCanceled", (await service.CancelAsync("A000000001", command)).Error.Code);
        store.Header = new(1, 0, 1, 1);
        Assert.Equal("Transfers.Received", (await service.CancelAsync("A000000001", command)).Error.Code);
        store.Header = new(0, 0, 0, null);
        Assert.Equal(ErrorType.NotFound, (await service.CancelAsync("A000000001", command)).Error.Type);
        Assert.Equal(ErrorType.Validation, (await service.CancelAsync("A000000001", command with { Reason = " " })).Error.Type);
        Assert.Empty(executor.Calls);

        store.Header = new(1, 0, 0, 3);
        var result = await service.CancelAsync("A000000001", command);
        Assert.True(result.IsSuccess);
        var call = Assert.Single(executor.Calls);
        Assert.Equal("dbo.pa_Inv_transferencias_cancelacion", call.Procedure);
        Assert.Equal("Numtra,Notcan,Feccan,Usucan,Codanu,Sucursal", string.Join(',', call.Parameters.Select(parameter => parameter.Name)));
        Assert.Equal((byte)3, call.Parameters.Single(parameter => parameter.Name == "Sucursal").Value);
        Assert.Equal(7, call.Parameters.Single(parameter => parameter.Name == "Usucan").Value);
        Assert.Contains("nulo = 1", call.VerificationSql);
    }

    [Theory]
    [InlineData("GetAll", 9, Capability.Consultar)]
    [InlineData("Create", 9, Capability.Crear)]
    [InlineData("Cancel", 34, Capability.Cancelar)]
    [InlineData("Print", 34, Capability.Imprimir)]
    public void TransferActionsUseInventoryAdjustmentCodes(string action, int code, Capability capability)
    {
        var attribute = typeof(InventoryTransfersController).GetMethod(action)!.GetCustomAttribute<RequireAccessAttribute>()!;
        Assert.Equal(code, attribute.Code);
        Assert.Equal(capability, attribute.Capability);
    }

    [Fact]
    public void EveryTransferAndDeliveryReportActionDeclaresAPositivePermission()
    {
        foreach (var method in new[] { typeof(InventoryTransfersController), typeof(DeliveryNoteReportsController) }
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)))
        {
            Assert.True(method.GetCustomAttribute<RequireAccessAttribute>() is { Code: > 0 }, $"{method.Name} sin permiso legacy.");
        }
        Assert.Equal(36, typeof(DeliveryNoteReportsController).GetMethod("GetDeliveryNotes")!.GetCustomAttribute<RequireAccessAttribute>()!.Code);
    }

    [Fact]
    public async Task DeliveryNoteListCountsOnlyActiveDocuments()
    {
        var service = new DeliveryNoteReportService(new DeliveryQueries(), TimeProvider.System);
        var report = (await service.GetAsync(Filter("list"))).Value!;
        Assert.Equal(3, report.RowCount);
        Assert.Equal(2m, report.Summary.Single().Value);
        Assert.Equal(["document", "date", "time", "reference", "customer", "deliveredBy"], report.Columns.Select(column => column.Key));
    }

    [Fact]
    public async Task DeliveryNoteByProductTotalsDeliveredPerGroupWithoutCancelled()
    {
        var service = new DeliveryNoteReportService(new DeliveryQueries(), TimeProvider.System);
        var report = (await service.GetAsync(Filter("byProduct"))).Value!;
        var filtro = report.Groups.Single(group => group.Title == "[415] FILTRO");
        Assert.Equal(5m, filtro.Totals["delivered"]);
        Assert.Equal(1, filtro.CancelledCount);
        Assert.Equal("A000000010", filtro.Rows[0]["invoice"]);
    }

    [Fact]
    public async Task DeliveryNoteByInvoiceAccumulatesPendingQuantity()
    {
        var service = new DeliveryNoteReportService(new DeliveryQueries(), TimeProvider.System);
        var report = (await service.GetAsync(Filter("byInvoice"))).Value!;
        var group = report.Groups.First(item => item.Title.Contains("[000415]", StringComparison.Ordinal));
        Assert.Equal([8m, 8m, 5m], group.Rows.Select(row => (decimal)row["pending"]!));
        Assert.Equal(5m, group.Totals["quantity"]);
    }

    [Fact]
    public async Task DeliveryNoteReportRejectsUnknownFormatAndLongRanges()
    {
        var service = new DeliveryNoteReportService(new DeliveryQueries(), TimeProvider.System);
        Assert.Equal("InventoryReports.InvalidFilter", (await service.GetAsync(Filter("x"))).Error.Code);
        Assert.Equal("InventoryReports.InvalidFilter", (await service.GetAsync(Filter("list") with { From = Today.AddDays(-400) })).Error.Code);
    }

    private static InventoryReportFilter Filter(string format) => new() { Format = format, From = Today.AddDays(-30), To = Today };

    private static TransferCommand Command(decimal quantity) => new()
    {
        Date = Today, OriginId = 1, DestinationId = 2, Note = "Reposición sucursal",
        Lines = [new() { ProductId = 415, UnitId = 3, Quantity = quantity }],
    };

    private static (InventoryTransferService Service, FakeExecutor Executor, FakeStore Store) Service()
    {
        var executor = new FakeExecutor();
        var store = new FakeStore();
        return (new InventoryTransferService(store, new FakeLookups(), executor, new Context()), executor, store);
    }

    private sealed class Context : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("7", "1", "TEST", "1", true));
    }

    private sealed class FakeExecutor : IProcedureExecutor
    {
        public List<ProcedureCall> Calls { get; } = [];
        public ProcedureOutcome Next { get; set; } = new("A000000001", null, false);

        public Task<ProcedureOutcome> ExecuteAsync(ProcedureCall call, CancellationToken cancellationToken = default)
        {
            Calls.Add(call);
            return Task.FromResult(Next.Number == "A000000001" && call.Procedure.EndsWith("cancelacion", StringComparison.Ordinal)
                ? Next with { Number = "A000000001" } : Next);
        }
    }

    private sealed class FakeStore : IInventoryTransferStore
    {
        public TransferCancellationHeader? Header { get; set; }

        public Task<PagedResult<TransferSummary>> GetAllAsync(TransferFilter filter, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<TransferSummary>([], 1, 20, 0, 0));

        public Task<TransferDocument?> GetAsync(string number, CancellationToken cancellationToken = default) => Task.FromResult<TransferDocument?>(null);

        public Task<TransferCancellationHeader?> GetCancellationHeaderAsync(string number, CancellationToken cancellationToken = default) =>
            Task.FromResult(Header);
    }

    private sealed class FakeLookups : IPurchasingProcessStore
    {
        public Task<IReadOnlyList<SupplierOption>> SearchSuppliersAsync(string? search, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SupplierOption>>([]);
        public Task<SupplierOption?> GetSupplierAsync(int supplierId, CancellationToken cancellationToken = default) => Task.FromResult<SupplierOption?>(null);
        public Task<IReadOnlyList<ProductOption>> SearchProductsAsync(string? search, int? warehouseId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProductOption>>([]);
        public Task<IReadOnlyList<ProductUnitInfo>> GetUnitsAsync(IReadOnlyCollection<int> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProductUnitInfo>>([new(415, 3, "CAJA", 12m, 10.499m, 0m, 0m, "FILTRO", true, true)]);
        public Task<IReadOnlyList<CatalogOption>> GetWarehousesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogOption>>([new(1, "PRINCIPAL"), new(2, "SUCURSAL")]);
        public Task<decimal> GetTaxRateAsync(CancellationToken cancellationToken = default) => Task.FromResult(18m);
        public Task<StoredOrder?> GetOrderAsync(string number, CancellationToken cancellationToken = default) => Task.FromResult<StoredOrder?>(null);
        public Task<StoredPurchase?> GetPurchaseAsync(string number, CancellationToken cancellationToken = default) => Task.FromResult<StoredPurchase?>(null);
        public Task<CancellationHeader?> GetCancellationHeaderAsync(CancellableDocument document, string number, CancellationToken cancellationToken = default) =>
            Task.FromResult<CancellationHeader?>(null);
    }

    private sealed class DeliveryQueries : IDeliveryNoteReportQueries
    {
        public Task<IReadOnlyList<DeliveryNoteReportRow>> GetDeliveryNotesAsync(InventoryReportFilter filter, int limit, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DeliveryNoteReportRow>>(
            [
                Line("I000000001", 0, 415, 10m, 2m, Today.AddDays(-3)),
                Line("I000000001", 0, 500, 1m, 1m, Today.AddDays(-3)) with { ProductName = "ACEITE" },
                Line("I000000002", 1, 415, 10m, 4m, Today.AddDays(-2)),
                Line("I000000003", 0, 415, 10m, 3m, Today.AddDays(-1)),
            ]);

        private static DeliveryNoteReportRow Line(string number, int status, int product, decimal invoiced, decimal quantity, DateOnly date) => new()
        {
            Number = number, Date = date.ToDateTime(TimeOnly.MinValue), Reference = "A000000010", CustomerId = 25, CustomerName = "CLIENTE",
            RawStatus = status, ProductId = product, ProductName = "FILTRO", Unit = "UND", Invoiced = invoiced, Quantity = quantity, Delivered = quantity,
        };
    }
}
