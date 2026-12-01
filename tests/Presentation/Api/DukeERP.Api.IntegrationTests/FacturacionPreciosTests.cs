using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Xml.Linq;
using DukeERP.Api.Controllers;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Facturacion;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Application.Modules.Invoices;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.Invoices;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>Facturación pendiente, listas de precios, ProFormas y comisiones: sólo dobles, sin SQL Server.</summary>
public sealed class FacturacionPreciosTests
{
    // ---------- Conversión cotización / pedido → factura ----------

    [Theory]
    [InlineData("cotizacion", "Numcot", "DukeERP:invdbfcotizaciones:write")]
    [InlineData("pedido", "Numped", "DukeERP:invdbfpedidos:write")]
    public async Task ConversionMarksSourceThroughTheSameProcedureAndReleasesBothLocks(string type, string node, string lockResource)
    {
        var database = new MemoryDatabase();
        var result = await new InvoiceService(database, new Context()).ConvertAsync(new ConvertToInvoiceCommand
        {
            SourceType = type, SourceNumber = "C000000010", Invoice = GeneralCommand()
        });
        Assert.True(result.IsSuccess, result.Error.Description);
        Assert.Equal("dbo.pa_inv_ventas_villa_lubri", database.Procedure);
        Assert.Equal("C000000010", database.Xml!.Element(node)!.Value);
        Assert.Equal("INSERTAR", database.Xml.Element("Proceso")!.Value);
        Assert.Contains(lockResource, database.Acquired);
        Assert.Contains(lockResource, database.Released);
        Assert.Contains("DukeERP:invdbfprefactura:write", database.Released);
    }

    [Theory]
    [InlineData(1, "", 1, "Invoice.SourceNotInvoiceable")]
    [InlineData(0, "A000000009", 1, "Invoice.SourceNotInvoiceable")]
    [InlineData(0, "", 99, "Invoice.SourceCustomerMismatch")]
    public async Task ConversionRejectsCanceledInvoicedOrForeignSourceBeforeCallingProcedure(int canceled, string invoice, int customer, string code)
    {
        var database = new MemoryDatabase { SourceCanceled = canceled, SourceInvoice = invoice, SourceCustomer = customer };
        var result = await new InvoiceService(database, new Context()).ConvertAsync(new ConvertToInvoiceCommand
        {
            SourceType = "cotizacion", SourceNumber = "C000000010", Invoice = GeneralCommand()
        });
        Assert.Equal(code, result.Error.Code);
        Assert.Null(database.Procedure);
        Assert.Contains("DukeERP:invdbfcotizaciones:write", database.Released);
    }

    [Fact]
    public async Task ConversionValidatesTypeAndNumberWithoutOpeningConnections()
    {
        var database = new MemoryDatabase();
        var service = new InvoiceService(database, new Context());
        Assert.Equal(InvoiceEditErrors.InvalidSourceType, (await service.ConvertAsync(new() { SourceType = "conduce", SourceNumber = "1", Invoice = GeneralCommand() })).Error);
        Assert.Equal(InvoiceEditErrors.InvalidNumber, (await service.ConvertAsync(new() { SourceType = "pedido", SourceNumber = "1; DROP", Invoice = GeneralCommand() })).Error);
        Assert.Equal(InvoiceEditErrors.InvoiceRequired, (await service.ConvertAsync(new() { SourceType = "pedido", SourceNumber = "P1" })).Error);
        Assert.Equal(0, database.Connections);
    }

    // ---------- Modificación de factura (pa_inv_factura MODIFICAR) ----------

