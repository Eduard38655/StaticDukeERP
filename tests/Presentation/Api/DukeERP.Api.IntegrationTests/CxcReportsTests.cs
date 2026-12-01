using System.Net;
using System.Net.Http.Json;
using DukeERP.Application.Modules.Cxc;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class CxcReportsTests
{
    private static readonly DateOnly AsOf = new(2026, 10, 30);

    [Fact]
    public async Task AgingUsesTheLegacyBucketBoundaries()
    {
        var reader = new Reader();
        foreach (var days in new[] { -2, 30, 31, 45, 46, 60, 61, 90, 91, 120, 121 })
            reader.Balance.Add(Row($"B{days}", 1, days: days, balance: 1m));
        var result = await Service(reader).GetBalanceAsync(new CxcBalanceFilter { AsOf = AsOf });
        Assert.True(result.IsSuccess);
        Assert.Equal(new CxcAging(2m, 2m, 2m, 2m, 2m, 1m), result.Value!.Aging);
        Assert.Equal(11m, result.Value.Balance);
        Assert.Equal(result.Value.Aging, result.Value.Customers.Single().Aging);
    }

    [Fact]
    public async Task BalanceAppliesTheFiltersThatTheProcedureDeclaresButIgnores()
    {
        var reader = new Reader();
        reader.Balance.Add(Row("V1", 1, recordType: 2, balance: 10m, due: new(2026, 10, 1)));
        reader.Balance.Add(Row("C1", 1, recordType: 5, balance: 20m, due: new(2026, 12, 1)));
        reader.Balance.Add(Row("V2", 2, recordType: 2, balance: 30m, uncollectible: 1, due: new(2026, 9, 1)));
        var service = Service(reader);

        var sales = await service.GetBalanceAsync(new CxcBalanceFilter { AsOf = AsOf, IncludeReturnedChecks = false });
        Assert.Equal(["V1", "V2"], sales.Value!.Customers.SelectMany(customer => customer.Documents).Select(document => document.Document));

        var collectible = await service.GetBalanceAsync(new CxcBalanceFilter { AsOf = AsOf, Uncollectible = "no" });
        Assert.Equal([1], collectible.Value!.Customers.Select(customer => customer.CustomerId));

        var overdue = await service.GetBalanceAsync(new CxcBalanceFilter { AsOf = AsOf, Maturity = "overdue" });
        Assert.Equal(40m, overdue.Value!.Balance);
        var all = await service.GetBalanceAsync(new CxcBalanceFilter { AsOf = AsOf });
        Assert.Equal(40m, all.Value!.Overdue); Assert.Equal(20m, all.Value.NotOverdue);

        var dueWindow = await service.GetBalanceAsync(new CxcBalanceFilter { AsOf = AsOf, DueFrom = new(2026, 9, 15), DueTo = new(2026, 11, 1) });
        Assert.Equal(["V1"], dueWindow.Value!.Customers.SelectMany(customer => customer.Documents).Select(document => document.Document));
    }

    [Theory]
    [InlineData("nonzero", new[] { 1, 2 })]
    [InlineData("positive", new[] { 1 })]
    [InlineData("negative", new[] { 2 })]
    [InlineData("zero", new[] { 3 })]
    [InlineData("all", new[] { 1, 2, 3 })]
    public async Task BalanceConditionIsEvaluatedOnTheCustomerTotal(string condition, int[] expected)
    {
        var reader = new Reader();
        reader.Balance.Add(Row("A", 1, balance: 5m));
        reader.Balance.Add(Row("B", 2, balance: -5m));
        reader.Balance.Add(Row("C1", 3, balance: 7m));
        reader.Balance.Add(Row("C2", 3, balance: -7m));
        var result = await Service(reader).GetBalanceAsync(new CxcBalanceFilter { AsOf = AsOf, Balance = condition, OrderBy = "code" });
        Assert.Equal(expected, result.Value!.Customers.Select(customer => customer.CustomerId));
    }

    [Fact]
    public async Task MovementsSplitOpeningBalanceAndAccumulateInDateOrder()
    {
        var reader = new Reader();
        reader.Movements.Add(new("B1", new(2025, 12, 1), 1, 2, "", 100m, 0m, 0m, 0m, 0m, 0m, 0m, 0m));
        reader.Movements.Add(new("D1", new(2026, 1, 5), 2, null, "", 0m, 60m, 0m, 0m, 10m, 0m, 50m, 0m));
        reader.Movements.Add(new("B2", new(2026, 1, 5), 1, 2, "", 40m, 0m, 40m, 0m, 0m, 0m, 0m, 0m));
        reader.Movements.Add(new("C1", new(2026, 2, 1), 4, null, "", 0m, 5m, 0m, 0m, 0m, 0m, 0m, 0m));
        var result = await Service(reader).GetMovementsAsync(new CxcMovementsFilter { CustomerId = 1, From = new(2026, 1, 1), To = AsOf });
        var report = result.Value!;
        Assert.Equal(100m, report.OpeningBalance);
        Assert.Equal(["B2", "D1", "C1"], report.Lines.Select(line => line.Document));
        Assert.Equal([140m, 80m, 75m], report.Lines.Select(line => line.Running));
        Assert.Equal("Efectivo / Tarjeta", report.Lines[1].PaymentMethod);
        Assert.Equal("Nota de crédito", report.Lines[2].TypeDescription);
        Assert.Equal(75m, report.ClosingBalance); Assert.Equal(40m, report.TotalDebits); Assert.Equal(65m, report.TotalCredits);
    }

    [Fact]
    public async Task ListingsShowCancelledDocumentsButExcludeThemFromTotals()
    {
        var reader = new Reader();
        reader.Records.Add(new("B1", new(2026, 10, 1), "", "E31", 1, "A", 2, 10m, 80m, 10m, 100m, 0m, 0, "", "RD$"));
        reader.Records.Add(new("B2", new(2026, 10, 2), "", "E31", 1, "A", 2, 0m, 900m, 100m, 1000m, 0m, 1, "", "RD$"));
        reader.Collections.Add(new("D1", new(2026, 10, 1), "", 1, "A", 5, "V", "RD$", 50m, 0m, 1m, 2m, 50m, 50m, 0m, 0m, 0m, 0, 0));
        reader.Collections.Add(new("D2", new(2026, 10, 2), "", 1, "A", 5, "V", "RD$", 70m, 0m, 0m, 0m, 70m, 0m, 70m, 0m, 0m, 1, 1));
        var service = Service(reader);
        var records = (await service.GetInvoiceRecordsAsync(new CxcInvoiceRecordsFilter { From = new(2026, 10, 1), To = AsOf, Status = "all" })).Value!;
        Assert.Equal(2, records.Lines.Count); Assert.Equal(1, records.ActiveCount);
        Assert.Equal(100m, records.Total); Assert.Equal(10m, records.Itbis); Assert.Equal(80m, records.Taxed);
        var collections = (await service.GetCollectionsAsync(new CxcCollectionsFilter { From = new(2026, 10, 1), To = AsOf })).Value!;
        Assert.Equal(2, collections.Lines.Count); Assert.Equal(50m, collections.Net); Assert.Equal(50m, collections.Cash); Assert.Equal(0m, collections.Check);
        Assert.True(collections.Lines[1].Cancelled); Assert.True(collections.Lines[1].ReturnedCheck);
    }

    [Fact]
    public async Task ListingsRejectResultsAboveTheLimitInsteadOfTruncating()
    {
        var reader = new Reader();
        for (var index = 0; index <= CxcReportService.MaximumRows; index++)
            reader.Records.Add(new($"B{index}", new(2026, 10, 1), "", "", 1, "A", 2, 0m, 0m, 0m, 1m, 0m, 0, "", "RD$"));
        var result = await Service(reader).GetInvoiceRecordsAsync(new CxcInvoiceRecordsFilter { From = new(2026, 10, 1), To = AsOf });
        Assert.Equal("Cxc.ReportTooLarge", result.Error.Code);
        Assert.Equal(CxcReportService.MaximumRows + 1, reader.LastLimit);
    }

    [Fact]
    public async Task InvalidFiltersNeverReachTheDatabase()
    {
        var reader = new Reader(); var service = Service(reader);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetInvoiceRecordsAsync(new CxcInvoiceRecordsFilter { From = new(2025, 1, 1), To = AsOf })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetBalanceAsync(new CxcBalanceFilter { AsOf = AsOf, IncludeCxcRecords = false, IncludeSales = false, IncludeReturnedChecks = false })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetStatementAsync(new CxcStatementFilter())).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetCollectionsAsync(new CxcCollectionsFilter { From = AsOf, To = new(2026, 1, 1) })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetNotesAsync(new CxcNotesFilter { From = new(2026, 10, 1), To = AsOf, NoteType = "other" })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetOtherIncomeAsync(new CxcOtherIncomeFilter { From = new(2026, 10, 1), To = AsOf, Name = new string('x', 61) })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetReturnedChecksAsync(new CxcReturnedChecksFilter { From = AsOf, To = new(2026, 1, 1) })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetAdvancesAsync(new CxcAdvancesFilter { From = new(2026, 10, 1), To = AsOf, CustomerId = 0 })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetDepositsAsync(new CxcDepositsFilter { From = new(2026, 10, 1), To = AsOf, OrderBy = "customer" })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetFutureChecksAsync(new CxcFutureChecksFilter { From = new(2026, 10, 1), To = AsOf, State = "other" })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetCustomerDirectoryAsync(new CxcCustomerDirectoryFilter { CodeFrom = 20, CodeTo = 10 })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetCustomerDirectoryAsync(new CxcCustomerDirectoryFilter { JoinedFrom = AsOf, JoinedTo = new(2026, 1, 1) })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetCustomerDirectoryAsync(new CxcCustomerDirectoryFilter { Itbis = "unknown" })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetCustomerDirectoryAsync(new CxcCustomerDirectoryFilter { Movement = "unknown" })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetPaymentAgreementsAsync(new CxcPaymentAgreementsFilter { From = new(2026, 10, 1), To = AsOf, Situation = "open" })).Error.Code);
        Assert.Equal("Cxc.InvalidFilter", (await service.GetPaymentAgreementsAsync(new CxcPaymentAgreementsFilter { From = new(2025, 1, 1), To = AsOf })).Error.Code);
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task CustomerDirectoryPreservesUnknownCatalogsAndExcludesCancelledCreditLimits()
    {
        var reader = new Reader();
        reader.CustomerDirectory.Add(DirectoryRow(1, 100m, city: "CIUDAD"));
        reader.CustomerDirectory.Add(DirectoryRow(2, 900m, status: 1, noItbis: 1));
        var report = (await Service(reader).GetCustomerDirectoryAsync(new CxcCustomerDirectoryFilter { Status = "all", GroupBy = "city" })).Value!;
        Assert.Equal(2, report.Lines.Count); Assert.Equal(1, report.ActiveCount); Assert.Equal(100m, report.CreditLimit);
        Assert.Equal("city", report.GroupBy); Assert.Equal("CIUDAD", report.Lines[0].Group);
        Assert.True(report.Lines[0].ChargesItbis); Assert.False(report.Lines[1].ChargesItbis);
        Assert.True(report.Lines[1].Cancelled); Assert.Equal(string.Empty, report.Lines[1].City);
        Assert.Null(report.Lines[1].LastInvoiceDate); Assert.Equal(CxcReportService.MaximumRows + 1, reader.LastLimit);
    }

    [Fact]
    public async Task PaymentAgreementsKeepRawSituationAndUseTheLegacyShifts()
    {
        var reader = new Reader();
        reader.PaymentAgreements.Add(new(1, 1, "A", new(2026, 10, 1), "PROMESA", 1, 10m, 0, null));
        reader.PaymentAgreements.Add(new(2, 1, "A", new(2026, 10, 2), "PROMESA", 2, 20m, 0, 7));
        reader.PaymentAgreements.Add(new(3, 2, "B", new(2026, 10, 3), "PROMESA", 3, 900m, 1, 0));
        var report = (await Service(reader).GetPaymentAgreementsAsync(new CxcPaymentAgreementsFilter { From = new(2026, 10, 1), To = AsOf, Status = "all" })).Value!;
        Assert.Equal(3, report.Lines.Count); Assert.Equal(2, report.ActiveCount); Assert.Equal(30m, report.Amount);
        Assert.Equal(["Día", "Mañana", "Tarde"], report.Lines.Select(line => line.Shift));
        Assert.Null(report.Lines[0].RawSituation); Assert.Equal(7, report.Lines[1].RawSituation);
        Assert.True(report.Lines[2].Cancelled); Assert.Equal(CxcReportService.MaximumRows + 1, reader.LastLimit);
    }

    [Fact]
    public async Task PhaseFourReportsRejectTooManyRowsAndPropagateReaderErrors()
    {
        var reader = new Reader();
        reader.CustomerDirectory.AddRange(Enumerable.Range(1, CxcReportService.MaximumRows + 1).Select(index => DirectoryRow(index, 1m)));
        reader.PaymentAgreements.AddRange(Enumerable.Range(1, CxcReportService.MaximumRows + 1)
            .Select(index => new CxcPaymentAgreementRow(index, 1, "A", new(2026, 10, 1), "", 1, 1m, 0, null)));
        var service = Service(reader);
        Assert.Equal("Cxc.ReportTooLarge", (await service.GetCustomerDirectoryAsync(new CxcCustomerDirectoryFilter())).Error.Code);
        Assert.Equal("Cxc.ReportTooLarge", (await service.GetPaymentAgreementsAsync(new CxcPaymentAgreementsFilter { From = new(2026, 10, 1), To = AsOf })).Error.Code);
        reader.ReportError = Error.Failure("Cxc.ReadFailed", "Sintético");
        Assert.Equal("Cxc.ReadFailed", (await service.GetCustomerDirectoryAsync(new CxcCustomerDirectoryFilter())).Error.Code);
        Assert.Equal("Cxc.ReadFailed", (await service.GetPaymentAgreementsAsync(new CxcPaymentAgreementsFilter { From = new(2026, 10, 1), To = AsOf })).Error.Code);
    }

    [Fact]
    public async Task AdvancesShowAppliedAmountAndTheirApplicationsAndTotalOnlyActive()
    {
        var reader = new Reader();
        reader.Advances.Add(new("J1", new(2023, 8, 1), "EF", 5, "A", "ANTICIPO", 25m, 0m, 0m, 0m, 25m, 5m, 0, "RD$"));
        reader.Advances.Add(new("J2", new(2023, 8, 5), "", 6, "B", "ANTICIPO", 0m, 0m, 100m, 0m, 100m, 100m, 1, "RD$"));
        reader.Applications.Add(new("J1", "T2", new(2025, 3, 1), "B9", 15m));
        reader.Applications.Add(new("J1", "T1", new(2025, 2, 17), "B8", 5m));
        var report = (await Service(reader).GetAdvancesAsync(new CxcAdvancesFilter { From = new(2023, 1, 1), To = new(2023, 12, 31) })).Value!;
        Assert.Equal(1, report.ActiveCount); Assert.Equal(25m, report.Total); Assert.Equal(20m, report.Applied); Assert.Equal(5m, report.Balance);
        Assert.Equal(["T1", "T2"], report.Lines[0].Applications.Select(application => application.Document));
        Assert.Empty(report.Lines[1].Applications); Assert.Equal("Tarjeta", report.Lines[1].PaymentMethod);
        Assert.Equal(["J1", "J2"], reader.LastAdvances);
    }

    [Fact]
    public async Task EmptyAdvancesDoNotQueryApplications()
    {
        var reader = new Reader();
        var report = (await Service(reader).GetAdvancesAsync(new CxcAdvancesFilter { From = new(2023, 1, 1), To = new(2023, 12, 31) })).Value!;
        Assert.Empty(report.Lines); Assert.Null(reader.LastAdvances); Assert.Equal(1, reader.Calls);
    }

    [Fact]
    public async Task DepositsAndFutureChecksTotalOnlyActiveAndSplitFutureChecksByState()
    {
        var reader = new Reader();
        reader.Deposits.Add(new(1, new(2026, 10, 1), "733", "BANCO POPULAR", 3, 100m, 50m, 150m, 0, "RD$"));
        reader.Deposits.Add(new(2, new(2026, 10, 2), "733", "BANCO POPULAR", 1, 0m, 70m, 70m, 1, "RD$"));
        reader.FutureChecks.Add(new("F1", new(2026, 10, 1), new(2026, 11, 1), 1, "A", "123", "BHD", "", 40m, 0, "RD$"));
        reader.FutureChecks.Add(new("F2", new(2026, 10, 1), new(2026, 10, 15), 1, "A", "124", "BHD", "D000000010", 60m, 0, "RD$"));
        reader.FutureChecks.Add(new("F3", new(2026, 10, 1), new(2026, 10, 20), 1, "A", "125", "BHD", "", 99m, 1, "RD$"));
        var service = Service(reader);
        var deposits = (await service.GetDepositsAsync(new CxcDepositsFilter { From = new(2026, 10, 1), To = AsOf, Status = "all" })).Value!;
        Assert.Equal(1, deposits.ActiveCount); Assert.Equal(150m, deposits.Total); Assert.Equal(100m, deposits.Cash); Assert.Equal(50m, deposits.Check);
        var checks = (await service.GetFutureChecksAsync(new CxcFutureChecksFilter { From = new(2026, 10, 1), To = AsOf, Status = "all" })).Value!;
        Assert.Equal(2, checks.ActiveCount); Assert.Equal(40m, checks.Pending); Assert.Equal(60m, checks.Cashed); Assert.Equal(100m, checks.Total);
        Assert.Equal("registered", checks.DateField);
    }

    [Fact]
    public async Task NotesListCancelledButTotalOnlyActiveWithStoredBreakdown()
    {
        var reader = new Reader();
        reader.Notes.Add(new("C1", new(2026, 10, 2), "B1", new(2026, 9, 1), 31, 1, "A", "1-01", "B04", "E31", "DEVOLUCION", 84.75m, 0m, 15.25m, 100m, true, 0, "V", "RD$"));
        reader.Notes.Add(new("C2", new(2026, 10, 3), "B2", new(2026, 10, 1), 2, 1, "A", "1-01", "B04", "E31", "X", 900m, 0m, 100m, 1000m, false, 1, "V", "RD$"));
        var report = (await Service(reader).GetNotesAsync(new CxcNotesFilter { From = new(2026, 10, 1), To = AsOf })).Value!;
        Assert.Equal(2, report.Lines.Count); Assert.Equal(1, report.ActiveCount);
        Assert.Equal(100m, report.Total); Assert.Equal(15.25m, report.Itbis); Assert.Equal(84.75m, report.Taxed);
        Assert.True(report.Lines[0].IsReturn); Assert.True(report.Lines[1].Cancelled); Assert.Equal("credit", report.NoteType);
    }

    [Fact]
    public async Task OtherIncomeTotalsByTypeAndPaymentMethodExcludeCancelled()
    {
        var reader = new Reader();
        reader.OtherIncome.Add(new("G1", new(2026, 10, 1), "EF", "MAQUINA", "MONEDAS", 1, "GENERAL", 30m, 0m, 0m, 0m, 30m, 0, "RD$"));
        reader.OtherIncome.Add(new("G2", new(2026, 10, 2), "", "OTRO", "X", 2, "ALQUILER", 0m, 0m, 0m, 50m, 50m, 0, "RD$"));
        reader.OtherIncome.Add(new("G3", new(2026, 10, 3), "", "OTRO", "X", 2, "ALQUILER", 70m, 0m, 0m, 0m, 70m, 1, "RD$"));
        var report = (await Service(reader).GetOtherIncomeAsync(new CxcOtherIncomeFilter { From = new(2026, 10, 1), To = AsOf })).Value!;
        Assert.Equal(3, report.Lines.Count); Assert.Equal(2, report.ActiveCount); Assert.Equal(80m, report.Total);
        Assert.Equal(30m, report.Cash); Assert.Equal(50m, report.Transfer);
        Assert.Equal([new CxcOtherIncomeType("ALQUILER", 1, 50m), new CxcOtherIncomeType("GENERAL", 1, 30m)], report.Types);
        Assert.Equal("Transferencia", report.Lines[1].PaymentMethod);
    }

    [Fact]
    public async Task ReturnedChecksSeparateCheckAmountAndChargeAndAllowAnOpenStart()
    {
        var reader = new Reader();
        reader.ReturnedChecks.Add(new("H1", new(2025, 5, 17), "9176", 20, "A", "BANCO POPULAR", "733", "CK. DEV.", 19432.19m, 400m, 19832.19m, 0m, 0, "RD$"));
        reader.ReturnedChecks.Add(new("H2", new(2025, 6, 1), "1", 20, "A", "BHD", "733", "", 100m, 10m, 110m, 110m, 1, "RD$"));
        var result = await Service(reader).GetReturnedChecksAsync(new CxcReturnedChecksFilter { To = AsOf, Status = "all" });
        var report = result.Value!;
        Assert.Null(report.From); Assert.Equal(1, report.ActiveCount);
        Assert.Equal(19432.19m, report.CheckAmount); Assert.Equal(400m, report.Charge); Assert.Equal(19832.19m, report.Total); Assert.Equal(0m, report.Balance);
    }

    [Theory]
    [InlineData("catalogs", 51)]
    [InlineData("customers?search=equi", 118)]
    [InlineData("balance?asOf=2026-10-30", 56)]
    [InlineData("balance?asOf=2026-10-30", 52)]
    [InlineData("statement?customerId=1", 55)]
    [InlineData("movements?customerId=1&to=2026-10-30", 118)]
    [InlineData("invoice-records?from=2026-10-01&to=2026-10-30", 51)]
    [InlineData("collections?from=2026-10-01&to=2026-10-30", 53)]
    [InlineData("notes?from=2026-10-01&to=2026-10-30", 54)]
    [InlineData("other-income?from=2026-10-01&to=2026-10-30", 57)]
    [InlineData("returned-checks?to=2026-10-30", 63)]
    [InlineData("returned-checks?to=2026-10-30", 49)]
    [InlineData("catalogs", 63)]
    [InlineData("customers?search=equi", 54)]
    [InlineData("advances?from=2026-10-01&to=2026-10-30", 108)]
    [InlineData("advances?from=2026-10-01&to=2026-10-30", 110)]
    [InlineData("deposits?from=2026-10-01&to=2026-10-30", 53)]
    [InlineData("future-checks?from=2026-10-01&to=2026-10-30", 107)]
    [InlineData("future-checks?from=2026-10-01&to=2026-10-30", 104)]
    [InlineData("catalogs", 107)]
    [InlineData("customer-directory", 50)]
    [InlineData("payment-agreements?from=2026-10-01&to=2026-10-30", 55)]
    [InlineData("payment-agreements?from=2026-10-01&to=2026-10-30", 118)]
    [InlineData("catalogs", 50)]
    [InlineData("customers?search=equi", 50)]
    public async Task ReportsRequireTheirLegacyConsultPermissionAndNeverOpenSql(string path, int code)
    {
        var reader = new Reader(); using var factory = Factory(reader); using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/cxc/reports/" + path)).StatusCode);
        factory.Repository.Permissions = [new AccessGrant(12345, "Otro", true, true, true, true, true)];
        await CancellationApiTestFactory.LoginAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/cxc/reports/" + path)).StatusCode);
        Assert.Equal(0, reader.Calls);
        factory.Repository.Permissions = [new AccessGrant(code, "CxC", true, false, false, false, false)];
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/cxc/reports/" + path)).StatusCode);
        Assert.True(reader.Calls > 0); Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData("statement?customerId=1", 56)]
    [InlineData("balance?asOf=2026-10-30", 55)]
    [InlineData("collections?from=2026-10-01&to=2026-10-30", 51)]
    [InlineData("notes?from=2026-10-01&to=2026-10-30", 57)]
    [InlineData("other-income?from=2026-10-01&to=2026-10-30", 54)]
    [InlineData("returned-checks?to=2026-10-30", 51)]
    [InlineData("advances?from=2026-10-01&to=2026-10-30", 107)]
    [InlineData("deposits?from=2026-10-01&to=2026-10-30", 108)]
    [InlineData("future-checks?from=2026-10-01&to=2026-10-30", 106)]
    [InlineData("customer-directory", 51)]
    [InlineData("payment-agreements?from=2026-10-01&to=2026-10-30", 50)]
    public async Task AReportPermissionDoesNotOpenAnotherReport(string path, int code)
    {
        var reader = new Reader(); using var factory = Factory(reader); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(code, "CxC", true, true, true, true, true)];
        await CancellationApiTestFactory.LoginAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/cxc/reports/" + path)).StatusCode);
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task InvalidReportFilterIsAProblemDetailsBadRequest()
    {
        var reader = new Reader(); using var factory = Factory(reader); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(51, "CxC", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        var response = await client.GetAsync("/api/cxc/reports/invoice-records?from=2025-01-01&to=2026-10-30");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.Equal("Cxc.InvalidFilter", problem!.Title);
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData("customer-directory?codeFrom=20&codeTo=10", 50)]
    [InlineData("customer-directory?groupBy=unsafe", 50)]
    [InlineData("payment-agreements?from=2026-10-01&to=2026-10-30&situation=closed", 118)]
    [InlineData("payment-agreements?from=2026-11-01&to=2026-10-30", 55)]
    public async Task PhaseFourInvalidHttpFiltersNeverReachSql(string path, int code)
    {
        var reader = new Reader(); using var factory = Factory(reader); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(code, "CxC", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        var response = await client.GetAsync("/api/cxc/reports/" + path);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.Equal("Cxc.InvalidFilter", problem!.Title);
        Assert.Equal(0, reader.Calls); Assert.Equal(0, factory.Sql.OpenCount);
    }

    private static CxcReportService Service(Reader reader) => new(reader, TimeProvider.System);

    private static CancellationApiTestFactory Factory(Reader reader) => new(services =>
    {
        services.RemoveAll<ICxcReportQueries>(); services.AddSingleton<ICxcReportQueries>(reader);
    });

    private static CxcBalanceRow Row(string document, int customer, int recordType = 2, int days = 10, decimal balance = 1m,
        int uncollectible = 0, DateTime? due = null) => new(document, new(2026, 9, 1), due, "", "", recordType, days, balance,
        balance, 0m, customer, $"Cliente {customer}", "", "", "", "", uncollectible, "", null, 0m, "", "", "RD$");

    private static CxcCustomerDirectoryRow DirectoryRow(int customer, decimal creditLimit, int status = 0, int noItbis = 0,
        string city = "") => new(customer, $"Cliente {customer}", "", "", "", "", "", "", city, "", "", "", "",
            creditLimit, new(2026, 1, 1), 1, 1, noItbis, 0, status, null);

    private sealed class Reader : ICxcReportQueries
    {
        public List<CxcBalanceRow> Balance { get; } = [];
        public List<CxcMovementRow> Movements { get; } = [];
        public List<CxcInvoiceRecordRow> Records { get; } = [];
        public List<CxcCollectionRow> Collections { get; } = [];
        public List<CxcNoteRow> Notes { get; } = [];
        public List<CxcOtherIncomeRow> OtherIncome { get; } = [];
        public List<CxcReturnedCheckRow> ReturnedChecks { get; } = [];
        public List<CxcAdvanceRow> Advances { get; } = [];
        public List<CxcAdvanceApplicationRow> Applications { get; } = [];
        public List<CxcDepositRow> Deposits { get; } = [];
        public List<CxcFutureCheckRow> FutureChecks { get; } = [];
        public List<CxcCustomerDirectoryRow> CustomerDirectory { get; } = [];
        public List<CxcPaymentAgreementRow> PaymentAgreements { get; } = [];
        public Error? ReportError { get; set; }
        public IReadOnlyList<string>? LastAdvances { get; private set; }
        public int Calls { get; private set; }
        public int LastLimit { get; private set; }

        public Task<Result<CxcCatalogos>> GetCatalogsAsync(CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<CxcCatalogos>.Success(new([], [], [], [], [], [new(1, "RD$")], [new(1, "GENERAL")], [new(1, "733")], [], []))); }

        public Task<Result<IReadOnlyList<CxcClienteOpcion>>> SearchCustomersAsync(string? search, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<IReadOnlyList<CxcClienteOpcion>>.Success([new(1, "Cliente 1", "", 0)])); }

        public Task<Result<CxcClienteOpcion>> GetCustomerAsync(int customerId, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(customerId == 1 ? Result<CxcClienteOpcion>.Success(new(1, "Cliente 1", "", 0))
                : Result<CxcClienteOpcion>.Failure(Error.NotFound("Cxc.CustomerNotFound", "Sintético")));
        }

        public Task<Result<IReadOnlyList<CxcBalanceRow>>> GetBalanceAsync(CxcBalanceFilter filter, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<IReadOnlyList<CxcBalanceRow>>.Success(Balance.ToArray())); }

        public Task<Result<IReadOnlyList<CxcMovementRow>>> GetMovementsAsync(CxcMovementsFilter filter, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<IReadOnlyList<CxcMovementRow>>.Success(Movements.ToArray())); }

        public Task<Result<IReadOnlyList<CxcInvoiceRecordRow>>> GetInvoiceRecordsAsync(CxcInvoiceRecordsFilter filter, int limit, CancellationToken cancellationToken = default)
        { Calls++; LastLimit = limit; return Task.FromResult(Result<IReadOnlyList<CxcInvoiceRecordRow>>.Success(Records.Take(limit).ToArray())); }

        public Task<Result<IReadOnlyList<CxcCollectionRow>>> GetCollectionsAsync(CxcCollectionsFilter filter, int limit, CancellationToken cancellationToken = default)
        { Calls++; LastLimit = limit; return Task.FromResult(Result<IReadOnlyList<CxcCollectionRow>>.Success(Collections.Take(limit).ToArray())); }

        public Task<Result<IReadOnlyList<CxcNoteRow>>> GetNotesAsync(CxcNotesFilter filter, int limit, CancellationToken cancellationToken = default)
        { Calls++; LastLimit = limit; return Task.FromResult(Result<IReadOnlyList<CxcNoteRow>>.Success(Notes.Take(limit).ToArray())); }

        public Task<Result<IReadOnlyList<CxcOtherIncomeRow>>> GetOtherIncomeAsync(CxcOtherIncomeFilter filter, int limit, CancellationToken cancellationToken = default)
        { Calls++; LastLimit = limit; return Task.FromResult(Result<IReadOnlyList<CxcOtherIncomeRow>>.Success(OtherIncome.Take(limit).ToArray())); }

        public Task<Result<IReadOnlyList<CxcReturnedCheckRow>>> GetReturnedChecksAsync(CxcReturnedChecksFilter filter, int limit, CancellationToken cancellationToken = default)
        { Calls++; LastLimit = limit; return Task.FromResult(Result<IReadOnlyList<CxcReturnedCheckRow>>.Success(ReturnedChecks.Take(limit).ToArray())); }

        public Task<Result<IReadOnlyList<CxcAdvanceRow>>> GetAdvancesAsync(CxcAdvancesFilter filter, int limit, CancellationToken cancellationToken = default)
        { Calls++; LastLimit = limit; return Task.FromResult(Result<IReadOnlyList<CxcAdvanceRow>>.Success(Advances.Take(limit).ToArray())); }

        public Task<Result<IReadOnlyList<CxcAdvanceApplicationRow>>> GetAdvanceApplicationsAsync(IReadOnlyList<string> advances, CancellationToken cancellationToken = default)
        { Calls++; LastAdvances = advances; return Task.FromResult(Result<IReadOnlyList<CxcAdvanceApplicationRow>>.Success(Applications.ToArray())); }

        public Task<Result<IReadOnlyList<CxcDepositRow>>> GetDepositsAsync(CxcDepositsFilter filter, int limit, CancellationToken cancellationToken = default)
        { Calls++; LastLimit = limit; return Task.FromResult(Result<IReadOnlyList<CxcDepositRow>>.Success(Deposits.Take(limit).ToArray())); }

        public Task<Result<IReadOnlyList<CxcFutureCheckRow>>> GetFutureChecksAsync(CxcFutureChecksFilter filter, int limit, CancellationToken cancellationToken = default)
        { Calls++; LastLimit = limit; return Task.FromResult(Result<IReadOnlyList<CxcFutureCheckRow>>.Success(FutureChecks.Take(limit).ToArray())); }

        public Task<Result<IReadOnlyList<CxcCustomerDirectoryRow>>> GetCustomerDirectoryAsync(CxcCustomerDirectoryFilter filter, int limit, CancellationToken cancellationToken = default)
        {
            Calls++; LastLimit = limit;
            return Task.FromResult(ReportError is { } error ? Result<IReadOnlyList<CxcCustomerDirectoryRow>>.Failure(error)
                : Result<IReadOnlyList<CxcCustomerDirectoryRow>>.Success(CustomerDirectory.Take(limit).ToArray()));
        }

        public Task<Result<IReadOnlyList<CxcPaymentAgreementRow>>> GetPaymentAgreementsAsync(CxcPaymentAgreementsFilter filter, int limit, CancellationToken cancellationToken = default)
        {
            Calls++; LastLimit = limit;
            return Task.FromResult(ReportError is { } error ? Result<IReadOnlyList<CxcPaymentAgreementRow>>.Failure(error)
                : Result<IReadOnlyList<CxcPaymentAgreementRow>>.Success(PaymentAgreements.Take(limit).ToArray()));
        }
    }
}
