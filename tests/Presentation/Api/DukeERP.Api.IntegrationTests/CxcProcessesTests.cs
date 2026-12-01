using System.Net;
using System.Net.Http.Json;
using DukeERP.Application.Modules.Cxc;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.Cxc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>Procesos CxC con dobles: ninguna prueba abre SQL ni ejecuta procedimientos reales.</summary>
public sealed class CxcProcessesTests
{
    private static readonly DateOnly Today = new(2026, 11, 5);

    [Fact]
    public void CollectionNetFollowsTheLegacyDetailRule()
    {
        var command = Collection(new CxcCollectionApplicationInput
        {
            InvoiceNumber = "B1", Amount = 5500m, IsrRetention = 93.22m, ItbisRetention = 839m
        }) with { Payment = new() { Card = 4567.78m } };
        var (preview, error) = CxcProcessCalculator.Collection(command, [Invoice("B1", 5500m)]);
        Assert.Null(error);
        Assert.Equal(4567.78m, preview.Total);
        Assert.Equal(5500m, preview.Subtotal);
        Assert.Equal(93.22m, preview.IsrRetention);
    }

    [Fact]
    public void CollectionCannotExceedThePendingBalanceOrMismatchThePaymentForms()
    {
        var pending = new[] { Invoice("B1", 100m) };
        var over = CxcProcessCalculator.Collection(Collection(new CxcCollectionApplicationInput { InvoiceNumber = "B1", Amount = 100.01m }) with { Payment = new() { Cash = 100.01m } }, pending);
        Assert.Equal("Cxc.ExceedsBalance", over.Error!.Code);
        var mismatch = CxcProcessCalculator.Collection(Collection(new CxcCollectionApplicationInput { InvoiceNumber = "B1", Amount = 50m }) with { Payment = new() { Cash = 40m } }, pending);
        Assert.Equal("Cxc.InvalidDocument", mismatch.Error!.Code);
        var duplicated = CxcProcessCalculator.Collection(Collection(new CxcCollectionApplicationInput { InvoiceNumber = "B1", Amount = 10m }, new CxcCollectionApplicationInput { InvoiceNumber = "b1", Amount = 10m }) with { Payment = new() { Cash = 20m } }, pending);
        Assert.Equal("Cxc.InvalidDocument", duplicated.Error!.Code);
        var unknown = CxcProcessCalculator.Collection(Collection(new CxcCollectionApplicationInput { InvoiceNumber = "B9", Amount = 10m }) with { Payment = new() { Cash = 10m } }, pending);
        Assert.Equal("Cxc.InvoiceNotAvailable", unknown.Error!.Code);
        var retention = CxcProcessCalculator.Collection(Collection(new CxcCollectionApplicationInput { InvoiceNumber = "B1", Amount = 10m, Discount = 8m, IsrRetention = 3m }) with { Payment = new() { Cash = 1m } }, pending);
        Assert.NotNull(retention.Error);
    }

    [Fact]
    public void CreditNoteSplitsItbisProportionallyOrAsExempt()
    {
        var invoice = Invoice("B1", 6850m, total: 6850m, itbis: 1044.92m);
        var (withItbis, _) = CxcProcessCalculator.Note(Note("B1", 6850m, affectsItbis: true), [invoice]);
        Assert.Equal(1044.92m, withItbis.Itbis);
        Assert.Equal(5805.08m, withItbis.Taxed);
        Assert.Equal(["42.01", "213.01.01", "111.03.01"], withItbis.Accounting.Select(line => line.Account));
        Assert.Equal(withItbis.Accounting.Sum(line => line.Debit), withItbis.Accounting.Sum(line => line.Credit));
        var (exempt, _) = CxcProcessCalculator.Note(Note("B1", 500m, affectsItbis: false), [invoice]);
        Assert.Equal(0m, exempt.Itbis);
        Assert.Equal(500m, exempt.Exempt);
        Assert.Equal(2, exempt.Accounting.Count);
    }

