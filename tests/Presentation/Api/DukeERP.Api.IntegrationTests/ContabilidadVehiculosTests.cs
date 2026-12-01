using System.Net;
using System.Net.Http.Json;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Application.Modules.Orders;
using DukeERP.Application.Modules.Users;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;
using DukeERP.Infrastructure.Modules.Accounting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>Grupo ola 2 «Contabilidad pendiente y vehículos»: pase 633, estados financieros, SPEC 15 y permisos, sin SQL real.</summary>
public sealed class ContabilidadVehiculosTests
{
    private static readonly DateOnly Day = new(2026, 7, 25);

    private static readonly PostingAccountConfig[] Config =
    [
        new(10, "CAJA", "111.01.01", 1), new(20, "ITBIS EN VENTAS", "213.01.01", 1), new(21, "ITBIS EN COMPRAS", "213.01.01", 1),
        new(30, "CUENTAS POR COBRAR", "111.03.01", 1), new(50, "CUENTAS POR PAGAR", "211.01", 1), new(60, "VENTAS DE CONTADO", "41.01", 1),
        new(70, "VENTAS A CREDITO", "41.01", 1), new(80, "DEVOLUCIONES", "42.02", 1), new(81, "DESCUENTOS", "42.01", 1),
        new(82, "VOUCHER", "42.01", 1), new(99, "COMPRAS", "51.01", 1), new(100, "FLETE", "51.02", 1), new(101, "DESC. COMPRAS", "512.02", 1),
    ];

    private static PostingAccountStatus[] Accounts(int comprasStatus = 0, int cajaType = 2) =>
    [
        new("111.01.01", "CAJA GENERAL", cajaType, 0, 1), new("111.03.01", "CXC", 2, 0, 1), new("213.01.01", "ITBIS", 2, 0, 1),
        new("211.01", "CXP", 2, 0, 1), new("41.01", "PRODUCTOS", 2, 0, 1), new("42.01", "DESCUENTO", 2, 0, 1), new("42.02", "DEVOLUCIONES", 2, 0, 1),
        new("51.01", "COMPRAS", 2, comprasStatus, 1), new("51.02", "FLETE", 2, 0, 1), new("512.02", "DESC COMPRAS", 2, 0, 1),
    ];

    private static PostingDaySnapshot Snapshot(string cls, Dictionary<string, decimal> amounts, int documents = 3, int unsupported = 0,
        PostingAccountConfig[]? config = null, PostingAccountStatus[]? accounts = null, int entryTypes = 1) =>
        new(cls, Day, documents, unsupported, amounts, config ?? Config, accounts ?? Accounts(), entryTypes);

    // Día VE00000524 (6 jun 2025) del legacy: 120 facturas de contado y 9 a crédito.
    private static readonly Dictionary<string, decimal> VentasLegacy = new()
    {
        ["CajaContado"] = 314730.19m, ["DescuentoContado"] = 1807.31m, ["DescuentoCredito"] = 756.91m, ["CxcCredito"] = 22434.33m,
        ["VentasCredito"] = 19769.07m, ["Itbis"] = 51416.02m, ["VentasContado"] = 268543.65m,
    };

    // ---------------- 633 reglas ----------------

