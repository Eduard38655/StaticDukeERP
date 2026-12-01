using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Application.Modules.NCF;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;
using DukeERP.Infrastructure.Modules.Accounting;
using DukeERP.Infrastructure.Modules.NCF;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>Grupo Contabilidad y Fiscal: reglas, XML de SP legacy y permisos HTTP, sin SQL real.</summary>
public sealed class ContabilidadFiscalTests
{
    // ---------------- 626 modificar / anular ----------------

    private static JournalEntryEditState State(int nulo = 0, int? ver = 1, PeriodLookupStatus original = PeriodLookupStatus.Activo,
        PeriodLookupStatus destino = PeriodLookupStatus.Activo, int count = 1) =>
        new("ED00000001", new DateTime(2026, 7, 1), "ED", nulo, 0, "", count, ver, original, destino);

    [Theory]
    [InlineData(1, 1, 0, 0, 1, "Accounting.JournalEntryCancelled")]
    [InlineData(0, 0, 0, 0, 1, "Accounting.EntryTypeLocked")]
    [InlineData(0, 1, 1, 0, 1, "Accounting.PeriodClosed")]
    [InlineData(0, 1, 0, -1, 1, "Accounting.PeriodNotFound")]
    [InlineData(0, 1, 0, 0, 2, "Accounting.AmbiguousIdentity")]
    [InlineData(0, 1, 0, 0, 0, "Accounting.NotFound")]
    public void EditGuardRejectsUnsafeStates(int nulo, int ver, int original, int destino, int count, string code)
    {
        var result = JournalEntryOperationsService.GuardEditable(State(nulo, ver, (PeriodLookupStatus)original, (PeriodLookupStatus)destino, count));
        Assert.Equal(code, result.Error.Code);
    }

    [Fact]
    public async Task UpdateValidatesLinesBeforeReachingTheEditor()
    {
        var editor = new Editor();
        var service = new JournalEntryOperationsService(editor);
        var both = await service.UpdateAsync(Command([new("1101", 5m, 5m, 1), new("2101", 0m, 0m, 2)]));
        Assert.Equal("Accounting.JournalEntryLineAmount", both.Error.Code);
        var duplicatedOrder = await service.UpdateAsync(Command([new("1101", 5m, 0m, 1), new("2101", 0m, 5m, 1)]));
        Assert.Equal("Accounting.JournalEntryLineOrder", duplicatedOrder.Error.Code);
        Assert.Equal(0, editor.Calls);
        var ok = await service.UpdateAsync(Command([new("1101", 5m, 0m, 1), new("2101", 0m, 5m, 2)]));
        Assert.True(ok.IsSuccess);
        Assert.Equal(1, editor.Calls);
    }

    [Fact]
    public async Task CancelRequiresReason()
    {
        var editor = new Editor();
        var result = await new JournalEntryOperationsService(editor).CancelAsync(new("ED00000001", "  ", 7));
        Assert.Equal("Accounting.CancellationReason", result.Error.Code);
        Assert.Equal(0, editor.Calls);
    }

    [Fact]
    public void ModifyXmlResendsStoredTypeStatusAndPaymentNote()
    {
        var xml = JournalEntryEditor.BuildXml(Command([new("2101", 0m, 10.5m, 2), new("1101", 10.5m, 0m, 1)]),
            State() with { Estreg = 3, Notpag = "PAGADO" });
        Assert.Equal("ED", xml.Element("Codtip")!.Value);
        Assert.Equal("3", xml.Element("Estreg")!.Value);
        Assert.Equal("PAGADO", xml.Element("Notpag")!.Value);
        Assert.Equal("10.50", xml.Element("Totdeb")!.Value);
        Assert.Equal("1101", xml.Elements("Detalle").First().Element("Codcue")!.Value);
    }

