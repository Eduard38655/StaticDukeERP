using DukeERP.Application.Modules.SalesReturns;
using DukeERP.Infrastructure.Modules.SalesReturns;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class SalesReturnXmlTests
{
    [Theory]
    [InlineData(0, "cash", "Totefe", "B0100000001", "04")]
    [InlineData(0, "voucher", "Totvou", "E310000000001", "34")]
    [InlineData(1, "credit", "Totcre", "", "")]
    public void XmlMatchesVerifiedProcedureContract(int kind, string method, string amountNode, string ncf, string ncfType)
    {
        var invoice = new SalesReturnService.InvoiceHeaderRow
        {
            Number = "A000000001", ClientId = 10, SalespersonId = 12, InvoiceKind = kind,
            Ncf = ncf, ClientName = "Cliente & Hijos", Branch = 1, Warehouse = 1, Currency = 1, ExchangeRate = 1
        };
        SalesReturnService.InvoiceLineRow[] lines =
        [new() { Order = 2, ProductId = 20, UnitId = 1, SoldQuantity = 4, UnitPrice = 100,
            Discount = 20, Tax = 68.4m, Taxable = 1, TaxRate = 18, Cost = 200, Description = "Artículo <original>" }];
        var requested = new Dictionary<int, SalesReturnLineInput> { [2] = new(2, 2) };
        var command = new CreateSalesReturnCommand { Date = new DateTime(2026, 10, 2), RefundMethod = method };
        var totals = SalesReturnService.CalculateReturn(lines, requested, true);
        var xml = SalesReturnService.BuildDetailXml(invoice, lines, requested, totals, command, 7, 1);
        Assert.Equal("224.20", xml.Element("Totdev")!.Value);
        Assert.Equal("224.20", xml.Element(amountNode)!.Value);
        Assert.Equal(ncfType, xml.Element("Tipo_ncf")!.Value);
        Assert.Equal(invoice.ClientName, xml.Element("Nomcli")!.Value);
        var detail = Assert.Single(xml.Elements("Detalle"));
        Assert.Equal("2", detail.Element("Numord")!.Value);
        Assert.Equal("2.000000", detail.Element("Candev")!.Value);
        Assert.Equal("2.000000", detail.Element("Cantidad")!.Value);
        Assert.Equal("100.000000", detail.Element("Moncos")!.Value);
        Assert.Equal(lines[0].Description, detail.Element("Despro")!.Value);
        foreach (var name in new[] { "Coduni", "Contenido", "Conuni", "Precio", "Tasa_itbis", "Moncar", "Mondes", "Monimp", "Monitb" })
            Assert.NotNull(detail.Element(name));
    }

    [Fact]
    public void EmptyAccountingDoesNotRequestAJournalEntry()
    {
        var xml = SalesReturnService.BuildAccountingXml([], 7);
        Assert.Equal(string.Empty, xml.Element("Codtip")!.Value);
        Assert.Empty(xml.Elements("Detalle"));
    }
}
