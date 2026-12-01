using System.Xml.Linq;
using DukeERP.Application.Modules.Invoices;
using DukeERP.Infrastructure.Modules.Invoices;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>
/// dbo.pa_inv_ventas_villa_lubri lee cada nodo del XML vía T.Item.query('NodoX') sin validar su
/// ausencia: si falta un nodo que el proc espera, el valor llega NULL y la inserción en una
/// columna NOT NULL revierte toda la transacción (factura + inventario + CxC). Este test fija,
/// nodo por nodo, el contrato exacto que InvoiceService.BuildDetalleXml debe producir, tal como
/// se documentó leyendo la definición del procedimiento (T.Item.query(...) bajo 'Encabezado',
/// 'Encabezado/Detalle').
/// </summary>
public sealed class InvoiceXmlBuilderTests
{
    // Todo nodo bajo <Encabezado> que el procedimiento lee directamente (excluye los que solo
    // aparecen bajo Encabezado/Detalle o Encabezado/DetalleVoucher, listados aparte).
    private static readonly string[] EncabezadoNodes =
    [
        "Numfac", "Fecfac", "Reffac", "Tipo_ncf", "Proceso", "Nomcli", "Rnccli", "Numcot", "Numped",
        "Codcli", "Codusu", "Codven", "Sucursal", "Moneda", "Codalm", "Tipfac", "Numvou", "Prefactura",
        "Totfac", "Totvou", "Totdes", "Codcon", "Venfac", "Totitb", "Totefe", "Totche", "Tottar",
        "Totfle", "Totcos", "Comfac", "Subtot", "Notpag", "Faccob", "Medpon", "Totdev", "Totade",
        "Venlub", "Numpla", "Totcam", "Emacli", "Telcli", "Desveh", "Kmscam", "Tiecam", "Emp001",
        "Emp002", "Emp003", "Codanu", "Concepto", "Factura", "Creaut", "Cerrado", "Cancuo", "Devuelta",
        "Totret", "Faccer", "Codrut", "Codtrans", "Dircli", "Numorden", "Pascos", "Totgra2",
        "Totgraesp", "Totgra", "Totexe", "Tottra", "Fechacobro", "Contraentrega", "Tasa",
        "Referencia_proceso", "Numdep", "Totcom", "Numcaj", "Producto_despacho", "Notre1", "Notre2",
        "Notre3",
    ];

    // Todo nodo bajo <Encabezado><Detalle> que el procedimiento lee para cada línea. Incluye
    // Cantidad/Precio/Tasa_itbis: pa_inv_ventas_villa_lubri le pasa este mismo XML completo a
    // dbo.pa_inv_registros (para rebajar inventario), que lee las líneas con esos nombres en vez de
    // Canven/Preven/Tasitb — sin ellos, pa_inv_registros recibía NULL para cada línea.
    private static readonly string[] DetalleNodes =
    [
        "Codpro", "Canven", "Preven", "Mondes", "Coduni", "Monitb", "Moncos", "Monimp", "Numord",
        "Pordes", "Candev", "Itbpro", "Despro", "Codven", "Contenido", "Cosdev", "Mongraesp", "Conuni",
        "Moncom", "Tasitb", "Cantidad", "Precio", "Tasa_itbis", "Nota1", "Nota2", "Nota3", "Nota4",
        "Nota5", "Nota6", "Moncar", "Cancon",
    ];

    [Fact]
    public void BuildDetalleXmlIncluyeTodosLosNodosDeEncabezadoQueLeeElProcedimiento()
    {
        var xml = InvoiceService.BuildDetalleXml(CreateContext());

        Assert.Equal("Encabezado", xml.Name.LocalName);
        foreach (var nodeName in EncabezadoNodes)
        {
            Assert.True(
                xml.Element(nodeName) is not null,
                $"Falta el nodo <{nodeName}> bajo <Encabezado>, requerido por pa_inv_ventas_villa_lubri.");
        }
    }

    [Fact]
    public void BuildDetalleXmlIncluyeUnNodoDetallePorLineaConTodosLosCamposRequeridos()
    {
        var context = CreateContext();
        var xml = InvoiceService.BuildDetalleXml(context);

        var detailElements = xml.Elements("Detalle").ToArray();
        Assert.Equal(context.Lines.Count, detailElements.Length);

        foreach (var detail in detailElements)
        {
            foreach (var nodeName in DetalleNodes)
            {
                Assert.True(
                    detail.Element(nodeName) is not null,
                    $"Falta el nodo <{nodeName}> bajo <Encabezado><Detalle>, requerido por pa_inv_ventas_villa_lubri.");
            }
        }
    }