    [Fact]
    public async Task ModifyCallsPaInvFacturaWithModificarAndPreservesStoredHeaderValues()
    {
        var database = new MemoryDatabase();
        var result = await new InvoiceService(database, new Context()).ModifyAsync("A000000005", ModifyCommand());
        Assert.True(result.IsSuccess, result.Error.Description);
        Assert.False(result.Value!.DetailsPending);
        Assert.Equal("dbo.pa_inv_factura", database.Procedure);
        Assert.Equal("<Encabezado />", database.AccountingXml);
        var xml = database.Xml!;
        Assert.Equal("MODIFICAR", xml.Element("Proceso")!.Value);
        Assert.Equal("A000000005", xml.Element("Numfac")!.Value);
        Assert.Equal(string.Empty, xml.Element("Tipo_ncf")!.Value);
        Assert.Equal("2026-10-01", xml.Element("Fecfac")!.Value);
        Assert.Equal("10:15:00", xml.Element("Horfac")!.Value);
        Assert.Equal("WEBGEN", xml.Element("Referencia_proceso")!.Value);
        Assert.Equal("3", xml.Element("Codusu")!.Value);
        Assert.Equal("2", xml.Element("Sucursal")!.Value);
        Assert.Equal("236.00", xml.Element("Totfac")!.Value);
        Assert.Equal("236.00", xml.Element("Totefe")!.Value);
        Assert.Equal("0", xml.Element("Numpre")!.Value);
        Assert.All(xml.Elements("Detalle"), detail =>
        {
            Assert.Equal("0.00", detail.Element("Montoisrretenido")!.Value);
            Assert.DoesNotContain(".", detail.Element("Codpro")!.Value);
            Assert.DoesNotContain(".", detail.Element("Numord")!.Value);
            Assert.NotNull(detail.Element("Cantidad"));
        });
        Assert.Contains("DukeERP:invdbfprefactura:write", database.Released);
    }

    [Fact]
    public async Task ModifyRejectsBlockedChangedOrUnpaidInvoicesWithoutCallingProcedure()
    {
        var service = (MemoryDatabase database) => new InvoiceService(database, new Context());
        var blocked = new MemoryDatabase { Closed = 1 };
        Assert.Equal("Invoice.NotEditable", (await service(blocked).ModifyAsync("A000000005", ModifyCommand())).Error.Code);
        var changed = new MemoryDatabase();
        Assert.Equal(InvoiceEditErrors.Changed, (await service(changed).ModifyAsync("A000000005", ModifyCommand() with { OriginalTotal = 1 })).Error);
        var unpaid = new MemoryDatabase();
        Assert.Equal(InvoiceErrors.PaymentsDoNotMatchTotal, (await service(unpaid).ModifyAsync("A000000005", ModifyCommand() with
        { Payments = [new() { Method = "Efectivo", Amount = 10 }] })).Error);
        var stock = new MemoryDatabase();
        Assert.Equal(InvoiceErrors.InsufficientStock, (await service(stock).ModifyAsync("A000000005", ModifyCommand() with
        { Lines = [new() { ProductId = 1, Quantity = 20, UnitPrice = 118 }], Payments = [new() { Method = "Efectivo", Amount = 2360 }] })).Error);
        Assert.Null(blocked.Procedure);
        Assert.Null(changed.Procedure);
        Assert.Null(unpaid.Procedure);
        Assert.Null(stock.Procedure);
    }

