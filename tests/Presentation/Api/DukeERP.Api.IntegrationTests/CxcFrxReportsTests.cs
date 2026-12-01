using System.Net;
using DukeERP.Application.Modules.Cxc;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>Formatos FRX de cuentas por cobrar de la tercera ola, con dobles: nunca abren SQL.</summary>
public sealed class CxcFrxReportsTests
{
    private static readonly DateOnly AsOf = new(2026, 7, 31);

    [Fact]
    public async Task CollectionDetailsComputeDaysFromTheInvoiceAndTotalOnlyActiveCollections()
    {
        var frx = new FrxReader();
        frx.Details.Add(Detail("D1", new(2026, 7, 10), "B1", new(2026, 6, 10), 100m, 0));
        frx.Details.Add(Detail("D1", new(2026, 7, 10), "B2", new(2026, 7, 1), 50m, 0));
        frx.Details.Add(Detail("D2", new(2026, 7, 20), "B3", new(2026, 1, 1), 70m, 1));
        var report = (await Service(frx).GetCollectionDetailsAsync(new CxcCollectionDetailsFilter { From = new(2026, 7, 1), To = AsOf, Status = "all" })).Value!;
        Assert.Equal([30, 9, 200], report.Lines.Select(line => line.Days));
        Assert.Equal("2026-07", report.Lines[0].Period);
        Assert.Equal(2, report.Collections); Assert.Equal(1, report.ActiveCollections);
        Assert.Equal(150m, report.Amount); Assert.True(report.Lines[2].Cancelled);
        Assert.Equal(CxcReportService.MaximumRows + 1, frx.LastLimit);
    }

    [Fact]
    public async Task CustomerHistoryNamesNoteTypesAndRejectsUnknownCustomers()
    {
        var frx = new FrxReader();
        frx.History.Add(new("C1", new(2026, 7, 1), "", "B04", 2, "B1", "DEVOLUCION", "", 85m, 0m, 15m, 100m, 0));
        frx.History.Add(new("C2", new(2026, 7, 2), "", "B04", 1, "B1", "CARGO", "", 10m, 0m, 0m, 10m, 1));
        var service = Service(frx);
        var report = (await service.GetCustomerHistoryAsync(new CxcCustomerHistoryFilter { CustomerId = 1, To = AsOf, Section = "notes" })).Value!;
        Assert.Equal(["Crédito", "Débito"], report.Lines.Select(line => line.Type));
        Assert.Equal(1, report.ActiveCount); Assert.Equal(100m, report.Total); Assert.Equal("Cliente 1", report.Customer.Name);
        Assert.Equal("Cxc.CustomerNotFound", (await service.GetCustomerHistoryAsync(new CxcCustomerHistoryFilter { CustomerId = 9, To = AsOf })).Error.Code);
    }

    [Fact]
    public async Task BalanceMovementsAskOnlyForThePendingDocumentsAndKeepTheProcedureSigns()
    {
        var frx = new FrxReader();
        var balance = new BalanceReader();
        balance.Balance.Add(BalanceRow("B1", 1, 60m, 100m));
        frx.Movements.Add(new("B1", "D1", new(2026, 7, 2), 2, -50m));
        frx.Movements.Add(new("B1", "C1", new(2026, 7, 3), 3, 10m));
        var report = (await Service(frx, balance).GetBalanceMovementsAsync(new CxcBalanceFilter { AsOf = AsOf })).Value!;
        Assert.Equal(["B1"], frx.LastInvoices);
        Assert.Equal(["Cobro", "Nota de débito"], report.Movements.Select(movement => movement.Type));
        Assert.Equal(60m, report.Balance.Customers.Single().Documents.Single().Total + report.Movements.Sum(movement => movement.Amount));
    }

    [Fact]
    public async Task EmptyBalancesDoNotQueryMovementsOrProfiles()
    {
        var frx = new FrxReader();
        var service = Service(frx);
        Assert.Empty((await service.GetBalanceMovementsAsync(new CxcBalanceFilter { AsOf = AsOf })).Value!.Movements);
        Assert.Empty((await service.GetBalanceProfilesAsync(new CxcBalanceFilter { AsOf = AsOf })).Value!.Profiles);
        Assert.Equal(0, frx.Calls);
    }