    [Fact]
    public void LegacyResultAcceptsOnlyTheExpectedNumber()
    {
        Assert.True(JournalEntryEditor.LegacyResult([Row(("Retorno", "ED00000001"))], "ED00000001").IsSuccess);
        Assert.Equal("Accounting.JournalEntryWriteFailed",
            JournalEntryEditor.LegacyResult([Row(("Retorno", ""), ("cErrorMessage", "Error: no cuadra"))], "ED00000001").Error.Code);
        Assert.True(JournalEntryEditor.LegacyResult([], "ED00000001").IsFailure);
    }

    // ---------------- 600/601/602/629/632 ----------------

    [Fact]
    public void ProcessGeneratesTwelveConsecutiveMonths()
    {
        var months = AccountingMaintenanceService.BuildPeriod(new GeneratePeriodCommand(14, new DateOnly(2025, 12, 15)));
        Assert.Equal(12, months.Count);
        Assert.Equal(("Diciembre", new DateTime(2025, 12, 1), new DateTime(2025, 12, 31)), (months[0].Description, months[0].StartDate, months[0].EndDate));
        Assert.Equal(("Noviembre", 12, new DateTime(2026, 11, 30)), (months[11].Description, months[11].Order, months[11].EndDate));
        Assert.Equal(new DateTime(2026, 2, 28), months[2].EndDate);
    }

    [Fact]
    public void LevelAndGroupDeriveFromParentAndCode()
    {
        var parent = new AccountState("111.01", "111", 1, 4, 0, 1, 1, 1);
        Assert.Equal((5, 1), AccountingMaintenanceService.Derive(new AccountWriteCommand("111.01.09", "X", "111.01", 2, 1, 0, 0), parent));
        Assert.Equal((1, 7), AccountingMaintenanceService.Derive(new AccountWriteCommand("7", "X", "", 1, 1, 0, 0), null));
    }

    [Fact]
    public async Task AccountRulesRejectBadPrefixAndAuxiliaryParent()
    {
        var store = new MaintenanceStore();
        var service = new AccountingMaintenanceService(store, new Queries(), new Writer());
        var prefix = await service.CreateAccountAsync(new AccountWriteCommand("112.01", "Caja", "111", 2, 1, 0, 0));
        Assert.Equal("Accounting.InvalidAccount", prefix.Error.Code);
        Assert.Equal(0, store.Writes);
        store.Parent = new AccountState("111", "11", 2, 3, 0, 1, 0, 0);
        var auxiliary = await service.CreateAccountAsync(new AccountWriteCommand("111.09", "Caja", "111", 2, 1, 0, 0));
        Assert.Equal("Accounting.InvalidAccount", auxiliary.Error.Code);
        store.Parent = store.Parent with { Type = 1 };
        Assert.True((await service.CreateAccountAsync(new AccountWriteCommand("111.09", "Caja", "111", 2, 1, 0, 0))).IsSuccess);
    }

    [Fact]
    public async Task MonthsCloseInOrderAndReopenFromTheLast()
    {
        var store = new MaintenanceStore();
        var service = new AccountingMaintenanceService(store, new Queries(), new Writer());
        store.Period = new PeriodSetState(3, AccountingMaintenanceService.BuildPeriod(new(3, new DateOnly(2026, 1, 1))), 0, 0, 0);
        Assert.Equal("Accounting.PreviousMonthOpen", (await service.CloseMonthAsync(3, 2)).Error.Code);
        Assert.True((await service.CloseMonthAsync(3, 1)).IsSuccess);
        store.Period = store.Period with { Months = store.Period.Months.Select(m => m.Order <= 2 ? m with { Status = 1 } : m).ToArray() };
        Assert.Equal("Accounting.LaterMonthClosed", (await service.ReopenMonthAsync(3, 1)).Error.Code);
        Assert.True((await service.ReopenMonthAsync(3, 2)).IsSuccess);
        store.Period = store.Period with { ActiveFiscalCloses = 1 };
        Assert.Equal("Accounting.PeriodClosed", (await service.ReopenMonthAsync(3, 2)).Error.Code);
    }

