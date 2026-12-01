using System.Net;
using System.Net.Http.Json;
using DukeERP.Application.Modules.OpeningInventory;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class OpeningReferenceHttpTests
{
    private const string Path = "/api/inventory/opening-balances/0000000021";
    private static readonly string Fingerprint = new('A', 64);

    [Fact]
    public async Task AnonymousRequestsCannotReachService()
    {
        var fake = new Actions(); using var factory = Factory(fake); using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Path + "/reference-review")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync(Path + "/reference", Body())).StatusCode);
        Assert.Equal(0, fake.Calls); Assert.Equal(0, fake.Reviews); Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData(15, true, false, 403)]
    [InlineData(15, false, true, 403)]
    [InlineData(12, true, true, 403)]
    [InlineData(15, true, true, 200)]
    public async Task UpdateRequiresConsultAndModifyForOpeningInventory(int code, bool consult, bool modify, int expected)
    {
        var fake = new Actions(); using var factory = Factory(fake); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(code, "QA", consult, false, modify, false, false)];
        await CancellationApiTestFactory.LoginAsync(client); await CancellationApiTestFactory.AddCsrfAsync(client);
        client.DefaultRequestHeaders.Add("X-Duke-Usuario", "999");
        var response = await client.PutAsJsonAsync(Path + "/reference", Body());
        Assert.Equal((HttpStatusCode)expected, response.StatusCode);
        Assert.Equal(expected == 200 ? 1 : 0, fake.Calls);
        if (expected == 200) { Assert.Equal(9001, fake.Actor); Assert.Equal("Nueva & QA", fake.Command!.Reference); Assert.Equal(Fingerprint, fake.Command.ExpectedFingerprint); }
        Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingAndForgedCsrfRejectBeforeService(bool forged)
    {
        var fake = new Actions(); using var factory = Factory(fake); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new(15, "QA", true, false, true, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        client.DefaultRequestHeaders.Remove("X-Duke-CSRF");
        if (forged) client.DefaultRequestHeaders.Add("X-Duke-CSRF", "invalid");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(Path + "/reference", Body())).StatusCode);
        Assert.Equal(0, fake.Calls); Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Fact]
    public async Task ConsultOnlyCanReviewWithoutGainingModify()
    {
        var fake = new Actions(); using var factory = Factory(fake); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new(15, "QA", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        var review = await client.GetFromJsonAsync<OpeningReferenceReview>(Path + "/reference-review");
        Assert.Equal(Fingerprint, review!.Fingerprint);
        Assert.Equal(1, fake.Reviews); Assert.Equal(0, fake.Calls); Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RevokedOrPasswordChangeSessionCannotUpdate(bool revoked)
    {
        var fake = new Actions(); using var factory = Factory(fake); using var client = factory.CreateClient();
        factory.Repository.Permissions = [new(15, "QA", true, false, true, false, false)];
        await CancellationApiTestFactory.LoginAsync(client); await CancellationApiTestFactory.AddCsrfAsync(client);
        factory.Repository.Account = revoked ? factory.Repository.Account with { SecurityVersion = Guid.NewGuid() }
            : factory.Repository.Account with { MustChangePassword = true };
        Assert.Equal(revoked ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync(Path + "/reference", Body())).StatusCode);
        Assert.Equal(0, fake.Calls); Assert.Equal(0, factory.Sql.OpenCount);
    }

    private static object Body() => new { reference = "Nueva & QA", expectedFingerprint = Fingerprint, codemp = 999, authenticatedActor = 999, sucursal = 255 };
    private static CancellationApiTestFactory Factory(Actions actions) => new(services =>
    {
        services.RemoveAll<IOpeningReferenceActions>(); services.AddSingleton<IOpeningReferenceActions>(actions);
    });
    private sealed class Actions : IOpeningReferenceActions
    {
        public int Reviews { get; private set; }
        public int Calls { get; private set; }
        public int Actor { get; private set; }
        public UpdateOpeningReferenceCommand? Command { get; private set; }
        public Task<Result<OpeningReferenceReview>> GetReviewAsync(string number, CancellationToken cancellationToken = default)
        { Reviews++; return Task.FromResult(Result<OpeningReferenceReview>.Success(new(number, "Original", Fingerprint, true, null))); }
        public Task<Result<OpeningReferenceReview>> UpdateAsync(string number, UpdateOpeningReferenceCommand command, int authenticatedActor, CancellationToken cancellationToken = default)
        {
            Calls++; Actor = authenticatedActor; Command = command;
            return Task.FromResult(Result<OpeningReferenceReview>.Success(new(number, command.Reference, Fingerprint, true, null)));
        }
    }
}
