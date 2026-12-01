using System.Net;
using System.Net.Http.Json;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class AccountingReadHttpTests
{
    [Theory]
    [InlineData("catalog", 600)]
    [InlineData("entry-type-catalog", 601)]
    [InlineData("journal-history?from=2026-10-01&to=2026-10-31", 676)]
    [InlineData("journal-entries/QA00000001", 676)]
    [InlineData("fiscal-closes", 631)]
    public async Task ReadsRequireTheirOwnConsultPermissionAndNeverOpenSql(string path, int code)
    {
        var reader = new Reader(); using var factory = Factory(reader); using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounting/" + path)).StatusCode);
        Assert.Equal(0, reader.Calls);
        factory.Repository.Permissions = [new AccessGrant(12345, "Other", true, true, true, true, true)];
        await CancellationApiTestFactory.LoginAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/accounting/" + path)).StatusCode);
        Assert.Equal(0, reader.Calls);
        factory.Repository.Permissions = [new AccessGrant(code, "Accounting", true, false, false, false, false)];
        client.DefaultRequestHeaders.Remove("X-Duke-CSRF"); // GET does not mutate or require CSRF
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/accounting/" + path)).StatusCode);
        Assert.Equal(1, reader.Calls); Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData("not-a-date", "2026-10-31")]
    [InlineData("2026-02-29", "2026-10-31")]
    public async Task InvalidCivilDateIsRejectedAtHttpBoundary(string from, string to)
    {
        var reader = new Reader(); using var factory = Factory(reader); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new(676, "Accounting", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        var response = await client.GetAsync($"/api/accounting/journal-history?from={from}&to={to}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, reader.Calls); Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Fact]
    public async Task DetailConflictUsesProblemDetailsAndDoesNotBecomeNotFoundOrAnEmptyDocument()
    {
        var reader = new Reader { DetailConflict = true };
        using var factory = Factory(reader); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new(676, "Accounting", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        var response = await client.GetAsync("/api/accounting/journal-entries/QA00000001");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.Equal("Accounting.AmbiguousIdentity", problem!.Title);
        Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RevokedOrPasswordChangeSessionCannotRead(bool revoked)
    {
        var reader = new Reader(); using var factory = Factory(reader); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new(600, "Accounting", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        factory.Repository.Account = revoked
            ? factory.Repository.Account with { SecurityVersion = Guid.NewGuid() }
            : factory.Repository.Account with { MustChangePassword = true };
        Assert.Equal(revoked ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden,
            (await client.GetAsync("/api/accounting/catalog")).StatusCode);
        Assert.Equal(0, reader.Calls); Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData("catalog", 651)]
    [InlineData("journal?from=2026-10-01&to=2026-10-31", 654)]
    public async Task ReportsRequireTheirOwnPrintAndConsultPermission(string path, int code)
    {
        var reader = new Reader(); using var factory = Factory(reader); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new(code, "Report", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/accounting/reports/" + path)).StatusCode);
        Assert.Equal(0, reader.Calls);
        factory.Repository.Permissions = [new(code, "Report", false, false, false, false, true)];
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/accounting/reports/" + path)).StatusCode);
        factory.Repository.Permissions = [new(code, "Report", true, false, false, false, true)];
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/accounting/reports/" + path)).StatusCode);
        Assert.Equal(1, reader.Calls); Assert.Equal(0, factory.Sql.OpenCount);
    }

    private static CancellationApiTestFactory Factory(Reader reader) => new(services =>
    {
        services.RemoveAll<IAccountingReadQueries>(); services.AddSingleton<IAccountingReadQueries>(reader);
        services.RemoveAll<IAccountingReports>(); services.AddSingleton<IAccountingReports>(reader);
    });

    private sealed class Reader : IAccountingReadQueries, IAccountingReports
    {
        public int Calls { get; private set; }
        public bool DetailConflict { get; init; }
        public Task<Result<AccountingJournalReport>> GetJournalAsync(AccountingHistoryFilter filter, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<AccountingJournalReport>.Success(new(DateTime.UtcNow, filter.From, filter.To, [], 0m, 0m))); }
        public Task<Result<IReadOnlyList<AccountingCatalogAccount>>> GetCatalogAsync(string? search, bool includeInactive, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<IReadOnlyList<AccountingCatalogAccount>>.Success([])); }
        public Task<Result<IReadOnlyList<AccountingEntryType>>> GetEntryTypesAsync(bool includeInactive, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<IReadOnlyList<AccountingEntryType>>.Success([])); }
        public Task<Result<PagedResult<AccountingJournalHeader>>> GetHistoryAsync(AccountingHistoryFilter filter, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<PagedResult<AccountingJournalHeader>>.Success(new([], filter.Page, filter.PageSize, 0, 0))); }
        public Task<Result<PagedResult<AccountingStoredClose>>> GetClosesAsync(AccountingCloseFilter filter, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(Result<PagedResult<AccountingStoredClose>>.Success(new([], filter.Page, filter.PageSize, 0, 0))); }
        public Task<Result<AccountingJournalDetail>> GetDetailAsync(string number, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(DetailConflict
                ? Result<AccountingJournalDetail>.Failure(Error.Conflict("Accounting.AmbiguousIdentity", "Ambiguous synthetic document."))
                : Result<AccountingJournalDetail>.Success(new(
                    new(number, new DateTime(2026, 10, 1), "", "DG", "Synthetic", 1m, 1m, 0, 0),
                    null, null, "", 1, null, new DateTime(1900, 1, 1), 0, "", null, [], 0m, 0m, ["Synthetic warning"])));
        }
    }
}