    [Fact]
    public void SalesPostingReproducesLegacyEntryVe524()
    {
        var preview = AccountingPostingPlanner.Plan(AccountingPostingRules.Find("VE")!, Snapshot("VE", VentasLegacy), PeriodLookupStatus.Activo);
        Assert.True(preview.CanPost, string.Join(" ", preview.Blockers));
        Assert.Equal(339728.74m, preview.TotalDebits);
        Assert.Equal(preview.TotalDebits, preview.TotalCredits);
        Assert.Equal(["111.01.01", "42.01", "42.01", "111.03.01", "41.01", "213.01.01", "41.01"], preview.Lines.Select(line => line.AccountCode));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], preview.Lines.Select(line => line.Order));
        Assert.Equal("PASE DE VENTAS DEL DIA:25/07/2026", preview.Concept);
        Assert.True(preview.HasInferredRules);
    }

    [Fact]
    public void ZeroLinesAreOmittedAndOrderRenumberedLikeLegacy()
    {
        var amounts = new Dictionary<string, decimal> { ["CajaContado"] = 1580m, ["Itbis"] = 241.01m, ["VentasContado"] = 1338.99m };
        var preview = AccountingPostingPlanner.Plan(AccountingPostingRules.Find("VE")!, Snapshot("VE", amounts), PeriodLookupStatus.Activo);
        Assert.Equal([1, 2, 3], preview.Lines.Select(line => line.Order));
        Assert.Equal(["111.01.01", "213.01.01", "41.01"], preview.Lines.Select(line => line.AccountCode));
        Assert.True(preview.CanPost);
    }

    [Fact]
    public void ReturnsCreditVoucherCashAndReceivableByTipdev()
    {
        var amounts = new Dictionary<string, decimal>
        {
            ["Devolucion"] = 12288.14m + 279.98m, ["Itbis"] = 2211.86m + 50.40m, ["Voucher"] = 330.38m, ["Caja"] = 0m, ["CuentasPorCobrar"] = 14500m,
        };
        var preview = AccountingPostingPlanner.Plan(AccountingPostingRules.Find("DV")!, Snapshot("DV", amounts), PeriodLookupStatus.Activo);
        Assert.True(preview.CanPost, string.Join(" ", preview.Blockers));
        Assert.Equal(["42.02", "213.01.01", "42.01", "111.03.01"], preview.Lines.Select(line => line.AccountCode));
        Assert.Equal(14830.38m, preview.TotalDebits);
    }

    [Fact]
    public void CollectionsDebitCashNetOfDiscount()
    {
        var amounts = new Dictionary<string, decimal> { ["Caja"] = 15000m, ["Descuento"] = 750.56m, ["CuentasPorCobrar"] = 15750.56m };
        var preview = AccountingPostingPlanner.Plan(AccountingPostingRules.Find("IG")!, Snapshot("IG", amounts), PeriodLookupStatus.Activo);
        Assert.True(preview.CanPost);
        Assert.False(preview.HasInferredRules);
        Assert.Equal(15750.56m, preview.TotalCredits);
    }

    [Theory]
    [InlineData("anulada", "La cuenta 51.01 está anulada en el catálogo.")]
    [InlineData("blanco", "está en blanco en la configuración de cuentas")]
    [InlineData("falta", "no está configurada")]
    [InlineData("periodo", "está cerrado")]
    [InlineData("tipo", "El tipo de transacción CP")]
    [InlineData("fuera", "no encajan en la regla confirmada")]
    [InlineData("vacio", "No hay documentos activos pendientes")]
    [InlineData("descuadre", "no cuadran")]
    public void PurchasesAreBlockedWithExplicitReasons(string scenario, string expected)
    {
        var amounts = new Dictionary<string, decimal> { ["Compras"] = 292269.04m, ["Itbis"] = 52608.33m, ["Descuento"] = 0.57m, ["CuentasPorPagar"] = 344876.80m };
        if (scenario == "descuadre") amounts["CuentasPorPagar"] = 344876.00m;
        var config = scenario switch
        {
            "blanco" => Config.Select(item => item.Number == 99 ? item with { Account = "" } : item).ToArray(),
            "falta" => Config.Where(item => item.Number != 99).ToArray(),
            _ => Config,
        };
        var snapshot = Snapshot("CP", amounts, documents: scenario == "vacio" ? 0 : 5, unsupported: scenario == "fuera" ? 1 : 0, config: config,
            accounts: Accounts(comprasStatus: scenario == "anulada" ? 1 : 0), entryTypes: scenario == "tipo" ? 0 : 1);
        var preview = AccountingPostingPlanner.Plan(AccountingPostingRules.Find("CP")!, snapshot,
            scenario == "periodo" ? PeriodLookupStatus.Cerrado : PeriodLookupStatus.Activo);
        Assert.False(preview.CanPost);
        Assert.Contains(preview.Blockers, text => text.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void ControlAccountsCannotReceivePosting()
    {
        var amounts = new Dictionary<string, decimal> { ["Caja"] = 10m, ["CuentasPorCobrar"] = 10m };
        var preview = AccountingPostingPlanner.Plan(AccountingPostingRules.Find("IG")!, Snapshot("IG", amounts, accounts: Accounts(cajaType: 1)),
            PeriodLookupStatus.Activo);
        Assert.Contains(preview.Blockers, text => text.Contains("es de control", StringComparison.Ordinal));
    }

    [Fact]
    public async Task BlockedClassesNeverReachTheStore()
    {
        var store = new PostingStore();
        var service = new AccountingPostingService(store, new PeriodQueries());
        foreach (var blocked in AccountingPostingRules.BlockedClasses)
        {
            var preview = await service.PreviewAsync(blocked.Class, Day);
            Assert.Equal("Accounting.PostingRuleUnconfirmed", preview.Error.Code);
            var post = await service.PostAsync(new PostDayCommand(blocked.Class, Day, 7, true, 1, 1));
            Assert.Equal("Accounting.PostingRuleUnconfirmed", post.Error.Code);
        }

        Assert.Equal(0, store.Calls);
        Assert.Equal("Accounting.PostingClassUnknown", (await service.PreviewAsync("ZZ", Day)).Error.Code);
    }

    [Fact]
    public async Task PostingRequiresUnchangedPreviewAndAcceptedInferredRules()
    {
        var store = new PostingStore { Snapshot = Snapshot("VE", VentasLegacy) };
        var service = new AccountingPostingService(store, new PeriodQueries());
        var changed = await service.PostAsync(new PostDayCommand("VE", Day, 7, true, 4, 339728.74m));
        Assert.Equal("Accounting.PostingChanged", changed.Error.Code);
        var notAccepted = await service.PostAsync(new PostDayCommand("VE", Day, 7, false, 3, 339728.74m));
        Assert.Equal("Accounting.PostingInferredRulesNotAccepted", notAccepted.Error.Code);
        var noActor = await service.PostAsync(new PostDayCommand("VE", Day, 0, true, 3, 339728.74m));
        Assert.Equal("Accounting.ActorRequired", noActor.Error.Code);
        var posted = await service.PostAsync(new PostDayCommand("VE", Day, 7, true, 3, 339728.74m));
        Assert.True(posted.IsSuccess);
        Assert.Equal("VE00000529", posted.Value!.EntryNumber);
        Assert.Equal(7, store.Planned!.Lines.Count);
    }

    [Fact]
    public void ProcedureXmlUsesLegacyNodesAndIntegerOrder()
    {
        var preview = AccountingPostingPlanner.Plan(AccountingPostingRules.Find("VE")!, Snapshot("VE", VentasLegacy), PeriodLookupStatus.Activo);
        var xml = AccountingPostingStore.BuildXml(preview, 15);
        Assert.Equal("15", xml.Element("Codusu")!.Value);
        Assert.Equal("1", xml.Element("Retorno")!.Value);
        Assert.Equal("339728.74", xml.Element("Totdeb")!.Value);
        Assert.Equal("339728.74", xml.Element("Totcre")!.Value);
        var lines = xml.Elements("Detalle").ToArray();
        Assert.Equal(7, lines.Length);
        Assert.Equal("7", lines[^1].Element("Orden")!.Value);
        Assert.Equal("0.00", lines[0].Element("Moncre")!.Value);
    }

    [Theory]
    [InlineData("VE", "dbo.invdbfventas", "fecfac")]
    [InlineData("CP", "dbo.invdbfcompras", "fecfac")]
    [InlineData("IG", "dbo.cxcdbfcobros", "feccob")]
    [InlineData("DV", "dbo.invdbfdevventas", "fecdev")]
    public void LinkStatementOnlyTouchesPendingDocumentsOfTheDay(string cls, string table, string column)
    {
        var sql = AccountingPostingStore.LinkSql(cls);
        Assert.StartsWith($"UPDATE {table} SET codtra = @Number WHERE nulo = 0 AND RTRIM(ISNULL(codtra, '')) = ''", sql, StringComparison.Ordinal);
        Assert.Contains($"{column} >= @From AND {column} < @ToExclusive", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("{hint}", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("UPDLOCK", sql, StringComparison.Ordinal);
    }

    // ---------------- Estados financieros ----------------

    private static TrialBalanceRow Row(string code, int level, decimal group, decimal nature, decimal debits, decimal credits, decimal balance) =>
        new(code, code, "", level, level == 1 ? 1 : 2, nature, group, 0, debits, credits, balance);

    [Fact]
    public void IncomeStatementSignsByGroupAndSubtractsContraAccounts()
    {
        var report = new TrialBalanceReport(DateTime.UtcNow, new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31),
        [
            Row("4", 1, 4, 2, 100, 1100, 1000), Row("41.01", 2, 4, 2, 0, 1100, 1100), Row("42.01", 2, 4, 2, 100, 0, -100),
            Row("5", 1, 5, 1, 600, 0, 600), Row("6", 1, 6, 1, 250, 50, 200), Row("1", 1, 1, 1, 900, 0, 900),
        ], 0, 0, []);
        var statement = FinancialStatementsService.BuildIncome(report, 2);
        Assert.Equal(1000m, statement.Sections[0].Total);
        Assert.Equal(-100m, statement.Sections[0].Lines.Single(line => line.Code == "42.01").Amount);
        Assert.Equal(400m, statement.GrossProfit);
        Assert.Equal(200m, statement.NetIncome);
        Assert.Contains(statement.Warnings, text => text.Contains("inferido", StringComparison.Ordinal));
    }

    [Fact]
    public void BalanceSheetAddsAccumulatedResultAndReportsDifference()
    {
        var report = new TrialBalanceReport(DateTime.UtcNow, new DateOnly(2025, 12, 31), new DateOnly(2025, 12, 31),
        [
            Row("1", 1, 1, 1, 0, 0, 1500), Row("15.02", 2, 1, 2, 0, 0, 100), Row("2", 1, 2, 2, 0, 0, 800), Row("3", 1, 3, 2, 0, 0, 300),
            Row("4", 1, 4, 2, 0, 0, 1000), Row("5", 1, 5, 1, 0, 0, 450), Row("6", 1, 6, 1, 0, 0, 150),
        ], 0, 0, []);
        var sheet = FinancialStatementsService.BuildBalance(report, new DateOnly(2025, 12, 31), 2);
        Assert.Equal(-100m, sheet.Sections[0].Lines.Single(line => line.Code == "15.02").Amount);
        Assert.Equal(400m, sheet.AccumulatedResult);
        Assert.Equal(1500m, sheet.TotalAssets);
        Assert.Equal(1500m, sheet.TotalLiabilitiesAndEquity);
        Assert.Equal(0m, sheet.Difference);
        var unbalanced = FinancialStatementsService.BuildBalance(report with { Rows = [.. report.Rows.Where(row => row.Code != "3")] }, new DateOnly(2025, 12, 31), 2);
        Assert.Equal(300m, unbalanced.Difference);
        Assert.Contains(unbalanced.Warnings, text => text.Contains("difieren", StringComparison.Ordinal));
    }

    // ---------------- SPEC 15 vehículos ----------------

    private static LastVehicleService Service(DateTime last, DateTime? registered, int timeCode = 0) =>
        new(1, "A000001", "TOYOTA COROLLA 2015", 9, "CLIENTE QA", "8090000000", timeCode, "A000495873", last, 105000m, registered);

    [Fact]
    public void AlertUsesRegisteredNextChangeDateFirst()
    {
        var alert = VehicleServices.Evaluate(Service(new DateTime(2026, 7, 27), new DateTime(2026, 10, 25), 3), null, new DateOnly(2026, 11, 5));
        Assert.Equal(MaintenanceAlertCriterion.FechaRegistrada, alert!.Criterion);
        Assert.Equal(-11, alert.DaysRemaining);
        Assert.Equal("Vencido", alert.Status);
        Assert.Contains("A000495873", alert.CriterionDetail, StringComparison.Ordinal);
    }

    [Fact]
    public void AlertFallsBackToVehicleTimeCodeAndThenToCycle()
    {
        var byVehicle = VehicleServices.Evaluate(Service(new DateTime(2026, 6, 1), new DateTime(1900, 1, 1), 4), null, new DateOnly(2026, 11, 5));
        Assert.Equal(MaintenanceAlertCriterion.TiempoVehiculo, byVehicle!.Criterion);
        Assert.Equal(new DateTime(2026, 11, 28), byVehicle.DueDate); // código 4 = 6 meses = 180 días
        Assert.Equal("Próximo", byVehicle.Status);
        var cycle = new ChangeCycle(1, "8000 KMS O 5 MESES", 8000, 5);
        var byCycle = VehicleServices.Evaluate(Service(new DateTime(2026, 6, 1), null, 0), cycle, new DateOnly(2026, 11, 5));
        Assert.Equal(MaintenanceAlertCriterion.CicloCambio, byCycle!.Criterion);
        Assert.Equal(new DateTime(2026, 10, 29), byCycle.DueDate);
        Assert.Null(VehicleServices.Evaluate(Service(new DateTime(2026, 6, 1), null, 0), null, new DateOnly(2026, 11, 5)));
    }

    [Fact]
    public async Task AlertsFilterWindowAndPaginate()
    {
        var store = new VehicleStore
        {
            Last =
            [
                Service(new DateTime(2026, 7, 1), new DateTime(2026, 11, 10)) with { VehicleId = 1, Plate = "B" },
                Service(new DateTime(2026, 7, 1), new DateTime(2026, 11, 1)) with { VehicleId = 2, Plate = "A" },
                Service(new DateTime(2026, 1, 1), new DateTime(2026, 3, 1)) with { VehicleId = 3, Plate = "C" },
                Service(new DateTime(2026, 7, 1), new DateTime(2027, 1, 1)) with { VehicleId = 4, Plate = "D" },
            ],
        };
        var result = await new VehicleServices(store).GetAlertsAsync(new MaintenanceAlertQuery(15, 90, null, null, 1, 1), new DateOnly(2026, 11, 5));
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.Alerts.TotalItems);
        Assert.Equal(1, result.Value.Overdue);
        Assert.Equal(1, result.Value.Upcoming);
        Assert.Equal("A", result.Value.Alerts.Items.Single().Plate);
        Assert.Equal(2, result.Value.Alerts.TotalPages);
        Assert.Equal("Vehiculos.CycleNotFound",
            (await new VehicleServices(store).GetAlertsAsync(new MaintenanceAlertQuery(15, 90, 99, null, 1, 10), new DateOnly(2026, 11, 5))).Error.Code);
        Assert.Equal("Vehiculos.InvalidFilter",
            (await new VehicleServices(store).GetAlertsAsync(new MaintenanceAlertQuery(-1, 90, null, null, 1, 10), new DateOnly(2026, 11, 5))).Error.Code);
    }

    [Fact]
    public async Task HistoryRequiresAnExistingUniqueVehicle()
    {
        var store = new VehicleStore();
        Assert.Equal("Vehiculo.NotFound", (await new VehicleServices(store).GetHistoryAsync(5, 50)).Error.Code);
        store.Matches = 2;
        Assert.Equal("Vehiculos.AmbiguousIdentity", (await new VehicleServices(store).GetHistoryAsync(5, 50)).Error.Code);
        store.Matches = 1;
        var history = await new VehicleServices(store).GetHistoryAsync(5, 500);
        Assert.True(history.IsSuccess);
        Assert.Equal(200, store.LastMaximum);
        Assert.Equal("Vehiculos.InvalidFilter", (await new VehicleServices(store).GetModelUsageAsync(0, 2017, null)).Error.Code);
    }

    // ---------------- HTTP: permisos por código legacy ----------------

    [Theory]
    [InlineData("GET", "/api/accounting/postings/rules", 633, 0)]
    [InlineData("GET", "/api/accounting/postings/preview?class=VE&date=2026-07-25", 633, 0)]
    [InlineData("POST", "/api/accounting/postings", 633, 1)]
    [InlineData("GET", "/api/accounting/reports/income-statement?from=2025-01-01&to=2025-12-31", 652, 4)]
    [InlineData("GET", "/api/accounting/reports/balance-sheet?asOf=2025-12-31", 652, 4)]
    [InlineData("GET", "/api/accounting/reports/balance-sheet?asOf=2025-12-31", 655, 4)]
    [InlineData("GET", "/api/vehiculos/5/historial", 120, 0)]
    [InlineData("GET", "/api/vehiculos/historial-uso?modelId=66&year=2017", 121, 0)]
    [InlineData("GET", "/api/vehiculos/alertas", 125, 0)]
    public async Task EndpointsRequireTheirLegacyCodeAndCapability(string method, string path, int code, int capability)
    {
        var fake = new ContabilidadFiscalTests.CallCounter();
        using var factory = new CancellationApiTestFactory(services =>
        {
            Replace<IAccountingPosting>(services, fake); Replace<IFinancialStatements>(services, fake); Replace<IVehicleServices>(services, fake);
        });
        using var client = factory.CreateClient();
        factory.Repository.Permissions = [Grant(code, capability == 0 ? -1 : 0)];
        await CancellationApiTestFactory.LoginAsync(client);
        await CancellationApiTestFactory.AddCsrfAsync(client); // el token antifalsificación queda ligado a la sesión iniciada.
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, method, path)).StatusCode);
        Assert.Equal(0, fake.Calls);
        factory.Repository.Permissions = [Grant(code, capability)];
        var allowed = await Send(client, method, path);
        Assert.NotEqual(HttpStatusCode.Forbidden, allowed.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, allowed.StatusCode);
        Assert.True(fake.Calls == 1, $"{allowed.StatusCode}: {await allowed.Content.ReadAsStringAsync()}");
        Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Fact]
    public async Task OrdersListUsesThePreInvoiceOpenCode()
    {
        var fake = new ContabilidadFiscalTests.CallCounter();
        using var factory = new CancellationApiTestFactory(services => Replace<IOrdersQueries>(services, fake));
        using var client = factory.CreateClient();
        factory.Repository.Permissions = [];
        await CancellationApiTestFactory.LoginAsync(client);
        var response = await client.GetAsync("/api/orders/get-all-orders");
        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(1, fake.Calls);
    }

    private static Task<HttpResponseMessage> Send(HttpClient client, string method, string path) => method == "GET"
        ? client.GetAsync(path)
        : client.PostAsJsonAsync(path, new { clase = "VE", fecha = "2026-07-25", documentosEsperados = 1, totalEsperado = 1, aceptarReglasInferidas = true });

    /// <summary>-1: sin el código (otro código ajeno con todo); 0: solo consultar; 1..4: crear, modificar, cancelar, imprimir.</summary>
    private static AccessGrant Grant(int code, int capability) => capability < 0
        ? new AccessGrant(code + 1000, "Otro", true, true, true, true, true)
        : new AccessGrant(code, "QA", true, capability == 1, capability == 2, capability == 3, capability == 4);

    private static void Replace<T>(IServiceCollection services, ContabilidadFiscalTests.CallCounter fake) where T : class
    {
        services.RemoveAll<T>();
        services.AddSingleton(fake.As<T>());
    }

    // ---------------- dobles ----------------

    private sealed class PeriodQueries : IAccountingQueries
    {
        public Task<IReadOnlyList<Account>> GetAccountsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<JournalEntryType>> GetEntryTypesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<AccountingPeriod>> GetPeriodsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<JournalEntryWithLines>> GetJournalEntriesWithLinesAsync(DateTime desde, DateTime hasta, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PeriodLookupStatus> GetPeriodStatusAsync(DateTime fecha, CancellationToken cancellationToken = default) => Task.FromResult(PeriodLookupStatus.Activo);
        public Task<bool> PeriodExistsAsync(int anio, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> HasFiscalCloseAsync(int anio, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class PostingStore : IAccountingPostingStore
    {
        public int Calls { get; private set; }
        public PostingDaySnapshot? Snapshot { get; set; }
        public PostingPreview? Planned { get; private set; }

        public Task<IReadOnlyList<PostingAccountConfig>> GetConfigAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PostingAccountConfig>>(Config);

        public Task<PostingDaySnapshot> GetSnapshotAsync(PostingClassRule rule, DateOnly date, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Snapshot!); }

        public Task<Result<PostingResult>> PostAsync(PostingClassRule rule, DateOnly date, int userCode,
            Func<PostingDaySnapshot, Result<PostingPreview>> plan, CancellationToken cancellationToken = default)
        {
            Calls++;
            var planned = plan(Snapshot!);
            if (planned.IsFailure) return Task.FromResult(Result<PostingResult>.Failure(planned.Error));
            Planned = planned.Value;
            return Task.FromResult(Result<PostingResult>.Success(new PostingResult("VE00000529", rule.Class, date, Planned!.Documents, Planned.TotalDebits)));
        }
    }

    private sealed class VehicleStore : IVehicleServiceStore
    {
        public int Matches { get; set; }
        public int LastMaximum { get; private set; }
        public IReadOnlyList<LastVehicleService> Last { get; set; } = [];

        public Task<(LastVehicleService? Vehicle, int Matches)> GetVehicleAsync(int vehicleId, CancellationToken cancellationToken = default) =>
            Task.FromResult<(LastVehicleService?, int)>(Matches == 0 ? (null, 0) : (Service(DateTime.Today, null), Matches));

        public Task<(int Total, IReadOnlyList<VehicleServiceRecord> Services)> GetServicesAsync(string plate, int maximum, CancellationToken cancellationToken = default)
        { LastMaximum = maximum; return Task.FromResult<(int, IReadOnlyList<VehicleServiceRecord>)>((0, [])); }

        public Task<IReadOnlyList<ModelUsageRow>> GetModelUsageAsync(int modelId, int year, int? departmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ModelUsageRow>>([]);

        public Task<IReadOnlyList<ChangeCycle>> GetCyclesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ChangeCycle>>([new ChangeCycle(1, "8000 KMS O 5 MESES", 8000, 5)]);

        public Task<IReadOnlyList<LastVehicleService>> GetLastServicesAsync(DateTime since, string? search, CancellationToken cancellationToken = default) =>
            Task.FromResult(Last);
    }
}
