using DukeERP.Application.Modules.Quotes;
using DukeERP.Infrastructure.Modules.Quotes;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>
/// Fija el cálculo de cotizaciones contra datos reales del sistema legacy (dbo.invdbfdetcotizaciones)
/// y el contrato XML que lee dbo.pa_inv_cotizaciones vía T.Item.query(...).
/// </summary>
public sealed class QuoteCalculationTests
{
    private static readonly string[] EncabezadoNodes =
    [
        "Proceso", "Numcot", "Feccot", "Refcot", "Totcot", "Totdes", "Codcli", "Codcon", "Tipcot",
        "Codven", "Vencot", "Totitb", "Nomcli", "Totfle", "Codusu", "Totcos", "Comcot", "Subtot",
        "Dircli", "Telcli", "Sucursal", "Numfac", "Moneda", "Norma0707", "Totgraesp",
    ];

    private static readonly string[] DetalleNodes =
    [
        "Codpro", "Canven", "Preven", "Mondes", "Coduni", "Monitb", "Moncos", "Monimp", "Numord",
        "Pordes", "Conuni", "Contenido", "Despro", "Mongraesp",
    ];

    [Fact]
    public void LineaSinDescuentoCoincideConPantallaLegacy()
    {
        // FILTRO ACEITE HU925/4X MANN: 1 × 445.00 → importe 377.12, ITBIS 67.88, total 445.00.
        var line = QuoteService.CalculateLine(Line(123, 1m, 445m, 0m), Product(123, 1, 300m), false, 1);

        Assert.Equal(377.12m, line.TaxableBase);
        Assert.Equal(0m, line.Discount);
        Assert.Equal(67.88m, line.Tax);
        Assert.Equal(445.00m, line.TaxableBase - line.Discount + line.Tax);
        Assert.Equal(300m, line.UnitCost);
    }

    [Fact]
    public void DescuentoSeAplicaSobreBaseSinItbisComoEnE000003156()
    {
        // E000003156, línea 1: 975 bruto, 5 % → monimp 826.27, mondes 41.31, monitb 141.29.
        var line = QuoteService.CalculateLine(Line(1, 1m, 975m, 5m), Product(1, 1, 0m), false, 1);

        Assert.Equal(826.27m, line.TaxableBase);
        Assert.Equal(41.31m, line.Discount);
        Assert.Equal(141.29m, line.Tax);
    }

    [Fact]
    public void ProductoExentoOClienteSinItbisNoLlevaItbis()
    {
        var exempt = QuoteService.CalculateLine(Line(1, 2m, 100m, 0m), Product(1, 0, 0m), false, 1);
        var noTaxCustomer = QuoteService.CalculateLine(Line(1, 2m, 100m, 0m), Product(1, 1, 0m), true, 1);

        Assert.Equal(200m, exempt.TaxableBase);
        Assert.Equal(0m, exempt.Tax);
        Assert.Equal(200m, noTaxCustomer.TaxableBase);
        Assert.Equal(0m, noTaxCustomer.Tax);
    }

    [Fact]
    public void TotalesYCondicionCreditoSeCalculanComoElLegacy()
    {
        var command = new SaveQuoteCommand
        {
            CustomerId = 15121,
            ConditionId = 3,
            Lines = [Line(1, 1m, 975m, 5m), Line(2, 1m, 850m, 5m), Line(3, 1m, 1100m, 5m)],
        };
        var quote = QuoteService.BuildQuote(command, References(conditionDays: 30), new DateTime(2026, 10, 2));

        // Mismos totales que E000003156: subtot 2478.81, totdes 123.94, totitb 423.88, totcot 2778.75.
        Assert.Equal(2478.81m, quote.Subtotal);
        Assert.Equal(123.94m, quote.Discount);
        Assert.Equal(423.88m, quote.Tax);
        Assert.Equal(2778.75m, quote.Total);
        Assert.Equal(1, quote.QuoteType);
        Assert.Equal(new DateTime(2026, 11, 1), quote.DueDate);
        Assert.Equal(7, quote.SalespersonId);
        Assert.Equal("CLIENTE PRUEBA", quote.CustomerName);
    }

    [Fact]
    public void XmlIncluyeTodosLosNodosQueLeeElProcedimiento()
    {
        var command = new SaveQuoteCommand
        {
            CustomerId = 15121,
            ConditionId = 1,
            CustomerName = "OTRO NOMBRE",
            Reference = "REF-1",
            Lines = [Line(1, 1m, 445m, 0m)],
        };
        var quote = QuoteService.BuildQuote(command, References(conditionDays: 0), new DateTime(2026, 10, 2));
        var xml = QuoteService.BuildQuoteXml(quote, "MODIFICAR", "E000003161", 5, 1);

        Assert.Equal("Encabezado", xml.Name.LocalName);
        foreach (var node in EncabezadoNodes)
        {
            Assert.True(xml.Element(node) is not null, $"Falta el nodo Encabezado/{node}.");
        }

        var detalle = Assert.Single(xml.Elements("Detalle"));
        foreach (var node in DetalleNodes)
        {
            Assert.True(detalle.Element(node) is not null, $"Falta el nodo Encabezado/Detalle/{node}.");
        }

        Assert.Equal("MODIFICAR", xml.Element("Proceso")!.Value);
        Assert.Equal("E000003161", xml.Element("Numcot")!.Value);
        Assert.Equal("2026-10-02", xml.Element("Feccot")!.Value);
        Assert.Equal("2026-10-02", xml.Element("Vencot")!.Value);
        Assert.Equal("0", xml.Element("Tipcot")!.Value);
        Assert.Equal("OTRO NOMBRE", xml.Element("Nomcli")!.Value);
        Assert.Equal("445.00", xml.Element("Totcot")!.Value);
        Assert.Equal("377.12", detalle.Element("Monimp")!.Value);
        Assert.Equal("67.88", detalle.Element("Monitb")!.Value);
    }

    private static SaveQuoteLineCommand Line(int productId, decimal quantity, decimal price, decimal discountPercent) =>
        new() { ProductId = productId, Quantity = quantity, UnitPrice = price, DiscountPercent = discountPercent };

    private static QuoteService.QuoteProductRow Product(int productId, int isTaxable, decimal cost) =>
        new(productId, $"PRODUCTO {productId}", 1, isTaxable, cost);

    private static QuoteService.QuoteReferences References(int conditionDays) =>
        new(
            new QuoteService.QuoteCustomerRow(15121, "CLIENTE PRUEBA", "133302667", "", "", 7, false),
            new QuoteService.QuoteConditionRow(conditionDays == 0 ? 1 : 3, conditionDays),
            new Dictionary<int, QuoteService.QuoteProductRow>
            {
                [1] = Product(1, 1, 10m),
                [2] = Product(2, 1, 10m),
                [3] = Product(3, 1, 10m),
            });
}