    [Fact]
    public async Task DeletePeriodKeepsEntriesCovered()
    {
        var store = new MaintenanceStore { Period = new PeriodSetState(3, AccountingMaintenanceService.BuildPeriod(new(3, new DateOnly(2026, 1, 1))), 0, 0, 4) };
        var service = new AccountingMaintenanceService(store, new Queries(), new Writer());
        Assert.Equal("Accounting.PeriodHasEntries", (await service.DeletePeriodAsync(3)).Error.Code);
        store.Period = store.Period with { OrphanedEntries = 0 };
        Assert.True((await service.DeletePeriodAsync(3)).IsSuccess);
    }

    [Fact]
    public async Task OpeningBalancePostsBalancedBiEntryOnce()
    {
        var store = new MaintenanceStore { Opening = new([new("1101", "Caja", 100m, 0m), new("31", "Capital", 0m, 100m)], 100m, 100m, 0) };
        var writer = new Writer();
        var service = new AccountingMaintenanceService(store, new Queries(), writer);
        var posted = await service.PostOpeningBalanceAsync(new(new DateTime(2026, 1, 1), "", 9));
        Assert.True(posted.IsSuccess);
        Assert.Equal("BI", writer.Last!.TipoEntrada);
        Assert.Equal(2, writer.Last.Lineas.Count);
        store.Opening = store.Opening with { ExistingOpeningEntries = 1 };
        Assert.Equal("Accounting.OpeningBalanceExists", (await service.PostOpeningBalanceAsync(new(new DateTime(2026, 1, 1), "", 9))).Error.Code);
        store.Opening = new([new("1101", "Caja", 100m, 0m), new("31", "Capital", 0m, 90m)], 100m, 90m, 0);
        Assert.Equal("Accounting.OpeningBalanceUnbalanced", (await service.PostOpeningBalanceAsync(new(new DateTime(2026, 1, 1), "", 9))).Error.Code);
    }

    // ---------------- 653/655 ----------------

    [Fact]
    public void LedgerRunningBalanceFollowsNatureExceptInSummary()
    {
        var account = Row(("Code", "211.01"), ("Description", "CxP"), ("Nature", 2m), ("Matches", 1), ("DebAnt", 0m), ("CreAnt", 100m));
        var movements = new[] { Row(("Code", "211.01"), ("Date", new DateTime(2026, 1, 2)), ("Number", "CP1"), ("Type", "CP"), ("Reference", ""),
            ("Ncf", ""), ("Concept", "x"), ("Debit", 0m), ("Credit", 50m)) };
        var detailed = AccountingLedgerQueries.BuildAccount(account, movements, (0m, 50m), false);
        Assert.Equal(100m, detailed.PreviousBalance);
        Assert.Equal(150m, detailed.Movements[0].RunningBalance);
        Assert.Equal(150m, detailed.FinalBalance);
        var summary = AccountingLedgerQueries.BuildAccount(account, [], (0m, 50m), true);
        Assert.Equal(-100m, summary.PreviousBalance);
        Assert.Equal(-150m, summary.FinalBalance);
    }

    // ---------------- 800 / 606-608 ----------------

    [Fact]
    public async Task SequenceCreationRejectsOverlapAndLongNumbers()
    {
        var store = new SequenceStore { Existing = [new(1, "31", "E", 1, 100, 10, 0, new DateTime(2026, 1, 1), 1)] };
        var service = new FiscalSequenceService(store);
        var command = new CreateFiscalSequenceCommand(new DateTime(2026, 5, 1), "S1", "A1", "31", "e", 50, 150, new DateTime(2027, 5, 1), 4);
        Assert.Equal("Fiscal.SequenceOverlap", (await service.CreateAsync(command)).Error.Code);
        Assert.Equal("Fiscal.InvalidSequence", (await service.CreateAsync(command with { NumeroSolicitud = "12345678901" })).Error.Code);
        Assert.True((await service.CreateAsync(command with { Inicio = 101, Fin = 200 })).IsSuccess);
        Assert.Equal("E", store.Created!.Serie);
        var xml = FiscalSequenceStore.BuildXml(store.Created);
        Assert.Equal("100", xml.Element("Ncf_aprobados")!.Value);
        Assert.Equal("2027-05-01", xml.Element("Fecven_ncf")!.Value);
    }

