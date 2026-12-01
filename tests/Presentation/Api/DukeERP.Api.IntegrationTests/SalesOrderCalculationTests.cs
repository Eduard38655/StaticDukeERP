using DukeERP.Application.Modules.SalesOrders;
using DukeERP.Infrastructure.Modules.SalesOrders;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>
/// Fija el cálculo de pedidos contra datos reales del sistema legacy, las validaciones de
/// cabecera/líneas y el contrato XML que lee dbo.pa_inv_pedidos vía T.Item.query(...).
/// </summary>
public sealed class SalesOrderCalculationTests
{
    // Nodos que pa_inv_pedidos lee del Encabezado (INSERT/UPDATE de invdbfpedidos).
    private static readonly string[] EncabezadoNodes =
    [
        "Proceso", "Numped", "Fecped", "Refped", "Totped", "Totdes", "Codcli", "Codcon", "Tipped",
        "Codven", "Venped", "Totitb", "Nomcli", "Totfle", "Codusu", "Totcos", "Comped", "Subtot",
        "Estped", "Sucursal", "Recibidoen", "Puid", "Codrut",
    ];

    // Nodos que pa_inv_pedidos lee de Encabezado/Detalle (INSERT de invdbfdetpedidos).
    private static readonly string[] DetalleNodes =
    [
        "Codpro", "Canven", "Preven", "Mondes", "Coduni", "Monitb", "Moncos", "Monimp", "Numord",
        "Pordes", "Conuni", "Contenido", "Canent",
    ];

    [Fact]
    public void LineaSeparaElItbisIncluidoEnElPrecioComoElPedidoG000000001()
    {
        // CASTROL 10W-30 (G000000001): 4.50 × 215.00 → bruto 967.50, base 819.92, ITBIS 147.58.
        var line = SalesOrderService.CalculateLine(Line(171, 4.5m, 215m, 0m), Product(171, 1, 135.02m), false, 1);

        Assert.Equal(819.92m, line.TaxableBase);
        Assert.Equal(0m, line.Discount);
        Assert.Equal(147.58m, line.Tax);
        Assert.Equal(967.50m, line.TaxableBase - line.Discount + line.Tax);
        Assert.Equal(135.02m, line.UnitCost);
        Assert.Equal(2, line.UnitId);
    }

    [Fact]
    public void TotalDeLaLineaEsExactamenteElPrecioConItbis()
    {
        // Cotizaciones E000003157 y anteriores: 1 × 395.00 → base 334.75, ITBIS 60.25 (base × 18 % daría 60.26).
        var line = SalesOrderService.CalculateLine(Line(1, 1m, 395m, 0m), Product(1, 1, 0m), false, 1);

        Assert.Equal(334.75m, line.TaxableBase);
        Assert.Equal(60.25m, line.Tax);
        Assert.Equal(395.00m, line.TaxableBase - line.Discount + line.Tax);
    }

    [Fact]
    public void DescuentoSeAplicaSobreLaBaseSinItbis()
    {
        // Cotización E000003156: 1 × 1100.00 con 5 % → base 932.20, desc. 46.61, ITBIS 159.41.
        var line = SalesOrderService.CalculateLine(Line(1, 1m, 1100m, 5m), Product(1, 1, 0m), false, 1);

        Assert.Equal(932.20m, line.TaxableBase);
        Assert.Equal(46.61m, line.Discount);
        Assert.Equal(159.41m, line.Tax);

        // Cotización E000003050: 7 × 365.00 con 25 % → base 2165.25, desc. 541.31, ITBIS 292.31.
        var discounted = SalesOrderService.CalculateLine(Line(1, 7m, 365m, 25m), Product(1, 1, 0m), false, 1);

        Assert.Equal(2165.25m, discounted.TaxableBase);
        Assert.Equal(541.31m, discounted.Discount);
        Assert.Equal(292.31m, discounted.Tax);
    }

    [Fact]
    public void ProductoExentoOClienteSinItbisNoLlevanItbis()
    {
        var exempt = SalesOrderService.CalculateLine(Line(1, 2m, 100m, 0m), Product(1, 0, 0m), false, 1);
        var noTaxCustomer = SalesOrderService.CalculateLine(Line(1, 2m, 100m, 0m), Product(1, 1, 0m), true, 1);

        Assert.Equal(200m, exempt.TaxableBase);
        Assert.Equal(0m, exempt.Tax);
        Assert.Equal(200m, noTaxCustomer.TaxableBase);
        Assert.Equal(0m, noTaxCustomer.Tax);
    }