    [Fact]
    public async Task ModifyKeepsProcedureValidationMessageAndHidesTechnicalErrors()
    {
        var rejected = new MemoryDatabase { ProcedureRows = [new() { ["Retorno"] = "", ["cErrorMessage"] = "Error: Esta factura tiene abonos aplicados, no se puede modificar." }] };
        var result = await new InvoiceService(rejected, new Context()).ModifyAsync("A000000005", ModifyCommand());
        Assert.Equal("Invoice.Rejected", result.Error.Code);
        Assert.Equal("Esta factura tiene abonos aplicados, no se puede modificar.", result.Error.Description);
        var technical = new MemoryDatabase { ProcedureRows = [new() { ["Retorno"] = "", ["cErrorNumber"] = 515, ["cErrorMessage"] = "Cannot insert NULL" }] };
        var failure = await new InvoiceService(technical, new Context()).ModifyAsync("A000000005", ModifyCommand());
        Assert.Equal(InvoiceEditErrors.ProcedureFailed, failure.Error);
        Assert.DoesNotContain("NULL", failure.Error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void ModificationBlockersMirrorProcedureChecksAndSafetyRules()
    {
        var header = new InvoiceService.EditHeaderRow { Number = "A1", Total = 10 };
        var line = new InvoiceService.EditLineRow { ProductId = 1, Quantity = 1 };
        Assert.Empty(InvoiceService.ModificationBlockers(header, [line], 0));
        Assert.Contains(InvoiceService.ModificationBlockers(header, [line with { Delivered = 1 }], 0), reason => reason.Contains("conduces", StringComparison.Ordinal));
        Assert.Contains(InvoiceService.ModificationBlockers(header, [line with { Returned = 1 }], 0), reason => reason.Contains("devoluciones", StringComparison.Ordinal));
        Assert.Contains(InvoiceService.ModificationBlockers(header with { PaidRecords = 1 }, [line], 0), reason => reason.Contains("abonos", StringComparison.Ordinal));
        Assert.Contains(InvoiceService.ModificationBlockers(header with { Workshop = 1 }, [line], 0), reason => reason.Contains("taller", StringComparison.Ordinal));
        Assert.Contains(InvoiceService.ModificationBlockers(header with { TrackId = "abc" }, [line], 0), reason => reason.Contains("DGII", StringComparison.Ordinal));
        Assert.Contains(InvoiceService.ModificationBlockers(header with { VoucherNumber = 4 }, [line], 0), reason => reason.Contains("voucher", StringComparison.Ordinal));
        Assert.Contains(InvoiceService.ModificationBlockers(header, [line], 1), reason => reason.Contains("cerrado", StringComparison.Ordinal));
        Assert.Contains(InvoiceService.ModificationBlockers(header, [line, line], 0), reason => reason.Contains("repite", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("E310000000123", "31")]
    [InlineData("E440000000001", "44")]
    [InlineData("B0100000005", "31")]
    [InlineData("B1400000005", "44")]
    [InlineData("", "")]
    [InlineData("12", "")]
    public void NcfTypeIsDerivedFromStoredNumber(string ncf, string expected) => Assert.Equal(expected, InvoiceService.NcfTypeFromNumber(ncf));

    // ---------- Listas de precios ----------

    [Theory]
    [InlineData(0, 0, null, 100, "Condición contado")]
    [InlineData(0, 1, null, 110, "Condición crédito")]
    [InlineData(2, 0, null, 110, "Nivel del cliente: crédito")]
    [InlineData(3, 0, null, 95, "Nivel del cliente: especial")]
    [InlineData(4, 0, null, 90, "Nivel del cliente: especial 2")]
    [InlineData(6, 0, null, 100, "Nivel del cliente: especial 4 (sin precio; se usa contado)")]
    [InlineData(3, 1, 80.5, 80.5, "Lista de precios")]
    public void PriceResolverAppliesListLevelAndCondition(int level, int kind, double? list, double expected, string rule)
    {
        var lookup = new PriceLookup(level, new ProductUnitPrices(1, "P", 1, "UND", true, 100, 110, 95, 90, 85, 0), (decimal?)list);
        var resolution = PriceResolver.Resolve(lookup, kind);
        Assert.Equal((decimal)expected, resolution.SuggestedPrice);
        Assert.Equal(rule, resolution.Rule);
    }

    [Fact]
    public async Task PriceListValidationRejectsDuplicatesScaleAndUnknownProductsBeforeWriting()
    {
        var store = new FakePriceListStore();
        var service = new PriceListService(store);
        var valid = new SavePriceListCommand { Date = new DateOnly(2026, 11, 5), Description = "Mayoristas", Lines = [new() { ProductId = 1, UnitId = 1, Price = 10.5m }] };
        Assert.True((await service.CreateAsync(valid)).IsSuccess);
        Assert.Equal("PriceList.Invalid", (await service.CreateAsync(valid with { Lines = [.. valid.Lines, .. valid.Lines] })).Error.Code);
        Assert.Equal("PriceList.Invalid", (await service.CreateAsync(valid with { Lines = [new() { ProductId = 1, UnitId = 1, Price = 1.005m }] })).Error.Code);
        Assert.Equal("PriceList.Invalid", (await service.CreateAsync(valid with { Description = " " })).Error.Code);
        store.ProductsExist = false;
        Assert.Equal(PriceListErrors.ProductNotFound, (await service.CreateAsync(valid)).Error);
        Assert.Equal(1, store.Writes);
        Assert.Equal("PriceList.Invalid", (await service.UpdateSpecialPricesAsync([new() { ProductId = 1, UnitId = 1, Special1 = -1 }])).Error.Code);
    }

    // ---------- ProFormas ----------

    [Fact]
    public void ProformaTotalsFollowCxcInvoiceRecordRuleAndXmlUsesIntegerNodes()
    {
        var command = new SaveProformaCommand
        {
            Date = new DateOnly(2026, 11, 5), CustomerId = 7, Reference = "REF",
            Lines = [new() { ConceptId = 3, Description = "Servicio", Quantity = 2, Price = 100, DiscountPercent = 10, Taxable = true },
                new() { ConceptId = 1, Description = "Venta", Quantity = 1, Price = 50 }]
        };
        var totals = ProformaService.Calculate(command);
        Assert.True(totals.IsSuccess);
        Assert.Equal(180m, totals.Value!.Taxed);
        Assert.Equal(50m, totals.Value.Exempt);
        Assert.Equal(20m, totals.Value.Discount);
        Assert.Equal(32.4m, totals.Value.Itbis);
        Assert.Equal(262.4m, totals.Value.Total);
        var xml = ProformaService.BuildXml(null, command, new ProformaCustomer(7, "Cliente", 3, 30, 5), 5, new ProcessActor(9, 1), totals.Value, new DateTime(2026, 11, 5, 8, 0, 0));
        Assert.Equal("INSERTAR", xml.Element("Proceso")!.Value);
        Assert.Equal("0", xml.Element("Numreg")!.Value);
        Assert.Equal("2026-12-05", xml.Element("Fecven")!.Value);
        Assert.Equal("262.40", xml.Element("Totreg")!.Value);
        Assert.Equal("1", xml.Element("Sucursal")!.Value);
        Assert.Equal("1,0", string.Join(",", xml.Elements("Detalle").Select(detail => detail.Element("Itbpro")!.Value)));
        Assert.Equal("1,2", string.Join(",", xml.Elements("Detalle").Select(detail => detail.Element("Orden")!.Value)));
        Assert.Equal("18.00", xml.Elements("Detalle").First().Element("Tasa")!.Value);
    }

    [Fact]
    public async Task ProformaCancellationCallsExistingProcedureOnlyForActiveDocuments()
    {
        var executor = new FakeExecutor();
        var store = new FakeProformaStore();
        var service = new ProformaService(store, executor, new Context());
        var command = new CancelDocumentCommand { Date = new DateOnly(2026, 11, 5), Reason = "Error de captura" };
        var result = await service.CancelAsync(5, command);
        Assert.True(result.IsSuccess, result.Error.Description);
        Assert.Equal("dbo.pa_cxc_proforma_cancelacion", executor.Call!.Procedure);
        Assert.Equal("Numreg,Notcan,Feccan,Usucan,Sucursal", string.Join(",", executor.Call.Parameters.Select(parameter => parameter.Name)));
        store.Canceled = 1;
        executor.Call = null;
        Assert.Equal(ProformaErrors.NotEditable, (await service.CancelAsync(5, command)).Error);
        Assert.Null(executor.Call);
    }

    // ---------- Comisiones ----------

    [Fact]
    public void CommissionsGroupBySellerBucketsByDaysAndApplyRates()
    {
        var rows = new[]
        {
            Row(1, "B1", new(2026, 10, 10), new(2026, 10, 1), 118, 118, 18),
            Row(1, "B2", new(2026, 10, 20), new(2026, 8, 1), 100, 100, 0),
            Row(2, "B3", new(2026, 10, 20), new(2026, 10, 25), 50, 50, 0),
        };
        var report = CommissionService.Build(new CommissionQuery
        {
            From = new(2026, 10, 1), To = new(2026, 10, 31), Basis = "net", Rates = [5, 4, 3, 2, 1]
        }, rows, new Dictionary<int, decimal> { [1] = 25 }, false);
        var first = report.Sellers.Single(seller => seller.SellerId == 1);
        Assert.Equal(100m, first.Days0To30);
        Assert.Equal(100m, first.Days61To90);
        Assert.Equal(5m + 2m, first.Commission);
        Assert.Equal(25m, first.ReturnedChecks);
        Assert.Equal(0, report.Sellers.Single(seller => seller.SellerId == 2).Lines[0].Days);
        Assert.Equal(268m, report.Total);
        Assert.Equal(250m, report.TotalWithoutItbis);
        Assert.Null(CommissionService.Validate(new() { From = new(2026, 1, 1), To = new(2026, 1, 31), Rates = [3] }));
        Assert.NotNull(CommissionService.Validate(new() { From = new(2026, 1, 1), To = new(2026, 1, 31), Rates = [3, 2] }));
        Assert.NotNull(CommissionService.Validate(new() { From = new(2026, 2, 1), To = new(2026, 1, 31) }));
    }

    // ---------- Permisos legacy por acción ----------

    [Theory]
    [InlineData(typeof(InvoiceEditingController), "GetSource", 7, Capability.Crear)]
    [InlineData(typeof(InvoiceEditingController), "Convert", 7, Capability.Crear)]
    [InlineData(typeof(InvoiceEditingController), "GetEditable", 7, Capability.Modificar)]
    [InlineData(typeof(InvoiceEditingController), "Update", 7, Capability.Modificar)]
    [InlineData(typeof(PriceListsController), "Create", 1, Capability.Crear)]
    [InlineData(typeof(PriceListsController), "Cancel", 1, Capability.Cancelar)]
    [InlineData(typeof(PriceListsController), "UpdateUnitPrices", 1, Capability.Modificar)]
    [InlineData(typeof(ProformasController), "Create", 45, Capability.Crear)]
    [InlineData(typeof(ProformasController), "Cancel", 45, Capability.Cancelar)]
    [InlineData(typeof(ProformasController), "Print", 59, Capability.Imprimir)]
    [InlineData(typeof(CommissionsController), "Get", 53, Capability.Consultar)]
    public void EveryActionDeclaresItsLegacyPermission(Type controller, string action, int code, Capability capability)
    {
        var attribute = controller.GetMethod(action)!.GetCustomAttribute<RequireAccessAttribute>()!;
        Assert.Equal(code, attribute.Code);
        Assert.Equal(capability, attribute.Capability);
        Assert.All(controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
            method => Assert.True(method.GetCustomAttribute<RequireAccessAttribute>()?.Code > 0, method.Name));
    }

    private static CommissionCollectionRow Row(int seller, string number, DateTime collected, DateTime invoiced, decimal amount, decimal total, decimal itbis) =>
        new(seller, $"Vendedor {seller}", number, collected, 1, "Cliente", "F" + number, invoiced, amount, total, itbis);

    private static CreateGeneralInvoiceCommand GeneralCommand() => new()
    {
        CustomerId = 1, NcfType = "", InvoiceKind = 0, SalespersonId = 7,
        Lines = [new() { ProductId = 1, Quantity = 1, UnitPrice = 118 }],
        Payments = [new() { Method = "Efectivo", Amount = 118 }]
    };

    private static ModifyInvoiceCommand ModifyCommand() => new()
    {
        OriginalTotal = 118, SalespersonId = 7, Comment = "Corregida",
        Lines = [new() { ProductId = 1, Quantity = 2, UnitPrice = 118 }],
        Payments = [new() { Method = "Efectivo", Amount = 236 }]
    };

    private sealed class Context : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("9", "1", "TEST", "1", true));
    }

    private sealed class FakeExecutor : IProcedureExecutor
    {
        public ProcedureCall? Call { get; set; }
        public Task<ProcedureOutcome> ExecuteAsync(ProcedureCall call, CancellationToken cancellationToken = default)
        {
            Call = call;
            return Task.FromResult(new ProcedureOutcome("5", null, false));
        }
    }

    private sealed class FakeProformaStore : IProformaStore
    {
        public int Canceled { get; set; }
        public Task<PagedResult<ProformaSummary>> ListAsync(string? search, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken cancellationToken) =>
            Task.FromResult(new PagedResult<ProformaSummary>([], 1, 20, 0, 0));
        public Task<ProformaDetail?> GetAsync(int number, CancellationToken cancellationToken) => Task.FromResult<ProformaDetail?>(null);
        public Task<IReadOnlyList<ProformaConcept>> ConceptsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ProformaConcept>>([new(1, "VENTAS", false)]);
        public Task<ProformaCustomer?> CustomerAsync(int customerId, CancellationToken cancellationToken) => Task.FromResult<ProformaCustomer?>(new(customerId, "Cliente", 1, 0, 5));
        public Task<bool> SellerExistsAsync(int sellerId, CancellationToken cancellationToken) => Task.FromResult(true);
        public Task<(int Count, int Canceled, string InvoiceNumber, DateTime RegisteredAt)> StateAsync(int number, CancellationToken cancellationToken) =>
            Task.FromResult((1, Canceled, string.Empty, new DateTime(2026, 11, 1)));
    }

    private sealed class FakePriceListStore : IPriceListStore
    {
        public bool ProductsExist { get; set; } = true;
        public int Writes { get; private set; }
        public Task<PagedResult<PriceListSummary>> ListAsync(string? search, bool includeCanceled, int page, int pageSize, CancellationToken cancellationToken) =>
            Task.FromResult(new PagedResult<PriceListSummary>([], page, pageSize, 0, 0));
        public Task<PriceListDetail?> GetAsync(int number, CancellationToken cancellationToken) => Task.FromResult<PriceListDetail?>(null);
        public Task<bool> ProductUnitsExistAsync(IReadOnlyList<(int ProductId, int UnitId)> pairs, CancellationToken cancellationToken) => Task.FromResult(ProductsExist);
        public Task<Result<int>> CreateAsync(SavePriceListCommand command, CancellationToken cancellationToken) { Writes++; return Task.FromResult(Result<int>.Success(1)); }
        public Task<Result<int>> UpdateAsync(int number, SavePriceListCommand command, CancellationToken cancellationToken) { Writes++; return Task.FromResult(Result<int>.Success(number)); }
        public Task<Result<int>> CancelAsync(int number, CancellationToken cancellationToken) { Writes++; return Task.FromResult(Result<int>.Success(number)); }
        public Task<PagedResult<ProductUnitPrices>> ListUnitPricesAsync(string? search, bool onlySpecial, int page, int pageSize, CancellationToken cancellationToken) =>
            Task.FromResult(new PagedResult<ProductUnitPrices>([], page, pageSize, 0, 0));
        public Task<Result<int>> UpdateSpecialPricesAsync(IReadOnlyList<SpecialPriceChange> changes, CancellationToken cancellationToken) { Writes++; return Task.FromResult(Result<int>.Success(changes.Count)); }
        public Task<PriceLookup?> LookupAsync(int customerId, int productId, int unitId, int? listNumber, CancellationToken cancellationToken) => Task.FromResult<PriceLookup?>(null);
    }

    // ADO.NET en memoria: ningún test se conecta a SQL Server, ejecuta procedimientos ni consume secuencias.
    private sealed class MemoryDatabase : ISqlConnectionFactory
    {
        public int SourceCanceled { get; init; }
        public string SourceInvoice { get; init; } = "";
        public int SourceCustomer { get; init; } = 1;
        public int Closed { get; init; }
        public List<Dictionary<string, object>>? ProcedureRows { get; init; }
        public int Connections { get; private set; }
        public string? Procedure { get; private set; }
        public XElement? Xml { get; private set; }
        public string? AccountingXml { get; private set; }
        public List<string> Acquired { get; } = [];
        public List<string> Released { get; } = [];

        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            Connections++;
            return Task.FromResult<DbConnection>(new Connection(this));
        }

        public DataTable Query(string sql, DbParameterCollection parameters)
        {
            if (sql is "dbo.pa_inv_ventas_villa_lubri" or "dbo.pa_inv_factura")
            {
                Procedure = sql;
                Xml = XElement.Parse((string)parameters["cDetalle_xml"].Value!);
                if (parameters.Contains("Contabilidad_xml")) AccountingXml = (string)parameters["Contabilidad_xml"].Value!;
                if (sql == "dbo.pa_inv_ventas_villa_lubri") return Table(new { Retorno = "A000000001", CErrorMessage = "" });
                return ProcedureRows is null ? Table(new { Retorno = "A000000005" }) : Rows(ProcedureRows);
            }
            if (sql.Contains("FROM dbo.invdbfcotizaciones WHERE", StringComparison.Ordinal) || sql.Contains("FROM dbo.invdbfpedidos WHERE", StringComparison.Ordinal))
                return Table(new { Number = "C000000010", Date = new DateTime(2026, 10, 1), CustomerId = SourceCustomer, CustomerName = "Cliente",
                    SalespersonId = 7, InvoiceKind = 0, Comment = "", Total = 118m, Canceled = SourceCanceled, InvoiceNumber = SourceInvoice });
            if (sql.Contains("AS PaidRecords", StringComparison.Ordinal))
                return Table(new { Number = "A000000005", Date = new DateTime(2026, 10, 1), CustomerId = 1, CustomerName = "Cliente", Rnc = "", Ncf = "",
                    InvoiceKind = 0, ConditionId = 1, SalespersonId = 7, DueDate = new DateTime(2026, 10, 1), Comment = "", Total = 118m, Canceled = 0,
                    Workshop = 0, Closed, TrackId = "", FiscalStatus = "", VoucherNumber = 0, VoucherTotal = 0m, UserId = 3, Branch = 2, Currency = 1,
                    Warehouse = 1, Reference = "", Rate = 1m, Hour = "10:15:00", Transaction = "", Pascos = "", Faccob = 0, Factura = 0, Codanu = 0,
                    Route = 0, OrderNumber = "", CashRegister = "", ProcessReference = "WEBGEN", CashOnDelivery = 0, Freight = 0m, PaidRecords = 0 });
            if (sql.Contains("AS Delivered", StringComparison.Ordinal))
                return Table(new { ProductId = 1, Description = "Producto", Unit = "UND", Taxable = true, Stock = 9m, Quantity = 1m, UnitPrice = 118m,
                    DiscountPercent = 0m, Delivered = 0m, Returned = 0m });
            if (sql.Contains("AS TaxExempt, limcre", StringComparison.Ordinal))
                return Table(new { TaxExempt = false, CreditLimit = 1000m, Balance = 0m });
            if (sql.Contains("AS CreditLimit", StringComparison.Ordinal)) return Table(new
            { Id = 1, Name = "Cliente", TaxId = "", Address = "Calle", Phone = "809", TaxExempt = false, CreditLimit = 1000m, Balance = 0m });
            if (sql.Contains("AS Stock", StringComparison.Ordinal)) return Table(new
            { Id = 1, Description = "Producto", UnitId = 1, IsTaxable = 1, Cost = 10m, Stock = 10m });
            throw new InvalidOperationException($"Unexpected SQL in memory test: {sql}");
        }

        public object Scalar(string sql, DbParameterCollection parameters)
        {
            if (sql.Contains("sp_getapplock", StringComparison.Ordinal))
            {
                Acquired.Add((string)parameters["Resource"].Value!);
                return 0;
            }
            if (sql.Contains("fun_gen_obtener_estatus_periodo_contable", StringComparison.Ordinal)) return 0;
            if (sql.Contains("SELECT totfac", StringComparison.Ordinal)) return 236m;
            return "Vendedor";
        }

        private static DataTable Table<T>(T row)
        {
            var table = new DataTable();
            var properties = typeof(T).GetProperties();
            foreach (var property in properties) table.Columns.Add(property.Name, property.PropertyType);
            table.Rows.Add(properties.Select(property => property.GetValue(row)).ToArray());
            return table;
        }

        private static DataTable Rows(List<Dictionary<string, object>> rows)
        {
            var table = new DataTable();
            foreach (var pair in rows[0]) table.Columns.Add(pair.Key, pair.Value.GetType());
            foreach (var row in rows) table.Rows.Add(row.Values.ToArray());
            return table;
        }
    }

    private sealed class Connection(MemoryDatabase database) : DbConnection
    {
        [AllowNull] public override string ConnectionString { get; set; } = "";
        public override string Database => "Memory";
        public override string DataSource => "Memory";
        public override string ServerVersion => "1";
        public override ConnectionState State => ConnectionState.Open;
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        public override void Open() { }
        public override void Close() { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => new Command(this, database);
    }

    private sealed class Command(Connection connection, MemoryDatabase database) : DbCommand
    {
        private readonly SqlCommand parameters = new();
        [AllowNull] public override string CommandText { get; set; } = "";
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; } = connection;
        protected override DbTransaction? DbTransaction { get; set; }
        protected override DbParameterCollection DbParameterCollection => parameters.Parameters;
        protected override DbParameter CreateDbParameter() => new SqlParameter();
        public override void Cancel() { }
        public override void Prepare() { }
        public override object ExecuteScalar() => database.Scalar(CommandText, Parameters);
        public override int ExecuteNonQuery()
        {
            if (!CommandText.Contains("sp_releaseapplock", StringComparison.Ordinal)) throw new InvalidOperationException("Unexpected mutation");
            database.Released.Add((string)Parameters["Resource"].Value!);
            return 0;
        }
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => database.Query(CommandText, Parameters).CreateDataReader();
        protected override void Dispose(bool disposing) { if (disposing) parameters.Dispose(); base.Dispose(disposing); }
    }
}