    [Fact]
    public void RegenerationDecisionProtectsPeriodsAnd608()
    {
        Assert.Equal(0, FiscalPeriodService.DecideProcess(607, []).Value);
        var header = new StoredFiscalHeader(5, DateTime.Today, "202606", 3, 1m, 1m, 1);
        Assert.Equal(5, FiscalPeriodService.DecideProcess(607, [header]).Value);
        Assert.Equal("Fiscal.Regenerate608Blocked", FiscalPeriodService.DecideProcess(608, [header]).Error.Code);
        Assert.Equal("Fiscal.DuplicatePeriod", FiscalPeriodService.DecideProcess(606, [header, header]).Error.Code);
    }

    [Theory]
    [InlineData("2026-06", "202606")]
    [InlineData("202612", "202612")]
    public void PeriodAcceptsBothFormats(string input, string expected)
    {
        Assert.NotNull(FiscalPeriodService.ParsePeriod(input, out var normalized));
        Assert.Equal(expected, normalized);
        Assert.Null(FiscalPeriodService.ParsePeriod("202613", out _));
    }

    [Fact]
    public void DgiiTxtUsesPipeLayout()
    {
        var row = new FiscalRow
        {
            ["rnccli"] = "131-0000001", ["tipreg"] = 1, ["ncfreg"] = "E310000000001", ["ncfmod"] = "", ["tipo_ingreso"] = "01",
            ["fecfac"] = new DateTime(2026, 6, 3), ["fecha_retencion"] = null, ["monfac"] = 100m, ["monitb"] = 18m, ["venta_efectivo"] = 118m, ["ordreg"] = 1,
        };
        var text = DgiiTxtBuilder.Build(607, "001-0000001-1", "202606", [row]);
        var lines = text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("607|00100000011|202606|1", lines[0]);
        Assert.Equal("1310000001|1|E310000000001||01|20260603||100.00|18.00||||||||118.00||||||", lines[1]);
        var annulled = DgiiTxtBuilder.Build(608, "1", "202606", [new FiscalRow { ["ncfreg"] = "B0100000005", ["fecfac"] = new DateTime(2026, 6, 1), ["codtip"] = 4 }]);
        Assert.Contains("B0100000005|20260601|04", annulled, StringComparison.Ordinal);
    }

    [Fact]
    public void FiscalXmlUsesProcedureElementNames()
    {
        var xml = FiscalPeriodStore.BuildXml(608, "202606", new("1", "EMPRESA"), [new FiscalRow { ["codtip"] = 4, ["feccan"] = new DateTime(2026, 6, 2), ["ncfreg"] = "B01" }], 7, 0);
        Assert.Equal("INSERTAR", xml.Element("Proceso")!.Value);
        Assert.Equal("4", xml.Element("Detalle")!.Element("Codtip")!.Value);
        Assert.Equal("Tipo_ingreso", FiscalPeriodStore.ElementName("tipo_ingreso"));
        Assert.Null(xml.Element("Totretitb"));
    }

    [Fact]
    public void FiscalXmlWritesIntegralNumericColumnsWithoutDecimals()
    {
        // QA real 2026-11-05: tipreg llega como numeric 1.00 y pa_ncf_606 lo lee como Int ("1.00" fallaba).
        var xml = FiscalPeriodStore.BuildXml(606, "202606", new("1", "EMPRESA"),
            [new FiscalRow { ["tipreg"] = 1.00m, ["monfac"] = 100.50m, ["itbret"] = 0m }], 7, 0);
        var detail = xml.Element("Detalle")!;
        Assert.Equal("1", detail.Element("Tipreg")!.Value);
        Assert.Equal("100.5", detail.Element("Monfac")!.Value);
        Assert.Equal("100.50", xml.Element("Totreg")!.Value);
    }