    [Fact]
    public async Task SummaryReconcilesOpeningFlowsAndClosingBalances()
    {
        var frx = new FrxReader { Flows = new(10m, 1000m, 50m, 0m, 5m, 900m, 15m, 0m) };
        var balance = new BalanceReader();
        balance.ByDate[new(2026, 6, 30)] = [BalanceRow("B0", 1, 200m, 200m)];
        balance.ByDate[AsOf] = [BalanceRow("B1", 1, 350m, 400m)];
        var report = (await Service(frx, balance).GetSummaryAsync(new CxcSummaryFilter { From = new(2026, 7, 1), To = AsOf })).Value!;
        Assert.Equal(200m, report.Opening); Assert.Equal(350m, report.Closing);
        Assert.Equal(0m, report.Difference);
        Assert.Equal("Balance anterior al 30/06/2026", report.Lines[0].Description);
        Assert.DoesNotContain(report.Lines, line => line.Description.Contains("otros registros", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InvalidFrxFiltersNeverReachTheDatabase()
    {
        var frx = new FrxReader(); var service = Service(frx);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetCollectionDetailsAsync(new CxcCollectionDetailsFilter { From = new(2025, 1, 1), To = AsOf })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetCollectionDetailsAsync(new CxcCollectionDetailsFilter { From = new(2026, 7, 1), To = AsOf, OrderBy = "x" })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetCustomerHistoryAsync(new CxcCustomerHistoryFilter { CustomerId = 1, To = AsOf, Section = "x" })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetCustomerHistoryAsync(new CxcCustomerHistoryFilter { To = AsOf })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetSummaryAsync(new CxcSummaryFilter { From = new(2025, 1, 1), To = AsOf })).Error.Code);
        Assert.Equal(0, frx.Calls);
    }

    [Theory]
    [InlineData("company", 53)]
    [InlineData("collection-details?from=2026-07-01&to=2026-07-31", 53)]
    [InlineData("collection-details?from=2026-07-01&to=2026-07-31", 60)]
    [InlineData("customer-history?customerId=1&to=2026-07-31", 118)]
    [InlineData("customer-history?customerId=1&to=2026-07-31&section=orders", 55)]
    [InlineData("balance-movements?asOf=2026-07-31", 56)]
    [InlineData("balance-profiles?asOf=2026-07-31", 52)]
    [InlineData("customer-cards", 50)]
    [InlineData("summary?from=2026-07-01&to=2026-07-31", 56)]
    public async Task FrxReportsRequireTheirLegacyPermissionAndNeverOpenSql(string path, int code)
    {
        var frx = new FrxReader(); using var factory = Factory(frx); using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/cxc/reports/" + path)).StatusCode);
        factory.Repository.Permissions = [new AccessGrant(12345, "Otro", true, true, true, true, true)];
        await CancellationApiTestFactory.LoginAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/cxc/reports/" + path)).StatusCode);
        factory.Repository.Permissions = [new AccessGrant(code, "CxC", true, false, false, false, false)];
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/cxc/reports/" + path)).StatusCode);
        Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData("collection-details?from=2026-07-01&to=2026-07-31", 56)]
    [InlineData("customer-history?customerId=1&to=2026-07-31", 50)]
    [InlineData("customer-cards", 56)]
    [InlineData("summary?from=2026-07-01&to=2026-07-31", 53)]
    public async Task AnotherReportPermissionDoesNotOpenAFrxReport(string path, int code)
    {
        var frx = new FrxReader(); using var factory = Factory(frx); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(code, "CxC", true, true, true, true, true)];
        await CancellationApiTestFactory.LoginAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/cxc/reports/" + path)).StatusCode);
        Assert.Equal(0, frx.Calls);
    }

    private static CxcFrxReportService Service(FrxReader frx, BalanceReader? balance = null)
    {
        var reader = balance ?? new BalanceReader();
        return new(frx, new CxcReportService(reader, TimeProvider.System), reader, TimeProvider.System);
    }

    private static CancellationApiTestFactory Factory(FrxReader frx) => new(services =>
    {
        services.RemoveAll<ICxcFrxQueries>(); services.AddSingleton<ICxcFrxQueries>(frx);
        services.RemoveAll<ICxcReportQueries>(); services.AddSingleton<ICxcReportQueries>(new BalanceReader());
    });