    [Fact]
    public void CreditNoteIsLimitedToOneInvoiceAndItsBalance()
    {
        var pending = new[] { Invoice("B1", 100m), Invoice("B2", 100m) };
        Assert.Equal("Cxc.ExceedsBalance", CxcProcessCalculator.Note(Note("B1", 101m), pending).Error!.Code);
        var two = Note("B1", 10m) with { Applications = [new() { InvoiceNumber = "B1", Amount = 10m }, new() { InvoiceNumber = "B2", Amount = 10m }] };
        Assert.NotNull(CxcProcessCalculator.Note(two, pending).Error);
        Assert.Null(CxcProcessCalculator.Note(Note("B1", 150m) with { Type = 1 }, pending).Error);
        Assert.Equal("34", CxcProcessCalculator.NoteNcfType("E310000000581", 2));
        Assert.Equal("33", CxcProcessCalculator.NoteNcfType("E310000000581", 1));
        Assert.Equal("04", CxcProcessCalculator.NoteNcfType("B0100000001", 2));
        Assert.Equal(string.Empty, CxcProcessCalculator.NoteNcfType("", 2));
    }

    [Fact]
    public void InvoiceRecordAppliesItbisOnlyToTaxableConcepts()
    {
        var (preview, error) = CxcProcessCalculator.InvoiceRecord(new CxcInvoiceRecordCommand
        {
            Date = Today, CustomerId = 1,
            Lines = [new() { Description = "Servicio", Quantity = 2, Price = 500m, Discount = 100m }, new() { Description = "Exento", Price = 50m, Taxable = false }]
        });
        Assert.Null(error);
        Assert.Equal(900m, preview.Taxed);
        Assert.Equal(50m, preview.Exempt);
        Assert.Equal(162m, preview.Itbis);
        Assert.Equal(1112m, preview.Total);
        Assert.Equal(100m, preview.Discount);
    }

    [Fact]
    public void ReturnedCheckProposesTheHistoricalEntry()
    {
        var (preview, error) = CxcProcessCalculator.ReturnedCheck(new CxcReturnedCheckCommand { CheckAmount = 5605m, Charge = 395m },
            new CxcBankAccountOption(1, "733", "BANCO", "111.02.01", 1));
        Assert.Null(error);
        Assert.Equal(6000m, preview.Total);
        Assert.Equal("CD", preview.AccountingType);
        Assert.Equal([("111.03.01", 6000m, 0m), ("111.02.01", 0m, 5605m), ("41.03", 0m, 395m)],
            preview.Accounting.Select(line => (line.Account, line.Debit, line.Credit)));
    }

    [Fact]
    public void FutureCheckCannotCommitMoreThanBalanceMinusPreviousFutureChecks()
    {
        var pending = new[] { Invoice("B1", 100m) with { FutureCheck = 60m } };
        var command = new CxcFutureCheckCommand { Applications = [new() { InvoiceNumber = "B1", Amount = 41m }] };
        Assert.Equal("Cxc.ExceedsBalance", CxcProcessCalculator.FutureCheck(command, pending).Error!.Code);
        Assert.Null(CxcProcessCalculator.FutureCheck(command with { Applications = [new() { InvoiceNumber = "B1", Amount = 40m }] }, pending).Error);
    }

    [Fact]
    public void AdvanceApplicationRespectsAdvanceAndInvoiceBalances()
    {
        var pending = new[] { Invoice("B1", 30m) };
        var advances = new[] { new CxcOpenAdvance("J1", new(2026, 1, 1), "", "", 1, 50m, 25m) };
        var ok = CxcProcessCalculator.AdvanceApplication(new() { Lines = [new() { AdvanceNumber = "J1", InvoiceNumber = "B1", Amount = 25m }] }, pending, advances);
        Assert.Null(ok.Error);
        Assert.Equal(25m, ok.Total);
        Assert.Equal(0m, ok.RemainingAdvance);
        var over = CxcProcessCalculator.AdvanceApplication(new() { Lines = [new() { AdvanceNumber = "J1", InvoiceNumber = "B1", Amount = 26m }] }, pending, advances);
        Assert.Equal("Cxc.ExceedsBalance", over.Error!.Code);
    }