    [Fact]
    public void TotalesCoincidenConElPedidoLegacyG000000001()
    {
        var command = new SaveSalesOrderCommand
        {
            CustomerId = 23216,
            ConditionId = 1,
            Lines = [Line(171, 4.5m, 215m, 0m), Line(1, 10m, 240m, 0m), Line(2148, 5m, 235m, 0m)],
        };

        var order = SalesOrderService.BuildSalesOrder(command, References(conditionDays: 0), new DateTime(2026, 10, 2));

        // invdbfpedidos G000000001: subtot 3849.58, totitb 692.92, totped 4542.50.
        Assert.Equal(3849.58m, order.Subtotal);
        Assert.Equal(0m, order.Discount);
        Assert.Equal(692.92m, order.Tax);
        Assert.Equal(4542.50m, order.Total);
        Assert.Equal(0, order.OrderType);
        Assert.Equal(new DateTime(2026, 10, 2), order.DueDate);
        Assert.Equal([1, 2, 3], order.Lines.Select(line => line.Order));
    }

    [Fact]
    public void CondicionCreditoCalculaVencimientoYTipoDePedido()
    {
        var command = new SaveSalesOrderCommand
        {
            Date = new DateTime(2026, 10, 2, 15, 30, 0),
            CustomerId = 23216,
            ConditionId = 3,
            Lines = [Line(1, 1m, 240m, 0m)],
        };

        var order = SalesOrderService.BuildSalesOrder(command, References(conditionDays: 30), new DateTime(2026, 1, 1));

        Assert.Equal(new DateTime(2026, 10, 2), order.Date);
        Assert.Equal(new DateTime(2026, 11, 1), order.DueDate);
        Assert.Equal(1, order.OrderType);
        Assert.Equal(7, order.SalespersonId);
        Assert.Equal(4, order.RouteId);
        Assert.Equal("CLIENTE PRUEBA", order.CustomerName);
        Assert.Equal(123.55m, order.TotalCost);
    }

    [Fact]
    public void XmlIncluyeTodosLosNodosQueLeeElProcedimiento()
    {
        var command = new SaveSalesOrderCommand
        {
            CustomerId = 23216,
            ConditionId = 1,
            CustomerName = "OTRO NOMBRE",
            Reference = "REF-1",
            Comment = "Entregar en la mañana",
            Lines = [Line(171, 4.5m, 215m, 0m)],
        };
        var order = SalesOrderService.BuildSalesOrder(command, References(conditionDays: 0), new DateTime(2026, 10, 2));
        var xml = SalesOrderService.BuildSalesOrderXml(order, "INSERTAR", string.Empty, 5, 1);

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

        Assert.Equal("INSERTAR", xml.Element("Proceso")!.Value);
        Assert.Equal(string.Empty, xml.Element("Numped")!.Value);
        Assert.Equal("2026-10-02", xml.Element("Fecped")!.Value);
        Assert.Equal("2026-10-02", xml.Element("Venped")!.Value);
        Assert.Equal("0", xml.Element("Tipped")!.Value);
        Assert.Equal("OTRO NOMBRE", xml.Element("Nomcli")!.Value);
        Assert.Equal("REF-1", xml.Element("Refped")!.Value);
        Assert.Equal("Entregar en la mañana", xml.Element("Comped")!.Value);
        Assert.Equal(string.Empty, xml.Element("Estped")!.Value);
        Assert.Equal("1", xml.Element("Sucursal")!.Value);
        Assert.Equal("5", xml.Element("Codusu")!.Value);
        Assert.Equal("7", xml.Element("Codven")!.Value);
        Assert.Equal("4", xml.Element("Codrut")!.Value);
        Assert.Equal("967.50", xml.Element("Totped")!.Value);
        Assert.Equal("4.50", detalle.Element("Canven")!.Value);
        Assert.Equal("819.92", detalle.Element("Monimp")!.Value);
        Assert.Equal("147.58", detalle.Element("Monitb")!.Value);
        Assert.Equal("2", detalle.Element("Coduni")!.Value);
        Assert.Equal("0", detalle.Element("Canent")!.Value);
    }

    [Fact]
    public void XmlDeModificacionLlevaElNumeroDelPedido()
    {
        var command = new SaveSalesOrderCommand { CustomerId = 23216, ConditionId = 1, Lines = [Line(1, 1m, 240m, 0m)] };
        var order = SalesOrderService.BuildSalesOrder(command, References(conditionDays: 0), new DateTime(2026, 10, 2));
        var xml = SalesOrderService.BuildSalesOrderXml(order, "MODIFICAR", "G000000002", 5, 2);

        Assert.Equal("MODIFICAR", xml.Element("Proceso")!.Value);
        Assert.Equal("G000000002", xml.Element("Numped")!.Value);
        Assert.Equal("2", xml.Element("Sucursal")!.Value);
    }

