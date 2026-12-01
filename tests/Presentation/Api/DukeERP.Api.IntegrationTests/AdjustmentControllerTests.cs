using System.Net;
using System.Net.Http.Json;
using DukeERP.Application.Modules.InventoryAdjustments;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class AdjustmentControllerTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public void ModuleExposesPlannedRoutes()
    {
        using var client = factory.CreateClient();
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToArray();
        (string Route, string Method)[] routes =
        [
            ("api/inventory/adjustments/options", "GET"), ("api/inventory/adjustments/products", "GET"),
            ("api/inventory/adjustments/products/{id:int}/units", "GET"), ("api/inventory/adjustments", "GET"),
            ("api/inventory/adjustments/{number}", "GET"), ("api/inventory/adjustments", "POST"),
            ("api/inventory/adjustments/{number}/cancel", "POST")
        ];
        foreach (var (route, method) in routes)
            Assert.Contains(endpoints, endpoint => endpoint.RoutePattern.RawText == route &&
                endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains(method) == true);
    }

    [Fact]
    public async Task AnonymousCreateIsRejectedBeforeSql()
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/inventory/adjustments", new CreateAdjustmentCommand());
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("SessionRequired", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnonymousCancellationIsRejectedBeforeSql()
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/inventory/adjustments/H000003762/cancel",
            new CancelAdjustmentCommand { Date = new DateTime(2026, 10, 2), Reason = "Corrección" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
