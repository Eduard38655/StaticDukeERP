using System.Net;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class BanksControllerTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public void FeatureQueriesAreExposedUnderBanks()
    {
        var endpoints = factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .ToArray();

        (string Route, string Method)[] routes =
        [
            ("api/banks/reconciliation", "GET"),
            ("api/banks/reconciliation/{reconciliationId:int}", "GET"),
            ("api/banks/initial-balances", "GET"),
            ("api/banks/initial-balances/{accountId:int}", "GET"),
            ("api/banks/credit-notes", "GET"),
            ("api/banks/credit-notes/{noteId}", "GET"),
            ("api/banks/check-requests", "GET"),
            ("api/banks/check-requests/{requestId}/details", "GET"),
            ("api/banks/checks", "GET")
        ];

        foreach (var (route, method) in routes)
        {
            Assert.Contains(endpoints, endpoint =>
                endpoint.RoutePattern.RawText == route &&
                endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains(method) == true);
        }
    }

    [Fact]
    public async Task AnonymousBankFeatureReadsAreRejectedBeforeSql()
    {
        using var client = factory.CreateClient();
        string[] paths =
        [
            "/api/banks/reconciliation",
            "/api/banks/reconciliation/25",
            "/api/banks/initial-balances",
            "/api/banks/initial-balances/25",
            "/api/banks/credit-notes",
            "/api/banks/credit-notes/NC00000001",
            "/api/banks/check-requests",
            "/api/banks/check-requests/SOL000001/details",
            "/api/banks/checks"
        ];

        foreach (var path in paths)
        {
            var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }
}
