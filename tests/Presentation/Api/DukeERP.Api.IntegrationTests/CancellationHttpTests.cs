using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DukeERP.Application.Modules.CashReconciliations;
using DukeERP.Application.Modules.PurchaseOrders;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class CancellationHttpTests
{
    private static readonly string Fingerprint = new('A', 64);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnonymousReviewAndCancellationNeverReachTheService(bool cash)
    {
        using var scenario = new Scenario(cash);
        Assert.Equal(HttpStatusCode.Unauthorized, (await scenario.Client.GetAsync(scenario.ReviewPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await scenario.Client.PostAsJsonAsync(scenario.CancelPath, Body())).StatusCode);
        Assert.Equal(0, scenario.Fake.ReviewCalls); Assert.Equal(0, scenario.Fake.CancelCalls);
        Assert.Equal(0, scenario.Factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConsultationAllowsReviewButDoesNotGrantCancellation(bool cash)
    {
        using var scenario = new Scenario(cash);
        await scenario.LoginAsync(new(scenario.Code, "QA", true, false, false, false, false));
        var response = await scenario.Client.GetAsync(scenario.ReviewPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var review = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(Fingerprint, review.RootElement.GetProperty("fingerprint").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.Client.PostAsJsonAsync(scenario.CancelPath, Body())).StatusCode);
        Assert.Equal(1, scenario.Fake.ReviewCalls); Assert.Equal(0, scenario.Fake.CancelCalls);
        Assert.Equal(0, scenario.Factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData(false, 12, false, true)]
    [InlineData(false, 12, true, false)]
    [InlineData(false, 101, true, true)]
    [InlineData(true, 101, false, true)]
    [InlineData(true, 101, true, false)]
    [InlineData(true, 12, true, true)]
    public async Task CancellationRequiresBothGrantsForItsOwnProcess(bool cash, int code, bool consult, bool cancel)
    {
        using var scenario = new Scenario(cash);
        await scenario.LoginAsync(new(code, "QA", consult, true, true, cancel, true));
        Assert.Equal(HttpStatusCode.Forbidden, (await scenario.Client.PostAsJsonAsync(scenario.CancelPath, Body())).StatusCode);
        Assert.Equal(0, scenario.Fake.CancelCalls); Assert.Equal(0, scenario.Factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AuthorizedCancellationRejectsMissingOrForgedAntiforgery(bool cash, bool forged)
    {
        using var scenario = new Scenario(cash); await scenario.LoginAsync();
        scenario.Client.DefaultRequestHeaders.Remove("X-Duke-CSRF");
        if (forged) scenario.Client.DefaultRequestHeaders.Add("X-Duke-CSRF", "invalid-qa-token");
        var response = await scenario.Client.PostAsJsonAsync(scenario.CancelPath, Body());
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("AntiforgeryInvalid", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(0, scenario.Fake.CancelCalls); Assert.Equal(0, scenario.Factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PasswordChangeAndSessionRevocationPreventCancellation(bool cash, bool revoked)
    {
        using var scenario = new Scenario(cash); await scenario.LoginAsync();
        var repository = scenario.Factory.Repository;
        repository.Account = revoked ? repository.Account with { SecurityVersion = Guid.NewGuid() } : repository.Account with { MustChangePassword = true };
        Assert.Equal(revoked ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden,
            (await scenario.Client.PostAsJsonAsync(scenario.CancelPath, Body())).StatusCode);
        Assert.Equal(0, scenario.Fake.CancelCalls); Assert.Equal(0, scenario.Factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ControllerUsesClaimActorAndPreservesReviewedBranch(bool cash)
    {
        using var scenario = new Scenario(cash); await scenario.LoginAsync();
        scenario.Client.DefaultRequestHeaders.Add("X-Duke-Usuario", "123");
        scenario.Client.DefaultRequestHeaders.Add("X-Duke-Sucursal", "255");
        scenario.Client.DefaultRequestHeaders.Add("X-Duke-Terminal", "UNTRUSTED-QA");
        var response = await scenario.Client.PostAsJsonAsync(scenario.CancelPath, Body());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(scenario.Number, result.RootElement.GetProperty("number").GetString());
        Assert.Equal(1, result.RootElement.GetProperty("rawStatus").GetInt32());
        Assert.Equal(1, scenario.Fake.CancelCalls); Assert.Equal(9001, scenario.Fake.Actor);
        Assert.Equal(scenario.Number, scenario.Fake.LastNumber); Assert.Equal(1, scenario.Fake.Branch);
        Assert.Equal(Fingerprint, scenario.Fake.ExpectedFingerprint); Assert.Equal(0, scenario.Factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData(false, 400)]
    [InlineData(false, 404)]
    [InlineData(false, 409)]
    [InlineData(false, 500)]
    [InlineData(true, 400)]
    [InlineData(true, 404)]
    [InlineData(true, 409)]
    [InlineData(true, 500)]
    public async Task TypedServiceFailuresKeepTheirStatusAndProblemDetails(bool cash, int status)
    {
        using var scenario = new Scenario(cash);
        scenario.Fake.Failure = status switch
        {
            400 => Error.Validation("QA.InvalidCancellation", "Solicitud inválida."),
            404 => Error.NotFound("QA.NotFound", "Documento inexistente."),
            409 => Error.Conflict("QA.StaleReview", "El documento cambió."),
            _ => Error.Failure("QA.ProcedureFailed", "No se pudo completar la anulación.")
        };
        await scenario.LoginAsync();
        var response = await scenario.Client.PostAsJsonAsync(scenario.CancelPath, Body());
        Assert.Equal((HttpStatusCode)status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains(scenario.Fake.Failure.Code, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(1, scenario.Fake.CancelCalls); Assert.Equal(0, scenario.Factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MalformedDateIsRejectedBeforeService(bool cash)
    {
        using var scenario = new Scenario(cash); await scenario.LoginAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await scenario.Client.PostAsJsonAsync(scenario.CancelPath,
            new { date = "not-a-date", reason = "QA", expectedFingerprint = Fingerprint, expectedBranchId = 1 })).StatusCode);
        Assert.Equal(0, scenario.Fake.CancelCalls); Assert.Equal(0, scenario.Factory.Sql.OpenCount);
    }

    private static object Body() => new { date = "2026-10-18", reason = "Cancelación sintética QA", expectedFingerprint = Fingerprint,
        expectedBranchId = 1, codusu = 123, codigoUsuario = 123, codemp = 123, authenticatedActor = 123 };

    private sealed class Scenario : IDisposable
    {
        private readonly bool cash;
        internal FakeActions Fake { get; } = new();
        internal CancellationApiTestFactory Factory { get; }
        internal HttpClient Client { get; }
        internal int Code => cash ? 101 : 12;
        internal string Number => cash ? "900002" : "OCQA0002";
        private string BasePath => cash ? $"/api/cash-reconciliations/{Number}" : $"/api/purchasing/orders/{Number}";
        internal string ReviewPath => BasePath + "/review-state";
        internal string CancelPath => BasePath + "/cancel";
        internal Scenario(bool cash)
        {
            this.cash = cash;
            Factory = new CancellationApiTestFactory(services =>
            {
                services.RemoveAll<IPurchaseOrderActions>(); services.AddSingleton<IPurchaseOrderActions>(Fake);
                services.RemoveAll<ICashCancellationService>(); services.AddSingleton<ICashCancellationService>(Fake);
            });
            Client = Factory.CreateClient();
        }
        internal async Task LoginAsync(AccessGrant? grant = null)
        {
            Factory.Repository.Permissions = [grant ?? new(Code, "QA", true, false, false, true, false)];
            await CancellationApiTestFactory.LoginAsync(Client); await CancellationApiTestFactory.AddCsrfAsync(Client);
        }
        public void Dispose() { Client.Dispose(); Factory.Dispose(); }
    }

    private sealed class FakeActions : IPurchaseOrderActions, ICashCancellationService
    {
        internal int ReviewCalls { get; private set; }
        internal int CancelCalls { get; private set; }
        internal int Actor { get; private set; }
        internal string? LastNumber { get; private set; }
        internal int Branch { get; private set; }
        internal string? ExpectedFingerprint { get; private set; }
        internal Error? Failure { get; set; }
        private void Capture(string number, int actor, int branch, string fingerprint)
        { CancelCalls++; LastNumber = number; Actor = actor; Branch = branch; ExpectedFingerprint = fingerprint; }
        public Task<Result<PurchaseOrderReviewState>> GetReviewStateAsync(string number, CancellationToken cancellationToken = default)
        { ReviewCalls++; return Task.FromResult(Result<PurchaseOrderReviewState>.Success(OrderReview(number))); }
        public Task<Result<CashCancellationReview>> GetReviewAsync(string number, CancellationToken cancellationToken = default)
        { ReviewCalls++; return Task.FromResult(Result<CashCancellationReview>.Success(CashReview(number))); }
        public Task<Result<PurchaseOrderCanceled>> CancelAsync(string number, CancelPurchaseOrderCommand command, int authenticatedActor, CancellationToken cancellationToken = default)
        {
            Capture(number, authenticatedActor, command.ExpectedBranchId, command.ExpectedFingerprint);
            return Task.FromResult(Failure is { } error ? Result<PurchaseOrderCanceled>.Failure(error)
                : Result<PurchaseOrderCanceled>.Success(new(number, command.Date, command.Reason, 1, OrderReview(number) with { RawStatus = 1, CanCancel = false, Reason = "Anulado." })));
        }
        public Task<Result<CashCancellationResult>> CancelAsync(string number, CashCancelCommand command, int authenticatedActor, CancellationToken cancellationToken = default)
        {
            Capture(number, authenticatedActor, command.ExpectedBranchId, command.ExpectedFingerprint);
            return Task.FromResult(Failure is { } error ? Result<CashCancellationResult>.Failure(error)
                : Result<CashCancellationResult>.Success(new(number, command.Date, command.Reason, 1, CashReview(number) with { RawStatus = 1, CanCancel = false, Reason = "Anulado." })));
        }
        private static PurchaseOrderReviewState OrderReview(string number) => new(number, 1, 0, 0, "", "", false, Fingerprint, true, null);
        private static CashCancellationReview CashReview(string number) => new(number, 1, 0, Fingerprint, true, null, [new("QA", 2)]);
    }
}
