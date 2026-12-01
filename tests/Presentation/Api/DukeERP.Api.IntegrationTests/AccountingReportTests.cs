using DukeERP.Application.Modules.Accounting;
using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class AccountingReportTests
{
    [Fact]
    public async Task ReportNeverPrintsOnlyFirstPageWhenMoreThanFiftyDocumentsMatch()
    {
        var reader = new Reader(); reader.Pages.Enqueue(new([], 1, 51, 51, 1));
        var result = await new AccountingReportService(reader).GetJournalAsync(Filter());
        Assert.Equal("Accounting.ReportTooLarge", result.Error.Code);
        Assert.Equal(0, reader.DetailsRead); Assert.Equal(51, reader.LastFilter!.PageSize);
    }

    [Fact]
    public async Task TotalsUseSavedLinesOfActiveDocumentsAndPreserveWarningsAndCancelledDocuments()
    {
        var active = Header("B", 0); var cancelled = Header("A", 1);
        var reader = new Reader();
        var page = new PagedResult<AccountingJournalHeader>([active, cancelled], 1, 51, 2, 1);
        reader.Pages.Enqueue(page); reader.Pages.Enqueue(page);
        reader.Documents["B"] = Detail(active, 1.25m, 2.50m);
        reader.Documents["A"] = Detail(cancelled, 99m, 99m);
        var result = await new AccountingReportService(reader).GetJournalAsync(Filter());
        Assert.True(result.IsSuccess);
        Assert.Equal(1.25m, result.Value!.TotalDebits); Assert.Equal(2.50m, result.Value.TotalCredits);
        Assert.Equal(2, result.Value.Documents.Count);
        Assert.Equal("A", result.Value.Documents[0].Header.Number);
        Assert.All(result.Value.Documents, document => Assert.Single(document.Warnings));
    }

    [Fact]
    public async Task HeaderChangedBeforeDetailProducesConflictInsteadOfAMixedReport()
    {
        var header = Header("A", 0); var reader = new Reader();
        reader.Pages.Enqueue(new([header], 1, 51, 1, 1));
        reader.Documents["A"] = Detail(header with { Concept = "Changed" }, 1m, 1m);
        var result = await new AccountingReportService(reader).GetJournalAsync(Filter());
        Assert.Equal("Accounting.ChangedDuringRead", result.Error.Code);
    }

    [Fact]
    public async Task ChangedSelectionDuringEmissionProducesConflict()
    {
        var header = Header("A", 0); var reader = new Reader();
        reader.Pages.Enqueue(new([header], 1, 51, 1, 1));
        reader.Pages.Enqueue(new([], 1, 51, 0, 0));
        reader.Documents["A"] = Detail(header, 1m, 1m);
        var result = await new AccountingReportService(reader).GetJournalAsync(Filter());
        Assert.Equal("Accounting.ChangedDuringRead", result.Error.Code);
    }

    [Fact]
    public async Task DetailErrorIsNotPrintedAsAnEmptyDocument()
    {
        var reader = new Reader(); reader.Pages.Enqueue(new([Header("A", 0)], 1, 51, 1, 1));
        var result = await new AccountingReportService(reader).GetJournalAsync(Filter());
        Assert.Equal("Accounting.NotFound", result.Error.Code);
    }

    [Fact]
    public async Task InvalidRangeNeverCallsReader()
    {
        var reader = new Reader();
        var result = await new AccountingReportService(reader).GetJournalAsync(Filter() with { To = new(2026, 1, 1) });
        Assert.Equal("Accounting.InvalidFilter", result.Error.Code); Assert.Null(reader.LastFilter);
    }

    [Fact]
    public async Task EmptySelectionHasZeroTotalsWithoutInventedDocuments()
    {
        var reader = new Reader(); reader.Pages.Enqueue(new([], 1, 51, 0, 0)); reader.Pages.Enqueue(new([], 1, 51, 0, 0));
        var result = await new AccountingReportService(reader).GetJournalAsync(Filter());
        Assert.Empty(result.Value!.Documents); Assert.Equal(0m, result.Value.TotalDebits); Assert.Equal(0m, result.Value.TotalCredits);
    }

    private static AccountingHistoryFilter Filter() => new() { From = new(2026, 10, 1), To = new(2026, 10, 31) };
    private static AccountingJournalHeader Header(string number, int status) => new(number, new DateTime(2026, 10, 1),
        "", "DG", "Synthetic", 1000m, 1000m, status, 0);
    private static AccountingJournalDetail Detail(AccountingJournalHeader header, decimal debit, decimal credit) => new(
        header, null, null, "", 7, null, new DateTime(1900, 1, 1), 0, "", null, [], debit, credit, ["Saved amounts differ."]);
    private sealed class Reader : IAccountingReadQueries
    {
        public Queue<PagedResult<AccountingJournalHeader>> Pages { get; } = new();
        public Dictionary<string, AccountingJournalDetail> Documents { get; } = [];
        public AccountingHistoryFilter? LastFilter { get; private set; }
        public int DetailsRead { get; private set; }
        public Task<Result<PagedResult<AccountingJournalHeader>>> GetHistoryAsync(AccountingHistoryFilter filter, CancellationToken cancellationToken = default)
        { LastFilter = filter; return Task.FromResult(Result<PagedResult<AccountingJournalHeader>>.Success(Pages.Dequeue())); }
        public Task<Result<AccountingJournalDetail>> GetDetailAsync(string number, CancellationToken cancellationToken = default)
        {
            DetailsRead++;
            return Task.FromResult(Documents.TryGetValue(number, out var detail)
                ? Result<AccountingJournalDetail>.Success(detail)
                : Result<AccountingJournalDetail>.Failure(Error.NotFound("Accounting.NotFound", "Synthetic missing document")));
        }
        public Task<Result<IReadOnlyList<AccountingCatalogAccount>>> GetCatalogAsync(string? search, bool includeInactive, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<AccountingEntryType>>> GetEntryTypesAsync(bool includeInactive, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<PagedResult<AccountingStoredClose>>> GetClosesAsync(AccountingCloseFilter filter, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