    // ---------------- HTTP: permisos por código legacy ----------------

    [Theory]
    [InlineData("PUT", "/api/accounting/journal-entries/ED00000001", 626, 2)]
    [InlineData("POST", "/api/accounting/journal-entries/ED00000001/cancel", 626, 3)]
    [InlineData("POST", "/api/accounting/accounts", 600, 1)]
    [InlineData("POST", "/api/accounting/entry-types/ED/cancel", 601, 3)]
    [InlineData("POST", "/api/accounting/periods/3/months/1/close", 629, 1)]
    [InlineData("GET", "/api/accounting/closing-preview?period=3", 630, 0)]
    [InlineData("POST", "/api/accounting/opening-balance", 632, 1)]
    [InlineData("GET", "/api/accounting/pending-postings?from=2026-06-01&to=2026-06-30", 633, 0)]
    [InlineData("GET", "/api/accounting/reports/trial-balance?from=2026-06-01&to=2026-06-30", 652, 4)]
    [InlineData("GET", "/api/accounting/reports/general-ledger?from=2026-06-01&to=2026-06-30", 653, 4)]
    [InlineData("GET", "/api/accounting/reports/journal-pages?from=2026-06-01&to=2026-06-30", 654, 4)]
    [InlineData("GET", "/api/accounting/reports/account-activity?from=2026-06-01&to=2026-06-30", 655, 4)]
    [InlineData("PUT", "/api/tax/sequences/1", 800, 2)]
    [InlineData("GET", "/api/fiscal/607/preview?period=202606", 826, 0)]
    [InlineData("POST", "/api/fiscal/606/generate", 825, 1)]
    [InlineData("GET", "/api/fiscal/608/stored?period=202606", 877, 0)]
    [InlineData("GET", "/api/fiscal/606/txt?period=202606", 850, 4)]
    [InlineData("GET", "/api/fiscal/credit-notes?from=2026-06-01&to=2026-06-30", 851, 4)]
    public async Task EndpointsRequireTheirLegacyCodeAndCapability(string method, string path, int code, int capability)
    {
        var fake = new CallCounter();
        using var factory = new CancellationApiTestFactory(services =>
        {
            Replace<IJournalEntryOperations>(services, fake); Replace<IAccountingMaintenance>(services, fake);
            Replace<IAccountingMaintenanceStore>(services, fake); Replace<IAccountingLedgerQueries>(services, fake);
            Replace<IFiscalSequenceService>(services, fake); Replace<IFiscalPeriodService>(services, fake);
        });
        using var client = factory.CreateClient();
        factory.Repository.Permissions = [Grant(code, capability == 0 ? -1 : 0)];
        await CancellationApiTestFactory.LoginAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, method, path)).StatusCode);
        Assert.Equal(0, fake.Calls);
        factory.Repository.Permissions = [Grant(code, capability)];
        var allowed = await Send(client, method, path);
        Assert.NotEqual(HttpStatusCode.Forbidden, allowed.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, allowed.StatusCode);
        Assert.Equal(0, factory.Sql.OpenCount);
    }

    private static Task<HttpResponseMessage> Send(HttpClient client, string method, string path) => method switch
    {
        "GET" => client.GetAsync(path),
        "PUT" => client.PutAsJsonAsync(path, new { fecha = "2026-06-01", concepto = "x", lineas = Array.Empty<object>(), fin = 10, fechaVencimiento = "2027-01-01" }),
        _ => client.PostAsJsonAsync(path, new { motivo = "x", codigo = "1", descripcion = "x", tipo = 2, naturaleza = 1, fecha = "2026-01-01", periodo = "202606" }),
    };

    /// <summary>Capability index: 0 consultar, 1 crear, 2 modificar, 3 cancelar, 4 imprimir; -1 = consultar sin ninguna otra.</summary>
    private static AccessGrant Grant(int code, int capability) => capability < 0
        ? new AccessGrant(code + 1, "Otro", true, true, true, true, true)
        : new AccessGrant(code, "QA", true, capability == 1, capability == 2, capability == 3, capability == 4);

    private static void Replace<T>(IServiceCollection services, CallCounter fake) where T : class
    {
        services.RemoveAll<T>();
        services.AddSingleton(fake.As<T>());
    }

    private static UpdateJournalEntryCommand Command(IReadOnlyList<JournalEntryLine> lines) =>
        new("ED00000001", new DateTime(2026, 7, 1), "REF", "Concepto", null, null, null, 7, lines);

    private static Dictionary<string, object> Row(params (string Key, object Value)[] values) =>
        values.ToDictionary(value => value.Key, value => value.Value);

    // ---------------- dobles ----------------

    private sealed class Editor : IJournalEntryEditor
    {
        public int Calls { get; private set; }
        public Task<Result<string>> UpdateAsync(UpdateJournalEntryCommand command, Func<JournalEntryEditState, Result> guard, CancellationToken cancellationToken = default)
        { Calls++; var allowed = guard(State()); return Task.FromResult(allowed.IsSuccess ? Result<string>.Success(command.Numero) : Result<string>.Failure(allowed.Error)); }
        public Task<Result> CancelAsync(CancelJournalEntryCommand command, Func<JournalEntryEditState, Result> guard, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(guard(State())); }
    }

    private sealed class Queries : IAccountingQueries
    {
        public Task<IReadOnlyList<Account>> GetAccountsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<JournalEntryType>> GetEntryTypesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<AccountingPeriod>> GetPeriodsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<JournalEntryWithLines>> GetJournalEntriesWithLinesAsync(DateTime desde, DateTime hasta, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PeriodLookupStatus> GetPeriodStatusAsync(DateTime fecha, CancellationToken cancellationToken = default) => Task.FromResult(PeriodLookupStatus.Activo);
        public Task<bool> PeriodExistsAsync(int anio, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> HasFiscalCloseAsync(int anio, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class Writer : IJournalEntryWriter
    {
        public CreateJournalEntryCommand? Last { get; private set; }
        public Task<Result<string>> ExecuteAsync(CreateJournalEntryCommand command, CancellationToken cancellationToken = default)
        { Last = command; return Task.FromResult(Result<string>.Success("BI00000001")); }
    }

    private sealed class MaintenanceStore : IAccountingMaintenanceStore
    {
        public int Writes { get; private set; }
        public AccountState? Parent { get; set; }
        public PeriodSetState Period { get; set; } = new(1, [], 0, 0, 0);
        public OpeningBalancePreview Opening { get; set; } = new([], 0, 0, 0);
        private Result Write(Result result) { if (result.IsSuccess) Writes++; return result; }
        public Task<Result> CreateAccountAsync(AccountWriteCommand command, Func<AccountState?, AccountState?, Result> guard, CancellationToken cancellationToken = default) => Task.FromResult(Write(guard(null, Parent)));
        public Task<Result> UpdateAccountAsync(AccountWriteCommand command, Func<AccountState?, AccountState?, Result> guard, CancellationToken cancellationToken = default) => Task.FromResult(Write(guard(null, Parent)));
        public Task<Result> CancelAccountAsync(string code, Func<AccountState?, Result> guard, CancellationToken cancellationToken = default) => Task.FromResult(Write(guard(null)));
        public Task<Result<AccountLevelUpdateResult>> UpdateLevelsAsync(CancellationToken cancellationToken = default) => Task.FromResult(Result<AccountLevelUpdateResult>.Success(new(0, 0)));
        public Task<Result> CreateEntryTypeAsync(EntryTypeWriteCommand command, Func<EntryTypeState?, Result> guard, CancellationToken cancellationToken = default) => Task.FromResult(Write(guard(null)));
        public Task<Result> UpdateEntryTypeAsync(EntryTypeWriteCommand command, Func<EntryTypeState?, Result> guard, CancellationToken cancellationToken = default) => Task.FromResult(Write(guard(null)));
        public Task<Result> CancelEntryTypeAsync(string code, Func<EntryTypeState?, Result> guard, CancellationToken cancellationToken = default) => Task.FromResult(Write(guard(null)));
        public Task<IReadOnlyList<PeriodMonth>> GetPeriodMonthsAsync(CancellationToken cancellationToken = default) => Task.FromResult(Period.Months);
        public Task<Result> GeneratePeriodAsync(IReadOnlyList<PeriodMonth> months, Func<PeriodSetState, Result> guard, CancellationToken cancellationToken = default) => Task.FromResult(Write(guard(Period)));
        public Task<Result> DeletePeriodAsync(int number, Func<PeriodSetState, Result> guard, CancellationToken cancellationToken = default) => Task.FromResult(Write(guard(Period)));
        public Task<Result> SetMonthStatusAsync(int number, int order, int status, Func<PeriodSetState, Result> guard, CancellationToken cancellationToken = default) => Task.FromResult(Write(guard(Period)));
        public Task<Result<ClosingPreview>> GetClosingPreviewAsync(int period, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<OpeningBalancePreview> GetOpeningBalanceAsync(CancellationToken cancellationToken = default) => Task.FromResult(Opening);
        public Task<IReadOnlyList<PendingPostingRow>> GetPendingPostingsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<PendingPostingRow>>([]);
    }

    private sealed class SequenceStore : IFiscalSequenceStore
    {
        public IReadOnlyList<FiscalSequenceState> Existing { get; set; } = [];
        public CreateFiscalSequenceCommand? Created { get; private set; }
        public Task<Result<int>> CreateAsync(CreateFiscalSequenceCommand command, Func<IReadOnlyList<FiscalSequenceState>, Result> guard, CancellationToken cancellationToken = default)
        {
            var allowed = guard(Existing);
            if (allowed.IsFailure) return Task.FromResult(Result<int>.Failure(allowed.Error));
            Created = command;
            return Task.FromResult(Result<int>.Success(2));
        }
        public Task<Result> UpdateAsync(UpdateFiscalSequenceCommand command, Func<FiscalSequenceState?, IReadOnlyList<FiscalSequenceState>, Result> guard, CancellationToken cancellationToken = default) =>
            Task.FromResult(guard(Existing.Count > 0 ? Existing[0] : null, Existing));
    }

    /// <summary>Doble genérico: cuenta llamadas y devuelve un fallo de validación (o el valor por defecto) sin tocar SQL.</summary>
    internal sealed class CallCounter
    {
        public int Calls;
        public T As<T>() where T : class
        {
            var proxy = DispatchProxy.Create<T, CounterProxy>();
            ((CounterProxy)(object)proxy).Owner = this;
            return proxy;
        }
    }

#pragma warning disable CA1852 // DispatchProxy necesita poder derivar el tipo proxy.
    internal class CounterProxy : DispatchProxy
    {
        public CallCounter Owner { get; set; } = null!;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Interlocked.Increment(ref Owner.Calls);
            var type = targetMethod!.ReturnType;
            if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(Task<>)) return Task.CompletedTask;
            var inner = type.GetGenericArguments()[0];
            var error = Error.Validation("QA.Fake", "Respuesta sintética.");
            object? value = inner == typeof(Result) ? Result.Failure(error)
                : inner.IsGenericType && inner.GetGenericTypeDefinition() == typeof(Result<>)
                    ? inner.GetMethod("Failure", BindingFlags.Public | BindingFlags.Static, [typeof(Error)])!.Invoke(null, [error])
                    : null;
            return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(inner).Invoke(null, [value]);
        }
    }
#pragma warning restore CA1852
}
