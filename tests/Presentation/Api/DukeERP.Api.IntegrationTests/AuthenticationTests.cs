using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using DukeERP.Api.Modules.Platform;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Employees;
using DukeERP.Application.Modules.Invoices;
using DukeERP.Application.Modules.OperationalDocuments;
using DukeERP.Application.Modules.PreInvoices;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Modules.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class AuthenticationTests
{
    [Fact]
    public async Task InvoiceDetailRequiresConsultationAndPrintingRequiresItsOwnGrant()
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/invoices/A000000001")).StatusCode);
        await LoginAsync(client);
        factory.Repository.Permissions = [new AccessGrant(100, "Facturas", true, false, false, false, false)];
        var response = await client.GetAsync("/api/invoices/A000000001");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("A000000001", (await response.Content.ReadFromJsonAsync<InvoicePrintDto>())!.Number);
        Assert.Equal(1, factory.Invoices.ReadCount);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/invoices/A000000001/print")).StatusCode);
        Assert.Equal(1, factory.Invoices.ReadCount);
        factory.Repository.Permissions = [new AccessGrant(100, "Facturas", true, false, false, false, true)];
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/invoices/A000000001/print")).StatusCode);
        Assert.Equal(2, factory.Invoices.ReadCount);
        factory.Repository.Permissions = [];
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/invoices/A000000001")).StatusCode);
        Assert.Equal(2, factory.Invoices.ReadCount);
    }

    [Fact]
    public async Task EveryControllerEndpointRequiresAnExplicitAccessDecision()
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;
        foreach (var endpoint in endpoints.Where(item => item.Metadata.GetMetadata<ControllerActionDescriptor>() is not null))
        {
            var anonymous = endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() is not null;
            var action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()!;
            Assert.True(anonymous || endpoint.Metadata.GetMetadata<RequireAccessAttribute>() is not null, action.DisplayName);
            if (anonymous) Assert.True(action.ActionName is "Login" or "GetCsrf");
        }
        Assert.DoesNotContain(endpoints, item => item.DisplayName?.Contains("Diagnostics", StringComparison.Ordinal) == true);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/employees/users")).StatusCode);
    }

    [Fact]
    public async Task LoginContractContainsOnlySafeSessionData()
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        var response = await LoginAsync(client);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.Equal(5, session!.EmployeeCode);
        Assert.False(session.MustChangePassword);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityVersion", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), cookie => cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
    }

    [Theory]
    [InlineData("missing", "current password")]
    [InlineData("operator", "wrong password")]
    public async Task InvalidCredentialsHaveTheSameResponse(string username, string password)
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        await CsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/users/login", new { username, password });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("InvalidCredentials", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnonymousAndAuthenticatedWritesRequireAntiforgery()
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/users/login",
            new { username = "operator", password = "current password" })).StatusCode);
        await LoginAsync(client);
        client.DefaultRequestHeaders.Remove("X-Duke-CSRF");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/users/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/users/session")).StatusCode);
    }

    [Theory]
    [InlineData("http://localhost", false)]
    [InlineData("https://localhost", false)]
    [InlineData("https://localhost", true)]
    public async Task ProductionSessionSupportsConfiguredTransportAndStillRequiresAntiforgery(
        string baseAddress, bool requireHttps)
    {
        using var factory = new SecurityFactory().WithWebHostBuilder(builder => builder.UseEnvironment("Production")
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Security:RequireHttps"] = requireHttps.ToString(CultureInfo.InvariantCulture)
                })));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(baseAddress)
        });

        var csrfResponse = await client.GetAsync("/api/users/csrf");
        Assert.Equal(HttpStatusCode.OK, csrfResponse.StatusCode);
        var csrfCookie = Assert.Single(csrfResponse.Headers.GetValues("Set-Cookie"));
        var isHttps = client.BaseAddress!.Scheme == "https";
        Assert.Equal(isHttps, csrfCookie.Contains("; secure", StringComparison.OrdinalIgnoreCase));

        var loginResponse = await LoginAsync(client);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var sessionCookie = Assert.Single(loginResponse.Headers.GetValues("Set-Cookie"));
        Assert.Equal(isHttps, sessionCookie.Contains("; secure", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/users/session")).StatusCode);

        client.DefaultRequestHeaders.Remove("X-Duke-CSRF");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/users/logout", null)).StatusCode);
    }

    [Fact]
    public async Task ProductionHttpsRequirementRedirectsHttpRequests()
    {
        using var factory = new SecurityFactory().WithWebHostBuilder(builder => builder.UseEnvironment("Production")
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Security:RequireHttps"] = "true",
                    ["HTTPS_PORT"] = "443"
                })));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/api/users/csrf");
        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal(new Uri("https://localhost/api/users/csrf"), response.Headers.Location);
    }

    [Fact]
    public async Task ForcedPasswordChangeBlocksBusinessAccessAndRevokesOldSessions()
    {
        using var factory = new SecurityFactory();
        factory.Repository.Account = factory.Repository.Account with { MustChangePassword = true };
        using var first = factory.CreateClient();
        using var second = factory.CreateClient();
        await LoginAsync(first);
        await LoginAsync(second);
        var denied = await first.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Contains("PasswordChangeRequired", await denied.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/api/users/session")).StatusCode);
        await CsrfAsync(first);
        var response = await first.PostAsJsonAsync("/api/users/change-password",
            new ChangePasswordRequest("current password", " new password with spaces ", " new password with spaces "));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await response.Content.ReadFromJsonAsync<SessionResponse>())!.MustChangePassword);
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/health/live")).StatusCode);
        Assert.True(new CredentialHasher().Verify(" new password with spaces ", factory.Repository.Account.PasswordHash!));
        Assert.Contains("PasswordChanged", factory.Repository.Events);
    }

    [Theory]
    [InlineData("wrong", "valid new password", "valid new password")]
    [InlineData("current password", "abc", "abc")]
    [InlineData("current password", "    ", "    ")]
    [InlineData("current password", "valid new password", "different password")]
    [InlineData("current password", "current password", "current password")]
    public async Task InvalidPasswordChangeDoesNotWrite(string current, string next, string confirmation)
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        await CsrfAsync(client);
        var version = factory.Repository.Account.SecurityVersion;
        var response = await client.PostAsJsonAsync("/api/users/change-password", new ChangePasswordRequest(current, next, confirmation));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(version, factory.Repository.Account.SecurityVersion);
    }

    [Theory]
    [InlineData("1234")]
    [InlineData("ab12")]
    [InlineData(" a! ")]
    [InlineData(128)]
    [InlineData(129)]
    public async Task PasswordChangeEnforcesLengthAndStoresAcceptedCredentials(object value)
    {
        var password = value is int length ? new string('a', length) : (string)value;
        using var factory = new SecurityFactory();
        factory.Repository.Account = factory.Repository.Account with { MustChangePassword = true };
        using var client = factory.CreateClient();
        await LoginAsync(client);
        await CsrfAsync(client);
        var original = factory.Repository.Account;
        var response = await client.PostAsJsonAsync("/api/users/change-password",
            new ChangePasswordRequest("current password", password, password));
        if (password.Length > 128)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(original, factory.Repository.Account);
            Assert.DoesNotContain("PasswordChanged", factory.Repository.Events);
            return;
        }

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(factory.Repository.Account.MustChangePassword);
        Assert.True(new CredentialHasher().Verify(password, factory.Repository.Account.PasswordHash!));
        using var fresh = factory.CreateClient();
        await CsrfAsync(fresh);
        Assert.Equal(HttpStatusCode.OK, (await fresh.PostAsJsonAsync("/api/users/login",
            new { username = "operator", password })).StatusCode);
    }

    [Fact]
    public async Task RevocationBlockingAndDatabaseFailureCannotGrantAccess()
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        factory.Repository.Unavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/live")).StatusCode);
        factory.Repository.Unavailable = false;
        factory.Repository.Account = factory.Repository.Account with { IsLocked = true };
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/health/live")).StatusCode);
    }

    [Fact]
    public async Task PermissionsAreRefreshedAndSpoofedHeadersCannotChangeIdentity()
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        client.DefaultRequestHeaders.Add("X-Duke-Usuario", "1");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/system/info")).StatusCode);
        factory.Repository.Permissions = [new AccessGrant(17, "Configuration", true, false, false, false, false)];
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/system/info")).StatusCode);
        Assert.Equal(5, (await client.GetFromJsonAsync<SessionResponse>("/api/users/session"))!.EmployeeCode);
        factory.Repository.Permissions = [];
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/system/info")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/whereHouse")).StatusCode);
    }

    [Fact]
    public async Task LogoutRevokesOtherSessions()
    {
        using var factory = new SecurityFactory();
        using var first = factory.CreateClient();
        using var second = factory.CreateClient();
        await LoginAsync(first); await LoginAsync(second); await CsrfAsync(first);
        Assert.Equal(HttpStatusCode.NoContent, (await first.PostAsync("/api/users/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/users/session")).StatusCode);
    }

    [Fact]
    public async Task ExpiredAndTamperedCookiesCannotGrantAccess()
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        var response = await LoginAsync(client);
        var cookie = response.Headers.GetValues("Set-Cookie")
            .Single(value => value.StartsWith("DukeERP.Session=", StringComparison.Ordinal)).Split(';')[0];
        using var tampered = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        tampered.DefaultRequestHeaders.Add("Cookie", cookie[..^10] + "invalid");
        Assert.Equal(HttpStatusCode.Unauthorized, (await tampered.GetAsync("/health/live")).StatusCode);
        factory.Clock.Advance(TimeSpan.FromHours(9));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users/session")).StatusCode);
    }

    [Fact]
    public async Task ConcurrentPasswordChangeDoesNotOverwriteNewerCredentials()
    {
        var repository = new MemoryRepository();
        var snapshot = repository.Account;
        repository.Account = snapshot with { SecurityVersion = Guid.NewGuid() };
        var service = new DukeERP.Application.Modules.Users.AuthenticationService(repository, new CredentialHasher());
        Assert.NotNull(await service.ChangePasswordAsync(snapshot,
            new ChangePasswordRequest("current password", "valid new password", "valid new password"), null, CancellationToken.None));
        Assert.Equal(snapshot.PasswordHash, repository.Account.PasswordHash);
        Assert.DoesNotContain("PasswordChanged", repository.Events);
    }

    [Fact]
    public void ActorAndOperationalIdentityComeFromClaims()
    {
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "5")], "test")) };
        http.Request.Headers["X-Duke-Usuario"] = "1";
        http.Request.Headers["X-Duke-Sucursal"] = "1";
        http.Request.Headers["X-Duke-Terminal"] = "1";
        var accessor = new OperationalContextAccessor(new HttpContextAccessor { HttpContext = http });
        Assert.Equal("5", accessor.GetContext().Value!.Usuario);
        var command = new CreateFiscalCloseCommand(2026, 1, "test");
        var action = new ActionExecutingContext(new ActionContext(http, new RouteData(), new ActionDescriptor()),
            [], new Dictionary<string, object?> { ["request"] = command }, new object());
        new AuthenticatedActorFilter().OnActionExecuting(action);
        Assert.Equal(5, command.CodigoUsuario);
    }

    [Fact]
    public void CapabilitiesAndThrottleStaySeparate()
    {
        var permission = new AccessGrant(1, "Products", true, false, false, false, false);
        Assert.True(new RequireAccessAttribute(1).IsAllowed([permission]));
        Assert.False(new RequireAccessAttribute(1, DukeERP.Domain.Modules.Platform.Capability.Crear).IsAllowed([permission]));
        Assert.False(new RequireAccessAttribute(19).IsAllowed([permission]));
        using var throttle = new LoginThrottle();
        for (var attempt = 0; attempt < 5; attempt++) Assert.True(throttle.TryAttempt("operator", "ip"));
        Assert.False(throttle.TryAttempt(" OPERATOR ", "another-ip"));
    }

    [Theory]
    [InlineData("GET", "/api/pre-invoices", HttpStatusCode.OK)]
    [InlineData("GET", "/api/pre-invoices/1", HttpStatusCode.OK)]
    [InlineData("GET", "/api/pre-invoices/history?plate=A123", HttpStatusCode.OK)]
    [InlineData("GET", "/api/pre-invoices/history/A000000001", HttpStatusCode.OK)]
    [InlineData("POST", "/api/pre-invoices", HttpStatusCode.Created)]
    [InlineData("POST", "/api/pre-invoices/web", HttpStatusCode.Created)]
    [InlineData("PUT", "/api/pre-invoices/1", HttpStatusCode.OK)]
    [InlineData("POST", "/api/pre-invoices/1/close", HttpStatusCode.OK)]
    public async Task PreInvoicesAllowSessionsWithoutGrantsButRequireValidAuthentication(
        string method, string path, HttpStatusCode expected)
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        Assert.Empty(factory.Repository.Permissions);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendPreInvoiceAsync(client, method, path)).StatusCode);
        Assert.Equal(0, factory.PreInvoices.CallCount);

        await LoginAsync(client);
        await CsrfAsync(client);
        Assert.Equal(expected, (await SendPreInvoiceAsync(client, method, path)).StatusCode);
        Assert.Equal(1, factory.PreInvoices.CallCount);

        factory.Repository.Account = factory.Repository.Account with { MustChangePassword = true };
        var denied = await SendPreInvoiceAsync(client, method, path);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Contains("PasswordChangeRequired", await denied.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(1, factory.PreInvoices.CallCount);
    }

    [Theory]
    [InlineData("POST", "/api/pre-invoices")]
    [InlineData("POST", "/api/pre-invoices/web")]
    [InlineData("PUT", "/api/pre-invoices/1")]
    [InlineData("POST", "/api/pre-invoices/1/close")]
    public async Task PreInvoiceWritesStillRequireAntiforgery(string method, string path)
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        client.DefaultRequestHeaders.Remove("X-Duke-CSRF");
        var denied = await SendPreInvoiceAsync(client, method, path);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        Assert.Contains("AntiforgeryInvalid", await denied.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(0, factory.PreInvoices.CallCount);
    }

    [Fact]
    public async Task PreInvoiceEmployeeSelectorWorksWithoutEmployeeAdministrationAccess()
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        const string path = "/api/pre-invoices/employees?page=2&pageSize=100";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        await LoginAsync(client);
        Assert.Empty(factory.Repository.Permissions);

        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var options = await response.Content.ReadFromJsonAsync<PagedResult<PreInvoiceEmployeeDto>>();
        Assert.Equal(2, options!.Page);
        Assert.Equal(new PreInvoiceEmployeeDto(5, "Mechanic"), Assert.Single(options.Items));
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Inactive", json, StringComparison.Ordinal);
        Assert.DoesNotContain("sueEmp", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cedEmp", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("permisos", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/employees/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/employees/find-users/5")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync("/employees/delete-users/5")).StatusCode);

        factory.Repository.Account = factory.Repository.Account with { MustChangePassword = true };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task PreInvoiceWebCreationUsesItsDedicatedServicePath()
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        await CsrfAsync(client);

        var original = await SendPreInvoiceAsync(client, "POST", "/api/pre-invoices");
        var web = await SendPreInvoiceAsync(client, "POST", "/api/pre-invoices/web");

        Assert.Equal(HttpStatusCode.Created, original.StatusCode);
        Assert.Equal(HttpStatusCode.Created, web.StatusCode);
        Assert.Equal("/api/pre-invoices/1", web.Headers.Location!.AbsolutePath);
        Assert.Equal(1, factory.PreInvoices.OriginalCreateCount);
        Assert.Equal(1, factory.PreInvoices.WebCreateCount);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    [InlineData(15)]
    [InlineData(101)]
    public async Task OperationalDocumentConsultPermissionsAreIsolatedBeforeQueries(int grantedCode)
    {
        using var factory = new SecurityFactory();
        using var client = factory.CreateClient();
        (int Code, string Route)[] processes =
        [
            (12, "/api/purchasing/orders"), (13, "/api/purchasing/receipts"),
            (14, "/api/purchasing/returns"), (15, "/api/inventory/opening-balances"),
            (101, "/api/cash-reconciliations")
        ];
        foreach (var (_, route) in processes)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(route)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(route + "/900001")).StatusCode);
        }
        Assert.Equal(0, factory.OperationalDocuments.CallCount);
        await LoginAsync(client);

        factory.Repository.Permissions = [new AccessGrant(grantedCode, "Process QA", false, true, true, true, true)];
        foreach (var (_, route) in processes)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(route)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(route + "/900001")).StatusCode);
        }
        Assert.Equal(0, factory.OperationalDocuments.CallCount);

        factory.Repository.Permissions = [new AccessGrant(grantedCode, "Process QA", true, false, false, false, false)];
        foreach (var (code, route) in processes)
        {
            var list = await client.GetAsync(route);
            var detail = await client.GetAsync(route + "/900001");
            var expected = code == grantedCode ? HttpStatusCode.OK : HttpStatusCode.Forbidden;
            Assert.Equal(expected, list.StatusCode);
            Assert.Equal(expected, detail.StatusCode);
            if (code != grantedCode) continue;
            var page = await list.Content.ReadFromJsonAsync<PagedResult<OperationalDocumentSummary>>();
            Assert.Equal("900001", Assert.Single(page!.Items).Number);
            var document = await detail.Content.ReadFromJsonAsync<OperationalDocumentDetail>();
            Assert.Equal("900001", document!.Header.Number);
            Assert.Equal(7, document.Header.RawStatus);
            Assert.Equal("-37.4500", Assert.Single(document.Fields).Value);
        }
        Assert.Equal(2, factory.OperationalDocuments.CallCount);
    }

    private static async Task<HttpResponseMessage> SendPreInvoiceAsync(HttpClient client, string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT") request.Content = JsonContent.Create(new CreatePreInvoiceCommand());
        return await client.SendAsync(request);
    }

    private static async Task CsrfAsync(HttpClient client)
    {
        var token = await client.GetFromJsonAsync<CsrfResponse>("/api/users/csrf");
        client.DefaultRequestHeaders.Remove("X-Duke-CSRF");
        client.DefaultRequestHeaders.Add("X-Duke-CSRF", token!.Token);
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client)
    {
        await CsrfAsync(client);
        return await client.PostAsJsonAsync("/api/users/login", new { username = "operator", password = "current password" });
    }

    private sealed record CsrfResponse(string Token);

    private sealed class SecurityFactory : WebApplicationFactory<Program>
    {
        public MemoryRepository Repository { get; } = new();
        public TestClock Clock { get; } = new();
        public MemoryPreInvoiceService PreInvoices { get; } = new();
        public MemoryInvoiceService Invoices { get; } = new();
        public MemoryOperationalDocumentQueries OperationalDocuments { get; } = new();
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder) =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAuthenticationRepository>();
                services.AddSingleton<IAuthenticationRepository>(Repository);
                services.RemoveAll<IPreInvoiceService>();
                services.AddSingleton<IPreInvoiceService>(PreInvoices);
                services.RemoveAll<IInvoiceService>();
                services.AddSingleton<IInvoiceService>(Invoices);
                services.RemoveAll<IEmployeesQueries>();
                services.AddSingleton<IEmployeesQueries>(new MemoryEmployeesQueries());
                services.RemoveAll<IOperationalDocumentQueries>();
                services.AddSingleton<IOperationalDocumentQueries>(OperationalDocuments);
                services.PostConfigure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme,
                    options => options.TimeProvider = Clock);
            });
    }

    private sealed class MemoryOperationalDocumentQueries : IOperationalDocumentQueries
    {
        public int CallCount { get; private set; }
        private static OperationalDocumentSummary Header => new("900001", new DateTime(2026, 10, 17),
            "QA", null, null, 7, 1, null, null);

        public Task<Result<PagedResult<OperationalDocumentSummary>>> GetAllAsync(
            OperationalDocumentKind kind, OperationalDocumentFilter filter, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(Result<PagedResult<OperationalDocumentSummary>>.Success(new([Header], 1, 20, 1, 1)));
        }

        public Task<Result<OperationalDocumentDetail>> GetByIdAsync(
            OperationalDocumentKind kind, string number, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(Result<OperationalDocumentDetail>.Success(new(Header,
                [new("difference", "Diferencia guardada", "-37.4500")], [], "Consulta QA en memoria.")));
        }
    }

    private sealed class MemoryInvoiceService : IInvoiceService
    {
        public int ReadCount { get; private set; }
        public Task<InvoicePrintDto?> GetForPrintAsync(string number, CancellationToken cancellationToken = default)
        {
            ReadCount++;
            return Task.FromResult<InvoicePrintDto?>(new() { Number = number });
        }
        public Task<PagedResult<InvoiceSummaryDto>> GetPagedAsync(string? search, int page, int pageSize,
            CancellationToken cancellationToken = default) => Task.FromResult(new PagedResult<InvoiceSummaryDto>([], page, pageSize, 0, 0));
        public Task<Result<InvoiceCreatedDto>> CreateGeneralAsync(CreateGeneralInvoiceCommand command,
            CancellationToken cancellationToken = default) => throw new InvalidOperationException("This test never creates invoices.");
        public Task<Result<InvoiceCreatedDto>> CreateAsync(CreateInvoiceDirectCommand command,
            CancellationToken cancellationToken = default) => throw new InvalidOperationException("This test never creates invoices.");
        public Task<Result<InvoiceCreatedDto>> CreateFromPreInvoiceAsync(CreateInvoiceCommand command,
            CancellationToken cancellationToken = default) => throw new InvalidOperationException("This test never creates invoices.");
    }

    // Authorization tests never read or write real pre-invoices.
    private sealed class MemoryPreInvoiceService : IPreInvoiceService
    {
        public int CallCount { get; private set; }
        public int OriginalCreateCount { get; private set; }
        public int WebCreateCount { get; private set; }

        public Task<Result<PreInvoiceDto>> CreateAsync(CreatePreInvoiceCommand command, CancellationToken cancellationToken = default)
        {
            CallCount++;
            OriginalCreateCount++;
            return Task.FromResult(Result<PreInvoiceDto>.Success(new PreInvoiceDto { Number = 1 }));
        }

        public Task<Result<PreInvoiceDto>> CreateFromWebAsync(CreatePreInvoiceCommand command, CancellationToken cancellationToken = default)
        {
            CallCount++;
            WebCreateCount++;
            return Task.FromResult(Result<PreInvoiceDto>.Success(new PreInvoiceDto { Number = 1 }));
        }

        public Task<Result<PreInvoiceDto>> UpdateAsync(int number, CreatePreInvoiceCommand command, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(Result<PreInvoiceDto>.Success(new PreInvoiceDto { Number = number }));
        }

        public Task<Result<PreInvoiceDto>> CloseAsync(int number, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(Result<PreInvoiceDto>.Success(new PreInvoiceDto { Number = number, Status = "closed" }));
        }

        public Task<PreInvoiceDto?> GetByNumberAsync(int number, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult<PreInvoiceDto?>(new PreInvoiceDto { Number = number });
        }

        public Task<PagedResult<PreInvoiceSummaryDto>> GetPagedAsync(string? search, int page, int pageSize, bool onlyOpen = false, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(new PagedResult<PreInvoiceSummaryDto>([], page, pageSize, 0, 0));
        }

        public Task<PagedResult<PreInvoiceHistorySummaryDto>> GetHistoryAsync(PreInvoiceHistoryQuery query, int page, int pageSize, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(new PagedResult<PreInvoiceHistorySummaryDto>([], page, pageSize, 0, 0));
        }

        public Task<PreInvoiceHistoryDto?> GetHistoryInvoiceAsync(string invoiceNumber, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult<PreInvoiceHistoryDto?>(new PreInvoiceHistoryDto { InvoiceNumber = invoiceNumber });
        }
    }

    private sealed class MemoryEmployeesQueries : IEmployeesQueries
    {
        public Task<PagedResult<EmployeeResponse>> GetAllEmployeesAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<EmployeeResponse>(
                [new EmployeeResponse { codEmp = 5, nomEmp = " Mechanic ", sueEmp = 1000, cedEmp = "private" },
                    new EmployeeResponse { codEmp = 6, nomEmp = "Inactive", nulo = 1 }], page, pageSize, 102, 2));

        public Task<bool> DeleteEmployeesAsync(int EmployeeId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Employee administration is outside pre-invoice access.");

        public Task<EmployeeResponse?> GetEmployeeByIdAsync(int EmployeeId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Employee administration is outside pre-invoice access.");
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan elapsed) => _now += elapsed;
    }

    // This adapter performs no SQL operations. All authentication writes in these tests are in memory.
    private sealed class MemoryRepository : IAuthenticationRepository
    {
        public AuthenticationAccount Account { get; set; } = new()
        {
            EmployeeCode = 5, Username = "operator", DisplayName = "Operator",
            PasswordHash = new CredentialHasher().Hash("current password"), SecurityVersion = Guid.NewGuid(), RowVersion = [1]
        };
        public IReadOnlyList<AccessGrant> Permissions { get; set; } = [];
        public List<string> Events { get; } = [];
        public bool Unavailable { get; set; }
        public Task<AuthenticationAccount?> FindByUsernameAsync(string username, CancellationToken cancellationToken) =>
            Task.FromResult<AuthenticationAccount?>(username == Account.Username ? Account : null);
        public Task<AuthenticationAccount?> FindByIdAsync(int employeeCode, CancellationToken cancellationToken)
        {
            if (Unavailable) throw new DatabaseUnavailableException("Unavailable", new InvalidOperationException());
            return Task.FromResult<AuthenticationAccount?>(employeeCode == Account.EmployeeCode ? Account : null);
        }
        public Task<IReadOnlyList<AccessGrant>> GetPermissionsAsync(int employeeCode, CancellationToken cancellationToken) => Task.FromResult(Permissions);
        public Task<bool> ChangePasswordAsync(AuthenticationAccount account, string hash, string? address, CancellationToken cancellationToken)
        {
            if (account.SecurityVersion != Account.SecurityVersion) return Task.FromResult(false);
            Account = Account with { PasswordHash = hash, MustChangePassword = false, SecurityVersion = Guid.NewGuid() };
            Events.Add("PasswordChanged"); return Task.FromResult(true);
        }
        public Task RevokeSessionsAsync(int employeeCode, string? address, CancellationToken cancellationToken)
        {
            Account = Account with { SecurityVersion = Guid.NewGuid() }; return Task.CompletedTask;
        }
        public Task AuditAsync(int? employeeCode, string eventName, string? address, CancellationToken cancellationToken)
        {
            Events.Add(eventName); return Task.CompletedTask;
        }
    }
}
