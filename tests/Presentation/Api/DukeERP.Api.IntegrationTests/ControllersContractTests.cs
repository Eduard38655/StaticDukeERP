using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class ControllersContractTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;
    private readonly WebApplicationFactory<Program> _factory;

    public ControllersContractTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task HealthLiveConservaContrato()
    {
        var response = await _client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

    }

    [Fact]
    public async Task SystemInfoConservaContrato()
    {
        var response = await _client.GetAsync("/api/system/info");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

    }

    [Fact]
    public async Task ContextoSinCabecerasDevuelveProblemDetails()
    {
        var response = await _client.GetAsync("/api/platform/context");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        Assert.Equal("SessionRequired", body?.Title);
        Assert.False(string.IsNullOrWhiteSpace(body?.TraceId));
    }

    [Fact]
    public async Task ControladoresExponeRutasPublicas()
    {
        var getRoutes = new[]
        {
            "/health/live", "/api/system/info", "/api/platform/context", "/api/platform/configuration",
            "/api/platform/permissions", "/api/platform/audit", "/api/platform/messages", "/api/accounting/accounts",
            "/api/accounting/entry-types", "/api/accounting/periods", "/api/accounting/journal-entries",
            "/employees/users", "/api/customers/obtener-customers", "/api/inventario/obtener-items", "/api/whereHouse",
            "/api/modelos", "/api/colores", "/api/tipos-anulacion", "/api/vehiculos",
            "/api/vehiculos/mantenimientos/aceites", "/api/vehiculos/mantenimientos/aceites/productos", "/api/vehiculos/ciclos-cambio",
            "/api/suplidores", "/api/suplidores/catalogos", "/api/pre-invoices", "/api/invoices",
            "/api/invoices/A000000001/print",
            "/api/quotes", "/api/quotes/next-number", "/api/quotes/formats", "/api/quotes/E000000001",
        };
        foreach (var route in getRoutes)
        {
            var response = await _client.GetAsync(route);
            Assert.True(
                response.StatusCode is not HttpStatusCode.NotFound and not HttpStatusCode.MethodNotAllowed,
                $"La ruta GET '{route}' devolvió {(int)response.StatusCode} ({response.StatusCode}).");
        }

        var postRoutes = new[]
        {
            "/api/users/login", "/api/accounting/journal-entries", "/api/accounting/fiscal-closes",
            "/api/inventario/guardar-item", "/api/pre-invoices", "/api/invoices", "/api/invoices/from-pre-invoice", "/api/quotes", "/api/quotes/E000000001/cancel",
        };
        foreach (var route in postRoutes)
        {
            var response = await _client.PostAsJsonAsync(route, new { });
            Assert.True(
                response.StatusCode is not HttpStatusCode.NotFound and not HttpStatusCode.MethodNotAllowed,
                $"La ruta POST '{route}' devolvió {(int)response.StatusCode} ({response.StatusCode}).");
        }
    }

    [Fact]
    public void WhereHouseExposesCrudOperations()
    {
        var endpoints = _factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .ToArray();

        AssertRoute(endpoints, "api/whereHouse", HttpMethods.Get);
        AssertRoute(endpoints, "api/whereHouse", HttpMethods.Post);
        AssertRoute(endpoints, "api/whereHouse/{almacenId:int}", HttpMethods.Get);
        AssertRoute(endpoints, "api/whereHouse/{almacenId:int}", HttpMethods.Put);
        AssertRoute(endpoints, "api/whereHouse/{almacenId:int}", HttpMethods.Delete);
    }

    [Fact]
    public void CatalogosVehiculosExponeCrudOperations()
    {
        var endpoints = _factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .ToArray();

        AssertCrudRoutes(endpoints, "api/modelos", "modeloId");
        AssertCrudRoutes(endpoints, "api/marcas-vehiculos", "marcaId");
        AssertCrudRoutes(endpoints, "api/colores", "colorId");
        AssertCrudRoutes(endpoints, "api/tipos-anulacion", "codigo");
        AssertCrudRoutes(endpoints, "api/vehiculos", "vehicleId");
        AssertCrudRoutes(endpoints, "api/vehiculos/ciclos-cambio", "cycleId");
        AssertCrudRoutes(endpoints, "api/suplidores", "supplierId");
        AssertRoute(endpoints, "api/customers/catalogs", HttpMethods.Get);
        AssertRoute(endpoints, "api/customers/insert-customer", HttpMethods.Post);
        AssertRoute(endpoints, "api/suplidores/catalogos", HttpMethods.Get);
        AssertRoute(endpoints, "api/vehiculos/mantenimientos/aceites", HttpMethods.Get);
        AssertRoute(endpoints, "api/vehiculos/mantenimientos/aceites", HttpMethods.Post);
        AssertRoute(endpoints, "api/vehiculos/mantenimientos/aceites", HttpMethods.Put);
        AssertRoute(endpoints, "api/vehiculos/mantenimientos/aceites/{codMod:int}/{anio:int}/{anioFin:int}/{codPro:int}/{codDep:int}", HttpMethods.Get);
        AssertRoute(endpoints, "api/vehiculos/mantenimientos/aceites/{codMod:int}/{anio:int}/{anioFin:int}/{codPro:int}/{codDep:int}", HttpMethods.Delete);
    }

    [Fact]
    public void CxpExponeRutasCrudConIdentificadoresCorrectos()
    {
        var endpoints = _factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .ToArray();

        AssertRoute(endpoints, "api/cxp/registros", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/get-registros-by-id/{numreg}", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/compras", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/compras/{numfac}", HttpMethods.Put);
        AssertRoute(endpoints, "api/cxp/compras/{numfac}", HttpMethods.Delete);
        AssertRoute(endpoints, "api/cxp/compras-new", HttpMethods.Post);
        AssertRoute(endpoints, "api/cxp/compras-by-ids/{numfac}", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/compras-by-registro/{numreg}", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/gastos", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/gastos", HttpMethods.Post);
        AssertRoute(endpoints, "api/cxp/gastos/{id:int}", HttpMethods.Put);
        AssertRoute(endpoints, "api/cxp/gastos/{id:int}", HttpMethods.Delete);
        AssertRoute(endpoints, "api/cxp/conceptos", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/conceptos", HttpMethods.Post);
        AssertRoute(endpoints, "api/cxp/conceptos/{id:int}", HttpMethods.Put);
        AssertRoute(endpoints, "api/cxp/conceptos/{id:int}", HttpMethods.Delete);
        AssertRoute(endpoints, "api/cxp/retenciones", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/retenciones", HttpMethods.Post);
        AssertRoute(endpoints, "api/cxp/retenciones/{id:int}", HttpMethods.Put);
        AssertRoute(endpoints, "api/cxp/retenciones/{id:int}", HttpMethods.Delete);
        AssertRoute(endpoints, "api/cxp/egresos", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/facturas", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/notas-debito-credito", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/notas-debito-credito/{numreg}/detalles", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/pagos-adelantados", HttpMethods.Get);
        AssertRoute(endpoints, "api/cxp/pagos-adelantados/{numpag}/detalles", HttpMethods.Get);
    }

    [Fact]
    public void CajaChicaExponeRutasDeGastosYReposiciones()
    {
        var endpoints = _factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .ToArray();

        AssertRoute(endpoints, "api/petty-cash/expenses", HttpMethods.Get);
        AssertRoute(endpoints, "api/petty-cash/expenses/pending-replenishment", HttpMethods.Get);
        AssertRoute(endpoints, "api/petty-cash/expenses", HttpMethods.Post);
        AssertRoute(endpoints, "api/petty-cash/expenses/{numero}", HttpMethods.Put);
        AssertRoute(endpoints, "api/petty-cash/expenses/{numero}/cancel", HttpMethods.Post);
        AssertRoute(endpoints, "api/petty-cash/replenishments", HttpMethods.Get);
        AssertRoute(endpoints, "api/petty-cash/replenishments", HttpMethods.Post);
    }

    [Fact]
    public void BanksExponeCrudDeCatalogosYMovimientos()
    {
        var endpoints = _factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .ToArray();

        AssertRoute(endpoints, "api/banks/get-all-banks", HttpMethods.Get);
        AssertRoute(endpoints, "api/banks/insert-bank", HttpMethods.Post);
        AssertRoute(endpoints, "api/banks/update-bank/{bankId:int}", HttpMethods.Put);
        AssertRoute(endpoints, "api/banks/{bankId:int}", HttpMethods.Delete);
        AssertRoute(endpoints, "api/banks/accounts", HttpMethods.Get);
        AssertRoute(endpoints, "api/banks/insert-account", HttpMethods.Post);
        AssertRoute(endpoints, "api/banks/accounts/{accountId:int}", HttpMethods.Put);
        AssertRoute(endpoints, "api/banks/accounts/{accountId:int}", HttpMethods.Delete);
        AssertRoute(endpoints, "api/banks/account-types", HttpMethods.Get);
        AssertRoute(endpoints, "api/banks/account-types", HttpMethods.Post);
        AssertRoute(endpoints, "api/banks/account-types/{typeId:int}", HttpMethods.Put);
        AssertRoute(endpoints, "api/banks/account-types/{typeId:int}", HttpMethods.Delete);
        AssertRoute(endpoints, "api/banks/registers", HttpMethods.Get);
        AssertRoute(endpoints, "api/banks/currencies", HttpMethods.Get);
        AssertRoute(endpoints, "api/banks/currencies", HttpMethods.Post);
        AssertRoute(endpoints, "api/banks/currencies/{currencyId:int}", HttpMethods.Put);
        AssertRoute(endpoints, "api/banks/currencies/{currencyId:int}", HttpMethods.Delete);
        AssertRoute(endpoints, "api/banks/cards", HttpMethods.Get);
        AssertRoute(endpoints, "api/banks/insert-targeta", HttpMethods.Post);
        AssertRoute(endpoints, "api/banks/cards/{cardId:int}", HttpMethods.Put);
        AssertRoute(endpoints, "api/banks/delete-targeta/{cardsId:int}", HttpMethods.Delete);
    }

    [Fact]
    public void SalesReturnsExposeCreationHistoryPrintAndCancellation()
    {
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToArray();
        AssertRoute(endpoints, "api/sales-returns/invoices", HttpMethods.Get);
        AssertRoute(endpoints, "api/sales-returns/invoices/{number}", HttpMethods.Get);
        AssertRoute(endpoints, "api/sales-returns", HttpMethods.Post);
        AssertRoute(endpoints, "api/sales-returns", HttpMethods.Get);
        AssertRoute(endpoints, "api/sales-returns/{number}/print", HttpMethods.Get);
        AssertRoute(endpoints, "api/sales-returns/{number}/cancel", HttpMethods.Post);
    }

    [Fact]
    public void SalesOrdersExposeRegistrationHistoryCustomerLookupAndCancellation()
    {
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToArray();
        AssertRoute(endpoints, "api/sales-orders", HttpMethods.Get);
        AssertRoute(endpoints, "api/sales-orders", HttpMethods.Post);
        AssertRoute(endpoints, "api/sales-orders/next-number", HttpMethods.Get);
        AssertRoute(endpoints, "api/sales-orders/formats", HttpMethods.Get);
        AssertRoute(endpoints, "api/sales-orders/customers", HttpMethods.Get);
        AssertRoute(endpoints, "api/sales-orders/{number}", HttpMethods.Get);
        AssertRoute(endpoints, "api/sales-orders/{number}", HttpMethods.Put);
        AssertRoute(endpoints, "api/sales-orders/{number}/cancel", HttpMethods.Post);
    }

    private static void AssertCrudRoutes(
        IEnumerable<RouteEndpoint> endpoints,
        string basePattern,
        string idName)
    {
        AssertRoute(endpoints, basePattern, HttpMethods.Get);
        AssertRoute(endpoints, basePattern, HttpMethods.Post);
        AssertRoute(endpoints, $"{basePattern}/{{{idName}:int}}", HttpMethods.Get);
        AssertRoute(endpoints, $"{basePattern}/{{{idName}:int}}", HttpMethods.Put);
        AssertRoute(endpoints, $"{basePattern}/{{{idName}:int}}", HttpMethods.Delete);
    }

    private static void AssertRoute(
        IEnumerable<RouteEndpoint> endpoints,
        string pattern,
        string method)
    {
        Assert.Contains(endpoints, endpoint =>
            endpoint.RoutePattern.RawText == pattern &&
            endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains(method) == true);
    }

    private sealed record HealthResponse(string Status);
    private sealed record SystemInfoResponse(string Name, string Version, string Environment, DateTime UtcTime);
    private sealed record ProblemResponse(string? Title, string? TraceId);
}