    private static CxcCollectionDetailRow Detail(string collection, DateTime date, string invoice, DateTime invoiceDate,
        decimal amount, int status) => new(collection, date, "", 1, "A", "", 5, "V", invoice, "", invoiceDate, amount, 0m, 0m, 0m,
        0m, amount, 0m, amount, status, "RD$");

    private static CxcBalanceRow BalanceRow(string document, int customer, decimal balance, decimal total) => new(document,
        new(2026, 6, 1), null, "", "", 2, 30, balance, total, 0m, customer, $"Cliente {customer}", "", "", "", "", 0, "", null, 0m,
        "", "", "RD$");

    private static CxcCustomerProfile Profile(int customer) => new(customer, $"Cliente {customer}", "", "", "", "", "", "", "", "",
        0m, 0, 0, "", 0, 0, "", 0, "", 0, "", 0, "", 0m, null, "");

    private sealed class FrxReader : ICxcFrxQueries
    {
        public List<CxcCollectionDetailRow> Details { get; } = [];
        public List<CxcCustomerHistoryRow> History { get; } = [];
        public List<CxcDocumentMovement> Movements { get; } = [];
        public CxcSummaryFlows Flows { get; init; } = new(0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m);
        public IReadOnlyList<string>? LastInvoices { get; private set; }
        public int Calls { get; private set; }
        public int LastLimit { get; private set; }

        public Task<Result<CxcEmpresa>> GetCompanyAsync(CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<CxcEmpresa>.Success(new("EMPRESA", "", "", ""))); }

        public Task<Result<IReadOnlyList<CxcCustomerProfile>>> GetCustomerProfilesAsync(IReadOnlyList<int> customerIds, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(Result<IReadOnlyList<CxcCustomerProfile>>.Success(customerIds.Where(id => id == 1).Select(Profile).ToArray()));
        }

        public Task<Result<IReadOnlyList<CxcCollectionDetailRow>>> GetCollectionDetailsAsync(CxcCollectionDetailsFilter filter, int limit, CancellationToken cancellationToken = default)
        { Calls++; LastLimit = limit; return Task.FromResult(Result<IReadOnlyList<CxcCollectionDetailRow>>.Success(Details.Take(limit).ToArray())); }

        public Task<Result<IReadOnlyList<CxcCustomerHistoryRow>>> GetCustomerHistoryAsync(CxcCustomerHistoryFilter filter, int limit, CancellationToken cancellationToken = default)
        { Calls++; LastLimit = limit; return Task.FromResult(Result<IReadOnlyList<CxcCustomerHistoryRow>>.Success(History.Take(limit).ToArray())); }

        public Task<Result<IReadOnlyList<CxcDocumentMovement>>> GetDocumentMovementsAsync(IReadOnlyList<string> invoices, DateOnly asOf, int currency, CancellationToken cancellationToken = default)
        { Calls++; LastInvoices = invoices; return Task.FromResult(Result<IReadOnlyList<CxcDocumentMovement>>.Success(Movements.ToArray())); }

        public Task<Result<CxcSummaryFlows>> GetSummaryFlowsAsync(CxcSummaryFilter filter, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<CxcSummaryFlows>.Success(Flows)); }
    }

    private sealed class BalanceReader : ICxcReportQueries
    {
        public List<CxcBalanceRow> Balance { get; } = [];
        public Dictionary<DateOnly, CxcBalanceRow[]> ByDate { get; } = [];

        public Task<Result<CxcCatalogos>> GetCatalogsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<CxcCatalogos>.Success(new([], [], [], [], [], [new(1, "RD$")], [], [], [], [])));
        public Task<Result<IReadOnlyList<CxcClienteOpcion>>> SearchCustomersAsync(string? search, CancellationToken cancellationToken = default) => Ok<CxcClienteOpcion>();
        public Task<Result<CxcClienteOpcion>> GetCustomerAsync(int customerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<CxcClienteOpcion>.Failure(Error.NotFound("Cxc.CustomerNotFound", "Sintético")));
        public Task<Result<IReadOnlyList<CxcBalanceRow>>> GetBalanceAsync(CxcBalanceFilter filter, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<IReadOnlyList<CxcBalanceRow>>.Success(ByDate.TryGetValue(filter.AsOf, out var rows) ? rows : Balance.ToArray()));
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