    [Fact]
    public void BuildDetalleXmlMapeaLosCamposClaveDeNegocioCorrectamente()
    {
        var xml = InvoiceService.BuildDetalleXml(CreateContext());

        Assert.Equal("55", xml.Element("Prefactura")!.Value);
        Assert.Equal("31", xml.Element("Tipo_ncf")!.Value);
        Assert.Equal("INSERTAR", xml.Element("Proceso")!.Value);
        Assert.Equal("1", xml.Element("Venlub")!.Value);
        Assert.Equal("1", xml.Element("Moneda")!.Value);
        Assert.Equal("1", xml.Element("Codalm")!.Value);
        Assert.Equal("0", xml.Element("Tipfac")!.Value);
        Assert.Equal("1", xml.Element("Codcon")!.Value); // 0 = contado => Codcon 1
        Assert.Equal("40125200003", xml.Element("Rnccli")!.Value);
        Assert.Equal("2360.00", xml.Element("Totfac")!.Value);
        Assert.Equal("2000.00", xml.Element("Totefe")!.Value);
        Assert.Equal("360.00", xml.Element("Tottar")!.Value);
        Assert.Equal("0.00", xml.Element("Totche")!.Value);

        var lines = xml.Elements("Detalle").ToArray();
        Assert.Equal(2, lines.Length);
        Assert.Equal("1", lines[0].Element("Itbpro")!.Value);
        Assert.Equal("18.00", lines[0].Element("Tasitb")!.Value);
        Assert.Equal("0", lines[1].Element("Itbpro")!.Value);
        Assert.Equal("0.00", lines[1].Element("Tasitb")!.Value);
    }

    [Fact]
    public void BuildDetalleXmlFacturaACreditoUsaCodconTresYFechaDeVencimiento()
    {
        var context = CreateContext() with
        {
            Command = CreateContext().Command with { InvoiceKind = 1 },
            DueDate = new DateTime(2026, 10, 15),
        };

        var xml = InvoiceService.BuildDetalleXml(context);

        Assert.Equal("3", xml.Element("Codcon")!.Value);
        Assert.Equal("1", xml.Element("Tipfac")!.Value);
        Assert.Equal("2026-10-15", xml.Element("Venfac")!.Value);
    }

    /// <summary>
    /// La pantalla de Facturación puede facturar sin partir de una pre-factura (InvoiceService.CreateAsync
    /// arma un PreInvoiceHeaderRow con Number=0 en ese caso). El proc trata Prefactura=0 como "no marcar
    /// ninguna pre-factura", así que el contrato XML debe seguir siendo válido con ese valor.
    /// </summary>
    [Fact]
    public void BuildDetalleXmlFacturaDesdeCeroUsaPrefacturaCero()
    {
        var context = CreateContext() with
        {
            PreInvoice = CreateContext().PreInvoice with { Number = 0 },
        };

        var xml = InvoiceService.BuildDetalleXml(context);

        Assert.Equal("0", xml.Element("Prefactura")!.Value);
        foreach (var nodeName in EncabezadoNodes)
        {
            Assert.True(
                xml.Element(nodeName) is not null,
                $"Falta el nodo <{nodeName}> bajo <Encabezado> al facturar desde cero.");
        }
    }

    private static InvoiceService.InvoiceXmlContext CreateContext()
    {
        var command = new CreateInvoiceCommand
        {
            PreInvoiceNumber = 55,
            NcfType = "31",
            InvoiceKind = 0,
            SalespersonId = 36,
            Payments =
            [
                new InvoicePaymentInput { Method = "Efectivo", Amount = 2000m },
                new InvoicePaymentInput { Method = "Tarjeta", Amount = 360m },
            ],
        };

        var header = new InvoiceService.PreInvoiceHeaderRow(
            Number: 55,
            ClientName: "TALLER EJEMPLO SRL",
            ClientTaxId: "40125200003",
            ClientId: 100,
            Total: 2360m,
            Discount: 0m,
            Tax: 360m,
            Subtotal: 2000m,
            Comment: "Cambio de aceite",
            Plate: "A123456",
            VehicleDescription: "TOYOTA COROLLA 2020",
            NextChangeMileage: 45000m,
            NextChangeDate: new DateTime(2027, 1, 1),
            Employee1Id: 7,
            Employee2Id: 0,
            Employee3Id: 0,
            IsEditable: true);

        var lines = new List<InvoiceService.PreInvoiceDetailRow>
        {
            new(
                ProductId: 10,
                Quantity: 1m,
                UnitPrice: 1888.89m,
                Discount: 0m,
                UnitId: 1,
                Tax: 340m,
                Cost: 900m,
                TaxableBase: 1888.89m,
                Order: 1,
                DiscountPercent: 0m,
                IsTaxable: 1,
                Description: "ACEITE 5W30",
                Content: 1m),
            new(
                ProductId: 20,
                Quantity: 1m,
                UnitPrice: 131.11m,
                Discount: 0m,
                UnitId: 1,
                Tax: 0m,
                Cost: 50m,
                TaxableBase: 131.11m,
                Order: 2,
                DiscountPercent: 0m,
                IsTaxable: 0,
                Description: "MANO DE OBRA (EXENTO)",
                Content: 1m),
        };

        var client = new InvoiceService.ClientRow("CALLE FALSA 123", "8095551234");

        return new InvoiceService.InvoiceXmlContext(
            Command: command,
            PreInvoice: header,
            Lines: lines,
            NormalizedRnc: "40125200003",
            SalespersonName: "EMPLEADO DE PRUEBA",
            Client: client,
            Branch: 1,
            UserId: 1,
            TotalGravado: 1888.89m,
            TotalExento: 131.11m,
            TotalCost: 950m,
            CashAmount: 2000m,
            CardAmount: 360m,
            CheckAmount: 0m,
            InvoiceDate: new DateTime(2026, 9, 12),
            DueDate: new DateTime(2026, 9, 12));
    }
}