    public static TheoryData<SaveSalesOrderCommand, string> InvalidCommands => new()
    {
        { new SaveSalesOrderCommand { ConditionId = 1, Lines = [Line(1, 1m, 1m, 0m)] }, "SalesOrder.CustomerRequired" },
        { new SaveSalesOrderCommand { CustomerId = 1, Lines = [Line(1, 1m, 1m, 0m)] }, "SalesOrder.ConditionRequired" },
        { new SaveSalesOrderCommand { CustomerId = 1, ConditionId = 1 }, "SalesOrder.LinesRequired" },
        { new SaveSalesOrderCommand { CustomerId = 1, ConditionId = 1, Reference = new string('R', 16), Lines = [Line(1, 1m, 1m, 0m)] }, "SalesOrder.InvalidHeader" },
        { new SaveSalesOrderCommand { CustomerId = 1, ConditionId = 1, Comment = new string('C', 201), Lines = [Line(1, 1m, 1m, 0m)] }, "SalesOrder.InvalidHeader" },
        { new SaveSalesOrderCommand { CustomerId = 1, ConditionId = 1, CustomerName = new string('N', 101), Lines = [Line(1, 1m, 1m, 0m)] }, "SalesOrder.InvalidHeader" },
        { new SaveSalesOrderCommand { CustomerId = 1, ConditionId = 1, Lines = [Line(1, 0m, 1m, 0m)] }, "SalesOrder.InvalidLine" },
        { new SaveSalesOrderCommand { CustomerId = 1, ConditionId = 1, Lines = [Line(1, 1m, -1m, 0m)] }, "SalesOrder.InvalidLine" },
        { new SaveSalesOrderCommand { CustomerId = 1, ConditionId = 1, Lines = [Line(1, 1m, 1m, 101m)] }, "SalesOrder.InvalidLine" },
        { new SaveSalesOrderCommand { CustomerId = 1, ConditionId = 1, Lines = [Line(1, 1m, 1m, 0m), Line(1, 2m, 1m, 0m)] }, "SalesOrder.InvalidLine" },
    };

    [Theory]
    [MemberData(nameof(InvalidCommands))]
    public void ValidacionRechazaPedidosIncompletosOInvalidos(SaveSalesOrderCommand command, string expectedCode)
    {
        var error = SalesOrderService.Validate(command);

        Assert.NotNull(error);
        Assert.Equal(expectedCode, error.Code);
    }

    [Fact]
    public void ValidacionAceptaUnPedidoCompleto()
    {
        var command = new SaveSalesOrderCommand
        {
            CustomerId = 46985,
            ConditionId = 1,
            Reference = new string('R', 15),
            Comment = new string('C', 200),
            Lines = [Line(1, 1m, 0m, 100m), Line(2, 0.5m, 10m, 0m)],
        };

        Assert.Null(SalesOrderService.Validate(command));
    }

    [Theory]
    [InlineData("codigo", "c.codcli")]
    [InlineData("rnc", "c.rnccli")]
    [InlineData("telefono", "c.celcli")]
    [InlineData("nombre", "c.nomcli")]
    [InlineData(null, "c.nomcli")]
    [InlineData("desconocido", "c.nomcli")]
    public void FiltroDeClientesUsaLaColumnaDelBuscarPor(string? searchBy, string expectedColumn)
    {
        var filter = SalesOrderService.BuildCustomerFilter(searchBy);

        Assert.Contains(expectedColumn, filter, StringComparison.Ordinal);
        Assert.Contains("@Search", filter, StringComparison.Ordinal);
    }

    private static SaveSalesOrderLineCommand Line(int productId, decimal quantity, decimal price, decimal discountPercent) =>
        new() { ProductId = productId, Quantity = quantity, UnitPrice = price, DiscountPercent = discountPercent };

    private static SalesOrderService.SalesOrderProductRow Product(int productId, int isTaxable, decimal cost) =>
        new(productId, productId == 171 ? 2 : 1, isTaxable, cost);

    private static SalesOrderService.SalesOrderReferences References(int conditionDays) =>
        new(
            new SalesOrderService.SalesOrderCustomerRow(23216, "CLIENTE PRUEBA", 7, 4, false),
            new SalesOrderService.SalesOrderConditionRow(conditionDays == 0 ? 1 : 3, conditionDays),
            new Dictionary<int, SalesOrderService.SalesOrderProductRow>
            {
                [1] = Product(1, 1, 123.55m),
                [171] = Product(171, 1, 135.02m),
                [2148] = Product(2148, 1, 89.03m),
            });
}