    [Fact]
    public void AccountingMustBalanceAgainstTheDocumentTotal()
    {
        Assert.Null(CxcProcessCalculator.ValidateAccounting([], 10m));
        Assert.Null(CxcProcessCalculator.ValidateAccounting([new("A", 10m, 0, 1), new("B", 0, 10m, 2)], 10m));
        Assert.NotNull(CxcProcessCalculator.ValidateAccounting([new("A", 10m, 0, 1), new("B", 0, 9m, 2)], 10m));
        Assert.NotNull(CxcProcessCalculator.ValidateAccounting([new("A", 5m, 0, 1), new("B", 0, 5m, 2)], 10m));
        Assert.NotNull(CxcProcessCalculator.ValidateAccounting([new("A", 10m, 10m, 1)], 10m));
    }

    [Fact]
    public void CollectionXmlCarriesNetAndBalanceAfterPayment()
    {
        var command = Collection(new CxcCollectionApplicationInput { InvoiceNumber = "B1", Amount = 450m, IsrRetention = 7.63m, ItbisRetention = 68.64m })
            with { Payment = new() { Cash = 373.73m } };
        var pending = new[] { Invoice("B1", 1000m) };
        var (preview, _) = CxcProcessCalculator.Collection(command, pending);
        var xml = CxcProcessXml.Collection(new(CxcDocumentKinds.Collections, Customer(), 5, 7, 1, command, preview, pending, null, "", []));
        Assert.Equal("373.73", xml.Element("Totcob")!.Value);
        Assert.Equal("Efectivo", xml.Element("Notpag")!.Value);
        Assert.Equal("0", xml.Element("Numche")!.Value);
        var detail = xml.Element("Detalle")!;
        Assert.Equal("373.73", detail.Element("Monnet")!.Value);
        Assert.Equal("550.00", detail.Element("Balreg")!.Value);
        Assert.Equal("450.00", detail.Element("Moncob")!.Value);
    }

    [Fact]
    public void AccountingXmlOmitsTheEntryWhenThereAreNoLines()
    {
        var empty = CxcProcessXml.Accounting("NC", [], 7);
        Assert.Equal(string.Empty, empty.Element("Codtip")!.Value);
        var full = CxcProcessXml.Accounting("NC", [new("42.01", 10m, 0, 1), new("111.03.01", 0, 10m, 2)], 7);
        Assert.Equal("NC", full.Element("Codtip")!.Value);
        Assert.Equal("0", full.Element("Retorno")!.Value);
        Assert.Equal(2, full.Elements("Detalle").Count());
    }

    [Fact]
    public async Task ServiceRecalculatesTotalsAndRejectsInactiveAccounts()
    {
        var store = new Store();
        var service = new CxcProcessService(store, new Context("7", "1"));
        var created = await service.CreateAsync(CxcDocumentKinds.Collections,
            Collection(new CxcCollectionApplicationInput { InvoiceNumber = "B1", Amount = 60m }) with { Payment = new() { Cash = 60m } });
        Assert.True(created.IsSuccess);
        Assert.Equal(60m, store.LastCreated!.Totals.Total);
        Assert.Equal(7, store.LastCreated.UserId);
        Assert.Equal(1, store.LastCreated.SellerId);

        store.ActiveAccounts = false;
        var note = await service.CreateAsync(CxcDocumentKinds.Notes, Note("B1", 10m));
        Assert.Equal("Cxc.AccountingAccountInvalid", note.Error.Code);

        var noContext = await new CxcProcessService(store, new Context("0", "1")).CreateAsync(CxcDocumentKinds.Collections,
            Collection(new CxcCollectionApplicationInput { InvoiceNumber = "B1", Amount = 60m }) with { Payment = new() { Cash = 60m } });
        Assert.Equal("Cxc.InvalidContext", noContext.Error.Code);
        var wrongKind = await service.CreateAsync(CxcDocumentKinds.Notes, Collection());
        Assert.Equal("Cxc.InvalidDocument", wrongKind.Error.Code);
    }

    [Fact]
    public async Task ReturnedCheckRejectsNonNumericCheckNumberBeforeCallingTheProcedure()
    {
        // QA real 2026-11-05: el SP copia Refreg a BandbfRegistros.numche (numeric) y falla con texto.
        var store = new Store();
        var service = new CxcProcessService(store, new Context("7", "1"));
        var result = await service.CreateAsync(CxcDocumentKinds.ReturnedChecks, new CxcReturnedCheckCommand
        {
            Date = new DateOnly(2026, 11, 5), CustomerId = 1, AccountId = 1, BankId = 1,
            CheckNumber = "QA1105", CheckAmount = 20m, Concept = "Cheque devuelto"
        });
        Assert.Equal("Cxc.InvalidDocument", result.Error.Code);
        Assert.Null(store.LastCreated);
    }

