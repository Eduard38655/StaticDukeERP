using System.Reflection;
using DukeERP.Api.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class NcfEndpointContractTests
{
    [Fact]
    public void NcfRoutesMatchTheWebClientContracts()
    {
        Assert.Equal("api", typeof(NcfController).GetCustomAttribute<RouteAttribute>()?.Template);
        Assert.Equal("tax/sequences", RouteFor(nameof(NcfController.GetSequences)));
        Assert.Equal("tax/sequences", RouteFor(nameof(NcfController.CreateSequence)));
        Assert.Equal("ncf/registros", RouteFor(nameof(NcfController.GetRecords)));
        Assert.Equal("tax/reports/606", RouteFor(nameof(NcfController.GetReport606)));
        Assert.Equal("tax/reports/607", RouteFor(nameof(NcfController.GetReport607)));
        Assert.Equal("tax/reports/608", RouteFor(nameof(NcfController.GetReport608)));
        Assert.Equal("tax/electronic-documents", RouteFor(nameof(NcfController.GetElectronicDocuments)));
        Assert.Equal("tax/electronic-documents/{trackId}", RouteFor(nameof(NcfController.GetElectronicDocumentByTrackId)));
    }

    private static string? RouteFor(string actionName)
    {
        var action = typeof(NcfController).GetMethod(actionName);
        return action?.GetCustomAttribute<HttpMethodAttribute>()?.Template;
    }
}