    [Fact]
    public async Task CancellationRequiresReasonAndDate()
    {
        var store = new Store();
        var service = new CxcProcessService(store, new Context("7", "1"));
        Assert.False((await service.CancelAsync(CxcDocumentKinds.Collections, "D1", new() { Date = Today })).IsSuccess);
        Assert.False((await service.CancelAsync("otro", "D1", new() { Date = Today, Reason = "x" })).IsSuccess);
        var ok = await service.CancelAsync(CxcDocumentKinds.Collections, "d1", new() { Date = Today, Reason = "Error de digitación" });
        Assert.True(ok.IsSuccess);
        Assert.Equal("D1", store.LastCancellation!.Number);
        Assert.Equal(0, store.Calls - 1);
    }

    [Theory]
    [InlineData("collections", 46)]
    [InlineData("notes", 47)]
    [InlineData("other-income", 48)]
    [InlineData("returned-checks", 49)]
    [InlineData("future-checks", 104)]
    [InlineData("advances", 106)]
    [InlineData("invoice-records", 45)]
    public async Task CreatingRequiresTheProcessCodeWithCreateCapability(string kind, int code)
    {
        var store = new Store(); using var factory = Factory(store); using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync($"/api/cxc/processes/{kind}", new { })).StatusCode);
        factory.Repository.Permissions = [new AccessGrant(code, "CxC", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client); await CancellationApiTestFactory.AddCsrfAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/cxc/processes/{kind}", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/cxc/processes/{kind}/X1/cancel", new { })).StatusCode);
        Assert.Equal(0, store.Calls);
        Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData("invoice-records", 59)]
    [InlineData("collections", 60)]
    [InlineData("notes", 61)]
    [InlineData("other-income", 62)]
    [InlineData("returned-checks", 63)]
    [InlineData("future-checks", 109)]
    [InlineData("advances", 110)]
    [InlineData("collections", 46)]
    public async Task DetailAcceptsTheConsultOrProcessCode(string kind, int code)
    {
        var store = new Store(); using var factory = Factory(store); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(code, "CxC", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client); await CancellationApiTestFactory.AddCsrfAsync(client);
        var response = await client.GetAsync($"/api/cxc/processes/{kind}/X1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await response.Content.ReadFromJsonAsync<CxcDocumentDetail>();
        Assert.Equal("X1", detail!.Number);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/cxc/processes/{kind}", new { })).StatusCode);
        Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Fact]
    public async Task ACollectionIsCreatedWithServerTotalsAndOverpaymentIsAConflict()
    {
        var store = new Store(); using var factory = Factory(store); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(46, "CxC", true, true, false, true, true)];
        await CancellationApiTestFactory.LoginAsync(client); await CancellationApiTestFactory.AddCsrfAsync(client);
        var body = new { date = "2026-11-05", customerId = 1, payment = new { cash = 60 }, applications = new[] { new { invoiceNumber = "B1", amount = 60 } } };
        var created = await client.PostAsJsonAsync("/api/cxc/processes/collections", body);
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var over = await client.PostAsJsonAsync("/api/cxc/processes/collections",
            new { date = "2026-11-05", customerId = 1, payment = new { cash = 101 }, applications = new[] { new { invoiceNumber = "B1", amount = 101 } } });
        Assert.Equal(HttpStatusCode.Conflict, over.StatusCode);
        var cancel = await client.PostAsJsonAsync("/api/cxc/processes/collections/D1/cancel", new { date = "2026-11-05", reason = "Prueba" });
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData("invoice-records?from=2026-10-01&to=2026-10-30", 59)]
    [InlineData("collections?from=2026-10-01&to=2026-10-30", 60)]
    [InlineData("notes?from=2026-10-01&to=2026-10-30", 61)]
    [InlineData("other-income?from=2026-10-01&to=2026-10-30", 62)]
    [InlineData("catalogs", 61)]
    [InlineData("customers?search=equi", 46)]
    public async Task ConsultListsReuseTheReportEndpoints(string path, int code)
    {
        using var factory = new CancellationApiTestFactory(services =>
        {
            services.RemoveAll<ICxcReportQueries>(); services.AddSingleton<ICxcReportQueries>(new EmptyReports());
        });
        using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(code, "CxC", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client); await CancellationApiTestFactory.AddCsrfAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/cxc/reports/" + path)).StatusCode);
    }

    private static CancellationApiTestFactory Factory(Store store) => new(services =>
    {
        services.RemoveAll<ICxcProcessStore>(); services.AddSingleton<ICxcProcessStore>(store);
        services.RemoveAll<IOperationalContextAccessor>(); services.AddSingleton<IOperationalContextAccessor>(new Context("7", "1"));
    });

    private static CxcCollectionCommand Collection(params CxcCollectionApplicationInput[] lines) =>
        new() { Date = Today, CustomerId = 1, Applications = lines };

    private static CxcNoteCommand Note(string invoice, decimal amount, bool affectsItbis = true) =>
        new() { Date = Today, CustomerId = 1, Concept = "Corrección", AffectsItbis = affectsItbis, Applications = [new() { InvoiceNumber = invoice, Amount = amount }] };

    private static CxcPendingInvoice Invoice(string number, decimal balance, decimal? total = null, decimal itbis = 0m) =>
        new(number, new(2026, 10, 1), null, "", "E310000000001", 2, 1, 5, total ?? balance, itbis, 0m, balance, 0m);

    private static CxcCustomerSnapshot Customer() => new(1, "Cliente 1", "101", "Calle", "809", 1, 1, 30, 0);

    private sealed class Context(string user, string branch) : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new(user, branch, "TEST", "1", true));
    }

    private sealed class Store : ICxcProcessStore
    {
        public int Calls { get; private set; }
        public bool ActiveAccounts { get; set; } = true;
        public CxcPreparedDocument? LastCreated { get; private set; }
        public CxcCancellation? LastCancellation { get; private set; }

        public Task<Result<CxcProcessCatalogs>> GetCatalogsAsync(CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<CxcProcessCatalogs>.Success(new([], [], [], [], [], []))); }
        public Task<CxcCustomerSnapshot?> GetCustomerAsync(int customerId, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(customerId == 1 ? Customer() : null); }
        public Task<IReadOnlyList<CxcPendingInvoice>> GetPendingInvoicesAsync(int customerId, int? currency, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult<IReadOnlyList<CxcPendingInvoice>>([Invoice("B1", 100m, itbis: 15.25m)]); }
        public Task<IReadOnlyList<CxcOpenAdvance>> GetOpenAdvancesAsync(int customerId, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult<IReadOnlyList<CxcOpenAdvance>>([]); }
        public Task<CxcBankAccountOption?> GetBankAccountAsync(int accountId, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult<CxcBankAccountOption?>(new(1, "1", "B", "111.02.01", 1)); }
        public Task<bool> BankExistsAsync(int bankId, CancellationToken cancellationToken = default) { Calls++; return Task.FromResult(true); }
        public Task<bool> AccountsAreActiveAsync(IReadOnlyCollection<string> accounts, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(ActiveAccounts); }
        public Task<decimal> GetRncThresholdAsync(CancellationToken cancellationToken = default) { Calls++; return Task.FromResult(250000m); }
        public Task<Result<CxcProcessResult>> CreateAsync(CxcPreparedDocument document, CancellationToken cancellationToken = default)
        { Calls++; LastCreated = document; return Task.FromResult(Result<CxcProcessResult>.Success(new(document.Kind, "D1", "", document.Totals.Total))); }
        public Task<Result<CxcProcessResult>> ApplyAdvancesAsync(CxcPreparedDocument document, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<CxcProcessResult>.Success(new(document.Kind, "T1", "", document.Totals.Total))); }
        public Task<Result<CxcProcessResult>> CancelAsync(CxcCancellation cancellation, CancellationToken cancellationToken = default)
        { Calls++; LastCancellation = cancellation; return Task.FromResult(Result<CxcProcessResult>.Success(new(cancellation.Kind, cancellation.Number, "", 0))); }
        public Task<CxcDocumentDetail?> GetDocumentAsync(string kind, string number, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult<CxcDocumentDetail?>(new CxcDocumentDetail { Kind = kind, Number = number }); }
    }

    private sealed class EmptyReports : ICxcReportQueries
    {
        public Task<Result<CxcCatalogos>> GetCatalogsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<CxcCatalogos>.Success(new([], [], [], [], [], [new(1, "RD$")], [], [], [], [])));
        public Task<Result<IReadOnlyList<CxcClienteOpcion>>> SearchCustomersAsync(string? search, CancellationToken cancellationToken = default) => Ok<CxcClienteOpcion>();
        public Task<Result<CxcClienteOpcion>> GetCustomerAsync(int customerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<CxcClienteOpcion>.Success(new(customerId, "C", "", 0)));
        public Task<Result<IReadOnlyList<CxcBalanceRow>>> GetBalanceAsync(CxcBalanceFilter filter, CancellationToken cancellationToken = default) => Ok<CxcBalanceRow>();
        public Task<Result<IReadOnlyList<CxcMovementRow>>> GetMovementsAsync(CxcMovementsFilter filter, CancellationToken cancellationToken = default) => Ok<CxcMovementRow>();
        public Task<Result<IReadOnlyList<CxcInvoiceRecordRow>>> GetInvoiceRecordsAsync(CxcInvoiceRecordsFilter filter, int limit, CancellationToken cancellationToken = default) => Ok<CxcInvoiceRecordRow>();
        public Task<Result<IReadOnlyList<CxcCollectionRow>>> GetCollectionsAsync(CxcCollectionsFilter filter, int limit, CancellationToken cancellationToken = default) => Ok<CxcCollectionRow>();
        public Task<Result<IReadOnlyList<CxcNoteRow>>> GetNotesAsync(CxcNotesFilter filter, int limit, CancellationToken cancellationToken = default) => Ok<CxcNoteRow>();
        public Task<Result<IReadOnlyList<CxcOtherIncomeRow>>> GetOtherIncomeAsync(CxcOtherIncomeFilter filter, int limit, CancellationToken cancellationToken = default) => Ok<CxcOtherIncomeRow>();
        public Task<Result<IReadOnlyList<CxcReturnedCheckRow>>> GetReturnedChecksAsync(CxcReturnedChecksFilter filter, int limit, CancellationToken cancellationToken = default) => Ok<CxcReturnedCheckRow>();
        public Task<Result<IReadOnlyList<CxcAdvanceRow>>> GetAdvancesAsync(CxcAdvancesFilter filter, int limit, CancellationToken cancellationToken = default) => Ok<CxcAdvanceRow>();
        public Task<Result<IReadOnlyList<CxcAdvanceApplicationRow>>> GetAdvanceApplicationsAsync(IReadOnlyList<string> advances, CancellationToken cancellationToken = default) => Ok<CxcAdvanceApplicationRow>();
        public Task<Result<IReadOnlyList<CxcDepositRow>>> GetDepositsAsync(CxcDepositsFilter filter, int limit, CancellationToken cancellationToken = default) => Ok<CxcDepositRow>();
        public Task<Result<IReadOnlyList<CxcFutureCheckRow>>> GetFutureChecksAsync(CxcFutureChecksFilter filter, int limit, CancellationToken cancellationToken = default) => Ok<CxcFutureCheckRow>();
        public Task<Result<IReadOnlyList<CxcCustomerDirectoryRow>>> GetCustomerDirectoryAsync(CxcCustomerDirectoryFilter filter, int limit, CancellationToken cancellationToken = default) => Ok<CxcCustomerDirectoryRow>();
        public Task<Result<IReadOnlyList<CxcPaymentAgreementRow>>> GetPaymentAgreementsAsync(CxcPaymentAgreementsFilter filter, int limit, CancellationToken cancellationToken = default) => Ok<CxcPaymentAgreementRow>();
        private static Task<Result<IReadOnlyList<T>>> Ok<T>() => Task.FromResult(Result<IReadOnlyList<T>>.Success([]));
    }
}
