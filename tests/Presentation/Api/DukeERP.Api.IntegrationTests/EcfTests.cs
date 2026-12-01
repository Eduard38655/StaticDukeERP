using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Linq;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Ecf;
using DukeERP.Application.Modules.Users;
using DukeERP.Infrastructure.Modules.Ecf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>
/// Facturación electrónica e-CF: XML por tipo, validación estructural, firma XMLDSig con certificado autofirmado en
/// memoria y API apagada por defecto. Sin SQL real ni ninguna llamada a la DGII (los datos son ficticios).
/// </summary>
public sealed class EcfTests
{
    private static readonly EcfEmisor Emisor = new("101-01010-1", "EMPRESA QA SRL", "Calle QA No. 1, Santiago",
        ["809-000-0000", "809-000-0000"], "qa@ejemplo.com", "NORTE");

    // ---------------- Generación XML ----------------

    [Fact]
    public void E31MatchesLegacyShapeAndOrder()
    {
        var fuente = Fuente("E310000000099", credito: true, items:
        [
            new EcfItem(1, "3224", "CASTROL 25W-60 GALON", 1, 2m, 3, 1890m / 1.18m, 0m, EcfIndicadorFacturacion.Itbis18),
            new EcfItem(2, "1708", "SEMILLAS", 2, 1m, 1, 50.85m, 0m, EcfIndicadorFacturacion.Itbis18),
        ], gravado: 3254.23m, itbis: 585.77m, total: 3840m);
        var xml = EcfXmlBuilder.Ecf(fuente).Root!.ToString(SaveOptions.DisableFormatting);

        Assert.Equal(
            "<ECF><Encabezado><Version>1.0</Version><IdDoc><TipoeCF>31</TipoeCF><eNCF>E310000000099</eNCF>" +
            "<FechaVencimientoSecuencia>31-12-2027</FechaVencimientoSecuencia><IndicadorMontoGravado>0</IndicadorMontoGravado>" +
            "<TipoIngresos>01</TipoIngresos><TipoPago>2</TipoPago><FechaLimitePago>26-08-2026</FechaLimitePago><TerminoPago>1 A 30 DIAS</TerminoPago></IdDoc>" +
            "<Emisor><RNCEmisor>101010101</RNCEmisor><RazonSocialEmisor>EMPRESA QA SRL</RazonSocialEmisor><DireccionEmisor>Calle QA No. 1, Santiago</DireccionEmisor>" +
            "<TablaTelefonoEmisor><TelefonoEmisor>809-000-0000</TelefonoEmisor><TelefonoEmisor>809-000-0000</TelefonoEmisor></TablaTelefonoEmisor>" +
            "<CorreoEmisor>qa@ejemplo.com</CorreoEmisor><CodigoVendedor>00005</CodigoVendedor><NumeroFacturaInterna>B000000001</NumeroFacturaInterna>" +
            "<ZonaVenta>NORTE</ZonaVenta><FechaEmision>27-07-2026</FechaEmision></Emisor>" +
            "<Comprador><RNCComprador>131000000</RNCComprador><RazonSocialComprador>CONSTRUCTORA PENA QA SRL</RazonSocialComprador>" +
            "<FechaEntrega>27-07-2026</FechaEntrega><CodigoInternoComprador>24008</CodigoInternoComprador></Comprador>" +
            "<Totales><MontoGravadoTotal>3254.23</MontoGravadoTotal><MontoGravadoI1>3254.23</MontoGravadoI1><ITBIS1>18</ITBIS1>" +
            "<TotalITBIS>585.77</TotalITBIS><TotalITBIS1>585.77</TotalITBIS1><MontoTotal>3840.00</MontoTotal></Totales></Encabezado>" +
            "<DetallesItems><Item><NumeroLinea>1</NumeroLinea><TablaCodigosItem><CodigosItem><TipoCodigo>INTERNA</TipoCodigo><CodigoItem>003224</CodigoItem></CodigosItem></TablaCodigosItem>" +
            "<IndicadorFacturacion>1</IndicadorFacturacion><NombreItem>CASTROL 25W60 GALON</NombreItem><IndicadorBienoServicio>1</IndicadorBienoServicio>" +
            "<CantidadItem>2.00</CantidadItem><UnidadMedida>3</UnidadMedida><PrecioUnitarioItem>1601.69</PrecioUnitarioItem><MontoItem>3203.38</MontoItem></Item>" +
            "<Item><NumeroLinea>2</NumeroLinea><TablaCodigosItem><CodigosItem><TipoCodigo>INTERNA</TipoCodigo><CodigoItem>001708</CodigoItem></CodigosItem></TablaCodigosItem>" +
            "<IndicadorFacturacion>1</IndicadorFacturacion><NombreItem>SEMILLAS</NombreItem><IndicadorBienoServicio>2</IndicadorBienoServicio>" +
            "<CantidadItem>1.00</CantidadItem><UnidadMedida>1</UnidadMedida><PrecioUnitarioItem>50.85</PrecioUnitarioItem><MontoItem>50.85</MontoItem></Item></DetallesItems></ECF>",
            xml);
        Assert.DoesNotContain(EcfXmlValidator.Validar(EcfXmlBuilder.Ecf(fuente), requiereFirma: false), h => h.Severidad == EcfSeveridad.Error);
    }

    [Fact]
    public void E32BelowThresholdProducesRfceSummaryWithPaymentForms()
    {
        var fuente = Fuente("E320000000007", credito: false, rnc: null, nombre: "CLIENTE DE CONTADO .", gravado: 588.98m, itbis: 106.02m, total: 695m,
            formas: [new EcfFormaPago(1, 1000m)]);
        Assert.True(fuente.UsaResumen);
        var generado = EcfService.Generar(fuente);
        Assert.True(generado.Valido, string.Join("; ", generado.Hallazgos.Select(h => h.Mensaje)));
        Assert.Equal(
            "<RFCE><Encabezado><Version>1.0</Version><IdDoc><TipoeCF>32</TipoeCF><eNCF>E320000000007</eNCF><TipoIngresos>01</TipoIngresos><TipoPago>1</TipoPago>" +
            "<TablaFormasPago><FormaDePago><FormaPago>1</FormaPago><MontoPago>1000.00</MontoPago></FormaDePago></TablaFormasPago></IdDoc>" +
            "<Emisor><RNCEmisor>101010101</RNCEmisor><RazonSocialEmisor>EMPRESA QA SRL</RazonSocialEmisor><FechaEmision>27-07-2026</FechaEmision></Emisor>" +
            "<Comprador><RazonSocialComprador>CLIENTE DE CONTADO .</RazonSocialComprador></Comprador>" +
            "<Totales><MontoGravadoTotal>588.98</MontoGravadoTotal><MontoGravadoI1>588.98</MontoGravadoI1><TotalITBIS>106.02</TotalITBIS><TotalITBIS1>106.02</TotalITBIS1>" +
            "<MontoTotal>695.00</MontoTotal><MontoPeriodo>695.00</MontoPeriodo></Totales><CodigoSeguridadeCF></CodigoSeguridadeCF></Encabezado></RFCE>",
            generado.XmlResumen);
        Assert.Contains(generado.Hallazgos, h => h.Severidad == EcfSeveridad.Advertencia && h.Ruta.Contains("CodigoSeguridadeCF", StringComparison.Ordinal));
        Assert.DoesNotContain("<FechaVencimientoSecuencia>", generado.Xml, StringComparison.Ordinal);
    }

    [Fact]
    public void E32AboveThresholdRequiresBuyerRncAndHasNoSummary()
    {
        var fuente = Fuente("E320000000008", credito: false, rnc: null, gravado: 254237.29m, itbis: 45762.71m, total: 300000m);
        Assert.False(fuente.UsaResumen);
        var generado = EcfService.Generar(fuente);
        Assert.Null(generado.XmlResumen);
        Assert.Contains(generado.Hallazgos, h => h.Severidad == EcfSeveridad.Error && h.Ruta == "Comprador/RNCComprador");
    }

    [Theory]
    [InlineData(20, "0")]
    [InlineData(31, "1")]
    public void E34CarriesReferenceAndCreditNoteIndicator(int dias, string indicador)
    {
        var fuente = Fuente("E340000000028", credito: false, gravado: 381.36m, itbis: 68.64m, total: 450m,
            referencia: new EcfReferencia("E320000006127", new DateTime(2026, 7, 27).AddDays(-dias), 3, "DEV. (GRAFITO) P/ CARROS"),
            formas: [new EcfFormaPago(1, 450m)]);
        var xml = EcfXmlBuilder.Ecf(fuente);
        var idDoc = xml.Root!.Element("Encabezado")!.Element("IdDoc")!;
        Assert.Equal(indicador, idDoc.Element("IndicadorNotaCredito")!.Value);
        Assert.Null(idDoc.Element("FechaVencimientoSecuencia"));
        Assert.Null(idDoc.Element("TablaFormasPago"));
        var referencia = xml.Root.Element("InformacionReferencia")!;
        Assert.Equal("E320000006127", referencia.Element("NCFModificado")!.Value);
        Assert.Equal("DEV. GRAFITO P/ CARROS", referencia.Element("RazonModificacion")!.Value);
        Assert.True(EcfXmlValidator.EsValido(EcfXmlValidator.Validar(xml, requiereFirma: false)));
    }

    [Fact]
    public void E44ReportsExemptAmountsWithoutGravadoIndicator()
    {
        var cabecera = Cabecera("E440000000010", gravado: 0m, exento: 500m, itbis: 0m, total: 500m);
        var fuente = EcfFuenteMapper.Construir(EcfOrigen.Ventas, cabecera,
            [Detalle(1, 500m, 1m, importe: 500m, itbis: 0m, tasa: 18m)], Emisor);
        var xml = EcfXmlBuilder.Ecf(fuente);
        var totales = xml.Root!.Element("Encabezado")!.Element("Totales")!;
        Assert.Equal("500.00", totales.Element("MontoExento")!.Value);
        Assert.Null(totales.Element("MontoGravadoTotal"));
        Assert.Null(xml.Root.Element("Encabezado")!.Element("IdDoc")!.Element("IndicadorMontoGravado"));
        var item = xml.Root.Element("DetallesItems")!.Element("Item")!;
        Assert.Equal("4", item.Element("IndicadorFacturacion")!.Value);
        Assert.Equal("500.00", item.Element("PrecioUnitarioItem")!.Value);
    }

    [Theory]
    [InlineData("31")]
    [InlineData("32")]
    [InlineData("33")]
    [InlineData("34")]
    [InlineData("41")]
    [InlineData("43")]
    [InlineData("44")]
    [InlineData("45")]
    [InlineData("46")]
    [InlineData("47")]
    public void EveryTypeGeneratesStructurallyValidXml(string tipo)
    {
        var origen = tipo switch
        {
            "33" => EcfOrigen.NotasDebito,
            "34" => EcfOrigen.NotasCredito,
            "41" => EcfOrigen.Compras,
            "43" => EcfOrigen.GastosMenores,
            "47" => EcfOrigen.FacturasCxp,
            _ => EcfOrigen.Ventas,
        };
        var cabecera = Cabecera($"E{tipo}0000000001", gravado: 1000m, exento: 0m, itbis: 180m, total: 1180m,
            ncfModificado: tipo is "33" or "34" ? "E310000000001" : null, rnc: tipo == "47" ? "EXT-998877" : "131000000");
        var fuente = EcfFuenteMapper.Construir(origen, cabecera, [], Emisor);
        Assert.True(EcfOrigenes.EsEmitido(origen, tipo));
        var generado = EcfService.Generar(fuente);
        Assert.True(generado.Valido, $"{tipo}: " + string.Join("; ", generado.Hallazgos.Select(h => $"{h.Ruta} {h.Mensaje}")));
        var raiz = XDocument.Parse(generado.Xml).Root!;
        Assert.Equal(tipo == "43", raiz.Element("Encabezado")!.Element("Comprador") is null);
        Assert.Equal(tipo is "33" or "34", raiz.Element("InformacionReferencia") is not null);
    }

    [Fact]
    public void MapperUsesRealDiscountNetPriceAndZeroRateForExemptLines()
    {
        var cabecera = Cabecera("E310000000002", gravado: 779.66m, exento: 15m, itbis: 140.34m, total: 935m);
        var fuente = EcfFuenteMapper.Construir(EcfOrigen.Ventas, cabecera,
        [
            // legacy: preven 500, canven 2, pordes 8 → monimp 847.46; mondes guarda 8 (porcentaje).
            Detalle(1, 500m, 2m, importe: 847.46m, itbis: 140.34m, tasa: 18m, porcentaje: 8m),
            Detalle(2, 15m, 1m, importe: 15m, itbis: 0m, tasa: 0m),
        ], Emisor);
        Assert.Equal(67.80m, fuente.Items[0].Descuento);
        Assert.Equal(EcfIndicadorFacturacion.Itbis0, fuente.Items[1].Indicador);
        Assert.Equal(15m, fuente.MontoGravado0);
        var xml = EcfXmlBuilder.Ecf(fuente);
        var item = xml.Root!.Element("DetallesItems")!.Element("Item")!;
        Assert.Equal("423.73", item.Element("PrecioUnitarioItem")!.Value);
        Assert.Equal("67.80", item.Element("DescuentoMonto")!.Value);
        Assert.Equal("779.66", item.Element("MontoItem")!.Value);
        var totales = xml.Root.Element("Encabezado")!.Element("Totales")!;
        Assert.Equal("15.00", totales.Element("MontoGravadoI3")!.Value);
        Assert.Equal("0", totales.Element("ITBIS3")!.Value);
        Assert.True(EcfXmlValidator.EsValido(EcfXmlValidator.Validar(xml, requiereFirma: false)));
    }

    [Theory]
    [InlineData("CASTROL 25W-60 GALON", "CASTROL 25W60 GALON")]
    [InlineData("SPECIAL DUTY BARDAHL SPD    (1532)", "SPECIAL DUTY BARDAHL SPD    1532")]
    [InlineData("LAVADO MOTOR A VAPOR #3", "LAVADO MOTOR A VAPOR 3")]
    [InlineData("CONSTRUCTORA PEÑA SRL", "CONSTRUCTORA PENA SRL")]
    [InlineData("MÚSICA, C. POR A. / {x}", "MUSICA, C. POR A. / x")]
    public void TextIsSanitizedLikeLegacy(string entrada, string esperado) => Assert.Equal(esperado, EcfFormato.Texto(entrada, 80));

    [Fact]
    public void LegacyRulesFoundByRealQaAreApplied()
    {
        // Transferencias anotadas solo en notPag → FormaPago 2 (QA real: 2 E31).
        Assert.Equal(7340m, EcfFuenteMapper.Transferencia("Transf.: 7,340.00"));
        Assert.Null(EcfFuenteMapper.Transferencia("Efe.:1,000.00"));
        var contado = new EcfFuenteMapper.Cabecera { Ncf = "E310000000004", Documento = "A1", Fecha = new DateTime(2026, 7, 1), Total = 1180m, Gravado = 1000m, Itbis = 180m, NotaPago = "Transf.: 1,180.00", Rnc = "131000000", Nombre = "QA" };
        Assert.Equal([new EcfFormaPago(2, 1180m)], EcfFuenteMapper.Construir(EcfOrigen.Ventas, contado, [], Emisor).FormasPago);

        // Devolución total → CodigoModificacion 1; parcial → 3 (QA real: 22/22 E34).
        var devolucion = Cabecera("E340000000002", gravado: 381.36m, exento: 0m, itbis: 68.64m, total: 450m, ncfModificado: "E320000000001");
        Assert.Equal(1, EcfFuenteMapper.Construir(EcfOrigen.Devoluciones, new EcfFuenteMapper.Cabecera
        {
            Ncf = devolucion.Ncf, Documento = "C1", Fecha = devolucion.Fecha, Gravado = devolucion.Gravado, Itbis = devolucion.Itbis, Total = 450m,
            NcfModificado = devolucion.NcfModificado, FechaModificado = devolucion.FechaModificado, TotalModificado = 450m, Rnc = "131000000", Nombre = "QA",
        }, [], Emisor).Referencia!.CodigoModificacion);
        Assert.Equal(3, EcfFuenteMapper.Construir(EcfOrigen.Devoluciones, devolucion, [], Emisor).Referencia!.CodigoModificacion);

        // El texto original se corta antes de depurarlo (QA real: 4 nombres de devoluciones).
        Assert.Equal("ABCDE", EcfFormato.Texto("AB-CDE-FG", 7));
    }

    // ---------------- Validación ----------------

    [Fact]
    public void ValidatorRejectsStructuralErrors()
    {
        var fuente = Fuente("E310000000099", credito: false, rnc: null);
        var xml = EcfXmlBuilder.Ecf(fuente);
        var idDoc = xml.Root!.Element("Encabezado")!.Element("IdDoc")!;
        idDoc.Element("eNCF")!.Value = "E32000";
        var tipoIngresos = idDoc.Element("TipoIngresos")!;
        tipoIngresos.Remove();
        idDoc.AddFirst(tipoIngresos);
        var hallazgos = EcfXmlValidator.Validar(xml, requiereFirma: true);
        Assert.Contains(hallazgos, h => h.Ruta == "IdDoc/eNCF");
        Assert.Contains(hallazgos, h => h.Ruta.StartsWith("IdDoc/", StringComparison.Ordinal) && h.Mensaje.Contains("orden", StringComparison.Ordinal));
        Assert.Contains(hallazgos, h => h.Ruta == "Comprador/RNCComprador");
        Assert.Contains(hallazgos, h => h.Ruta == "Signature");
        Assert.False(EcfXmlValidator.EsValido(hallazgos));
    }

    [Fact]
    public void ValidatorRequiresReferenceForNotesAndNoBuyerForMinorExpenses()
    {
        var nota = EcfXmlBuilder.Ecf(Fuente("E340000000001", credito: false));
        Assert.Contains(EcfXmlValidator.Validar(nota, false), h => h.Ruta == "InformacionReferencia");
        var gasto = EcfXmlBuilder.Ecf(Fuente("E430000000001", credito: false));
        gasto.Root!.Element("Encabezado")!.Element("Emisor")!.AddAfterSelf(new XElement("Comprador", new XElement("RazonSocialComprador", "X")));
        Assert.Contains(EcfXmlValidator.Validar(gasto, false), h => h.Ruta == "Comprador" && h.Severidad == EcfSeveridad.Error);
    }

    [Fact]
    public void ValidatorWarnsWhenLinesDoNotAddUpToTotals()
    {
        var fuente = Fuente("E310000000003", credito: false, gravado: 5000m, itbis: 900m, total: 5900m,
            items: [new EcfItem(1, "1", "SERVICIO QA", 2, 1m, 1, 100m, 0m, EcfIndicadorFacturacion.Itbis18)]);
        var hallazgos = EcfXmlValidator.Validar(EcfXmlBuilder.Ecf(fuente), false);
        Assert.Contains(hallazgos, h => h.Severidad == EcfSeveridad.Advertencia && h.Ruta == "Totales/MontoGravadoI1");
        Assert.True(EcfXmlValidator.EsValido(hallazgos));
    }

    // ---------------- Firma ----------------

    [Fact]
    public void SignsWithSelfSignedCertificateAndVerifies()
    {
        using var certificado = CertificadoAutofirmado();
        using var firmante = XmlDsigEcfSigner.EnMemoria(certificado);
        var fuente = Fuente("E310000000099", credito: false);
        var firmado = EcfService.Firmar(fuente, firmante, new DateTime(2026, 7, 27, 15, 4, 5), "testecf");
        Assert.True(firmado.IsSuccess);
        var resultado = firmado.Value!;
        Assert.True(resultado.Valido, string.Join("; ", resultado.Hallazgos.Select(h => h.Mensaje)));
        Assert.True(XmlDsigEcfSigner.Verificar(resultado.Xml, certificado));
        Assert.True(XmlDsigEcfSigner.Verificar(resultado.Xml));
        var raiz = XDocument.Parse(resultado.Xml).Root!;
        XNamespace ds = "http://www.w3.org/2000/09/xmldsig#";
        // FechaHoraFirma en 24 horas justo antes de la firma (el legacy usaba hh).
        Assert.Equal("27-07-2026 15:04:05", raiz.Element("FechaHoraFirma")!.Value);
        Assert.Equal(ds + "Signature", raiz.Elements().Last().Name);
        var firma = raiz.Element(ds + "Signature")!;
        Assert.Equal("http://www.w3.org/2001/04/xmldsig-more#rsa-sha256",
            firma.Element(ds + "SignedInfo")!.Element(ds + "SignatureMethod")!.Attribute("Algorithm")!.Value);
        Assert.Equal(firma.Element(ds + "SignatureValue")!.Value[..6], resultado.CodigoSeguridad);
        Assert.StartsWith("https://ecf.dgii.gov.do/testecf/ConsultaTimbre?RncEmisor=101010101&RncComprador=131000000&ENCF=E310000000099", resultado.UrlTimbre,
            StringComparison.Ordinal);
        Assert.Contains("&FechaFirma=27-07-2026%2015:04:05&", resultado.UrlTimbre, StringComparison.Ordinal);

        var alterado = resultado.Xml.Replace("<MontoTotal>1180.00</MontoTotal>", "<MontoTotal>1.00</MontoTotal>", StringComparison.Ordinal);
        Assert.NotEqual(resultado.Xml, alterado);
        Assert.False(XmlDsigEcfSigner.Verificar(alterado, certificado));
    }

    [Fact]
    public void ConsumerSummaryCarriesSecurityCodeFromSignedEcf()
    {
        using var certificado = CertificadoAutofirmado();
        using var firmante = XmlDsigEcfSigner.EnMemoria(certificado);
        var fuente = Fuente("E320000000007", credito: false, rnc: null, gravado: 588.98m, itbis: 106.02m, total: 695m, formas: [new EcfFormaPago(1, 695m)]);
        var firmado = EcfService.Firmar(fuente, firmante, new DateTime(2026, 7, 27, 8, 12, 59), "ecf").Value!;
        Assert.True(firmado.Valido, string.Join("; ", firmado.Hallazgos.Select(h => h.Ruta + " " + h.Mensaje)));
        var rfce = XDocument.Parse(firmado.XmlResumen!).Root!;
        Assert.Equal("RFCE", rfce.Name.LocalName);
        Assert.Equal(firmado.CodigoSeguridad, rfce.Element("Encabezado")!.Element("CodigoSeguridadeCF")!.Value);
        Assert.Null(rfce.Element("FechaHoraFirma"));
        Assert.True(XmlDsigEcfSigner.Verificar(firmado.XmlResumen!, certificado));
        Assert.Equal($"https://fc.dgii.gov.do/ecf/ConsultaTimbreFC?RncEmisor=101010101&ENCF=E320000000007&MontoTotal=695.0000&CodigoSeguridad={Uri.EscapeDataString(firmado.CodigoSeguridad)}",
            firmado.UrlTimbre);
    }

    [Fact]
    public void UnconfiguredCertificateIsReported()
    {
        using var firmante = new XmlDsigEcfSigner(new EcfCertificadoOptions { Ruta = Path.Combine(Path.GetTempPath(), "no-existe-qa.p12") });
        Assert.False(firmante.CertificadoConfigurado);
        var resultado = firmante.Firmar(EcfXmlBuilder.Ecf(Fuente("E310000000001", false)), true, DateTime.Now);
        Assert.Equal("Ecf.CertificadoNoConfigurado", resultado.Error.Code);
    }

    // ---------------- Tokens ----------------

    [Fact]
    public void TokensAreRedactedFromLegacyMessagesAndTrackIds()
    {
        const string jwt = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiJRQSJ9.c2lnbmF0dXJh";
        var mensaje = EcfRedaccion.Texto($"\n27/07/2026 10:28:12 USUARIO\nToken: {jwt}");
        Assert.DoesNotContain("eyJ", mensaje, StringComparison.Ordinal);
        Assert.Contains("[token oculto]", mensaje, StringComparison.Ordinal);
        Assert.Equal("[token oculto]", EcfRedaccion.TrackId(jwt));
        Assert.Equal("6098c14d-d51f-4760-835b-600dc524f8ab", EcfRedaccion.TrackId("6098c14d-d51f-4760-835b-600dc524f8ab"));
    }

    // ---------------- Servicio con dobles ----------------

    [Fact]
    public async Task DisabledServiceNeverReachesGatewayOrStore()
    {
        var store = new FakeStore();
        var gateway = new FakeGateway();
        var service = new EcfService(store, new FakeSigner(), new EcfOptions { Habilitado = false }, TimeProvider.System, [gateway], []);
        var envio = await service.EnviarAsync(EcfOrigen.Ventas, "B000000001", 7);
        Assert.Equal("Ecf.Deshabilitado", envio.Error.Code);
        Assert.Equal("Ecf.Deshabilitado", (await service.ConsultarEstadoAsync(EcfOrigen.Ventas, "B000000001", 7)).Error.Code);
        Assert.Equal("Ecf.Deshabilitado", (await service.AprobacionComercialAsync(EcfOrigen.Compras, "C1", true, null, 7)).Error.Code);
        Assert.Equal(0, gateway.Calls);
        Assert.Equal(0, store.Calls);
    }

    [Fact]
    public async Task EnabledServiceSendsThroughTestDoubleAndLogs()
    {
        using var certificado = CertificadoAutofirmado();
        using var firmante = XmlDsigEcfSigner.EnMemoria(certificado);
        var store = new FakeStore { Fuente = Fuente("E310000000099", credito: false) };
        var gateway = new FakeGateway();
        var bitacora = new FakeBitacora();
        var service = new EcfService(store, firmante, new EcfOptions { Habilitado = true, Ambiente = "testecf" }, TimeProvider.System, [gateway], [bitacora]);
        var resultado = await service.EnviarAsync(EcfOrigen.Ventas, "b000000001", 7);
        Assert.True(resultado.IsSuccess, resultado.Error.Description);
        Assert.Equal(1, gateway.Calls);
        Assert.False(gateway.UltimoEnvio!.EsResumen);
        Assert.True(XmlDsigEcfSigner.Verificar(gateway.UltimoEnvio.XmlFirmado, certificado));
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal("En Proceso", registro.Estado);
        Assert.Equal("qa-track", registro.TrackId);
        Assert.Equal(7, registro.Usuario);
        Assert.Equal(6, registro.CodigoSeguridad.Length);

        store.Fuente = store.Fuente with { Estatus = "Aceptado" };
        Assert.Equal("Ecf.YaAceptado", (await service.EnviarAsync(EcfOrigen.Ventas, "B000000001", 7)).Error.Code);
        store.Fuente = store.Fuente with { Estatus = "", Anulado = true };
        Assert.Equal("Ecf.Anulado", (await service.EnviarAsync(EcfOrigen.Ventas, "B000000001", 7)).Error.Code);
    }

    [Fact]
    public async Task ReceivedSupplierEcfIsNotGeneratedHere()
    {
        var store = new FakeStore { Fuente = Fuente("E310000000099", credito: true) with { Origen = EcfOrigen.Compras } };
        var service = new EcfService(store, new FakeSigner(), new EcfOptions(), TimeProvider.System, [], []);
        Assert.Equal("Ecf.NoEmitido", (await service.GenerarAsync(EcfOrigen.Compras, "C1")).Error.Code);
    }

    [Fact]
    public void BitacoraTargetsLegacyTables()
    {
        Assert.Equal(("invdbfventas", "numfac"), EcfBitacoraWriter.Tabla(EcfOrigen.Ventas));
        Assert.Equal(("invdbfdevventas", "numdev"), EcfBitacoraWriter.Tabla(EcfOrigen.Devoluciones));
        Assert.Equal(("cxcdbfdebcre", "numreg"), EcfBitacoraWriter.Tabla(EcfOrigen.NotasCredito));
        Assert.Equal(("cajdbfregistros", "numreg"), EcfBitacoraWriter.Tabla(EcfOrigen.GastosMenores));
    }

    [Fact]
    public void DgiiResponsesAreParsed()
    {
        using var recepcion = System.Text.Json.JsonDocument.Parse("""{"trackId":"abc","error":null,"mensaje":null}""");
        Assert.Equal(("En Proceso", "abc"), (DgiiEcfHttpGateway.Respuesta(recepcion.RootElement).Estado, DgiiEcfHttpGateway.Respuesta(recepcion.RootElement).TrackId));
        using var resumen = System.Text.Json.JsonDocument.Parse("""{"codigo":1,"estado":"Aceptado","mensajes":[{"valor":"ok","codigo":0}],"encf":"E320000000007","secuenciaUtilizada":true}""");
        var respuesta = DgiiEcfHttpGateway.Respuesta(resumen.RootElement);
        Assert.Equal("Aceptado", respuesta.Estado);
        Assert.Equal("1", respuesta.Codigo);
        Assert.Equal("ok", respuesta.Mensaje);
        Assert.True(respuesta.SecuenciaUtilizada);
    }

    // ---------------- HTTP ----------------

    [Fact]
    public async Task ApiIsDisabledByDefaultAndReturns409WithoutGateway()
    {
        var store = new FakeStore { Fuente = Fuente("E310000000099", credito: false) };
        using var factory = new CancellationApiTestFactory(services => ReplaceStore(services, store));
        using (var scope = factory.Services.CreateScope())
        {
            Assert.Empty(scope.ServiceProvider.GetServices<IEcfGateway>());
            Assert.Empty(scope.ServiceProvider.GetServices<IEcfBitacoraWriter>());
        }

        using var client = factory.CreateClient();
        factory.Repository.Permissions = [new AccessGrant(800, "QA", true, true, true, true, true)];
        await CancellationApiTestFactory.LoginAsync(client);
        await CancellationApiTestFactory.AddCsrfAsync(client);
        foreach (var accion in new[] { "send", "status", "commercial-approval" })
        {
            using var response = await client.PostAsJsonAsync($"/api/tax/ecf/documents/ventas/B000000001/{accion}", new { aprobado = true });
            Assert.True(response.StatusCode == HttpStatusCode.Conflict, accion + ": " + await response.Content.ReadAsStringAsync());
            var problema = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
            Assert.Equal("e-CF deshabilitado", problema!["title"].ToString());
        }

        var configuracion = await client.GetFromJsonAsync<Dictionary<string, object>>("/api/tax/ecf/configuration");
        Assert.Equal("False", configuracion!["habilitado"].ToString(), ignoreCase: true);
        using var xml = await client.GetAsync("/api/tax/ecf/documents/ventas/B000000001/xml/download");
        Assert.Equal(HttpStatusCode.OK, xml.StatusCode);
        Assert.Equal("application/xml", xml.Content.Headers.ContentType!.MediaType);
        Assert.StartsWith("<?xml", await xml.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(0, factory.Sql.OpenCount);
    }

    [Theory]
    [InlineData("GET", "/api/tax/ecf/configuration", 0)]
    [InlineData("GET", "/api/tax/ecf/documents?desde=2026-07-01&hasta=2026-07-31", 0)]
    [InlineData("GET", "/api/tax/ecf/documents/ventas/B000000001", 0)]
    [InlineData("GET", "/api/tax/ecf/documents/ventas/B000000001/xml", 0)]
    [InlineData("GET", "/api/tax/ecf/documents/ventas/B000000001/legacy-xml", 0)]
    [InlineData("POST", "/api/tax/ecf/documents/ventas/B000000001/sign", 1)]
    [InlineData("POST", "/api/tax/ecf/documents/ventas/B000000001/send", 2)]
    [InlineData("POST", "/api/tax/ecf/documents/ventas/B000000001/status", 2)]
    [InlineData("POST", "/api/tax/ecf/documents/compras/C1/commercial-approval", 2)]
    public async Task EndpointsRequireCode800AndCapability(string method, string path, int capability)
    {
        var store = new FakeStore { Fuente = Fuente("E310000000099", credito: false) };
        using var factory = new CancellationApiTestFactory(services => ReplaceStore(services, store));
        using var client = factory.CreateClient();
        factory.Repository.Permissions = capability == 0
            ? [new AccessGrant(801, "Otro", true, true, true, true, true)]
            : [new AccessGrant(800, "QA", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        await CancellationApiTestFactory.AddCsrfAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, method, path)).StatusCode);
        factory.Repository.Permissions = [new AccessGrant(800, "QA", true, capability == 1, capability == 2, false, false)];
        var permitido = await Send(client, method, path);
        Assert.NotEqual(HttpStatusCode.Forbidden, permitido.StatusCode);
        Assert.NotEqual(HttpStatusCode.BadRequest, permitido.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, permitido.StatusCode);
        Assert.Equal(0, factory.Sql.OpenCount);
    }

    private static Task<HttpResponseMessage> Send(HttpClient client, string method, string path) =>
        method == "GET" ? client.GetAsync(path) : client.PostAsJsonAsync(path, new { aprobado = true });

    private static void ReplaceStore(IServiceCollection services, FakeStore store)
    {
        services.RemoveAll<IEcfDocumentStore>();
        services.AddSingleton<IEcfDocumentStore>(store);
    }

    // ---------------- Datos ficticios ----------------

    internal static X509Certificate2 CertificadoAutofirmado()
    {
        using var rsa = RSA.Create(2048);
        var solicitud = new CertificateRequest("CN=QA e-CF DukeERP autofirmado solo pruebas", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return solicitud.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    private static EcfDocumentoFuente Fuente(string ncf, bool credito, string? rnc = "131000000", string nombre = "CONSTRUCTORA PEÑA QA SRL",
        IReadOnlyList<EcfItem>? items = null, decimal gravado = 1000m, decimal itbis = 180m, decimal total = 1180m,
        EcfReferencia? referencia = null, IReadOnlyList<EcfFormaPago>? formas = null) =>
        new(EcfOrigen.Ventas, "B000000001", ncf, new DateTime(2026, 7, 27), new DateTime(2027, 12, 31), credito,
            credito ? new DateTime(2026, 8, 26) : null, "1 A 30 DIAS", "5", Emisor,
            new EcfParte(rnc, null, nombre, null, null, "24008"), formas ?? [], gravado, 0m, 0m, itbis, total,
            items ?? [new EcfItem(1, "1", "SERVICIO QA", 2, 1m, 1, gravado, 0m, EcfIndicadorFacturacion.Itbis18)],
            referencia, false, "", "");

    private static EcfFuenteMapper.Cabecera Cabecera(string ncf, decimal gravado, decimal exento, decimal itbis, decimal total,
        string? ncfModificado = null, string? rnc = "131000000") => new()
    {
        Documento = "Q000000001",
        Ncf = ncf,
        Fecha = new DateTime(2026, 7, 16),
        VenceNcf = new DateTime(2027, 12, 31),
        Credito = true,
        FechaLimite = new DateTime(2026, 8, 15),
        Termino = "1 A 30 DIAS",
        Vendedor = "10",
        CodigoCliente = "13319",
        Nombre = "INSTITUCION QA",
        Rnc = rnc,
        Contacto = "CONTACTO QA",
        Gravado = gravado,
        Exento = exento,
        Itbis = itbis,
        Total = total,
        NcfModificado = ncfModificado,
        FechaModificado = ncfModificado is null ? null : new DateTime(2026, 7, 1),
        Razon = ncfModificado is null ? null : "CORRECCION QA",
    };

    private static EcfFuenteMapper.Detalle Detalle(long linea, decimal precio, decimal cantidad, decimal importe, decimal itbis, decimal tasa,
        decimal porcentaje = 0m) => new()
    {
        Linea = linea,
        Codigo = "1413",
        Nombre = "LAVADO #2 / CAMIONETAS",
        TipoProducto = 2,
        Cantidad = cantidad,
        Unidad = 1,
        Precio = precio,
        PorcentajeDescuento = porcentaje,
        Importe = importe,
        Itbis = itbis,
        Tasa = tasa,
    };

    private sealed class FakeStore : IEcfDocumentStore
    {
        public int Calls;
        public EcfDocumentoFuente? Fuente { get; set; }

        public Task<PagedResult<EcfDocumentoResumen>> ListAsync(EcfConsultaFiltro filtro, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new PagedResult<EcfDocumentoResumen>(Fuente is null ? [] : [Resumen()], 1, 25, Fuente is null ? 0 : 1, Fuente is null ? 0 : 1));
        }

        public Task<EcfDocumentoResumen?> GetResumenAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(Fuente is null ? null : Resumen());
        }

        public Task<EcfDocumentoFuente?> GetFuenteAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(Fuente);
        }

        public Task<IReadOnlyList<EcfBitacoraEntrada>> GetBitacoraAsync(string ncf, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<EcfBitacoraEntrada>>([]);

        public Task<string?> GetXmlLegacyAsync(string ncf, CancellationToken cancellationToken = default) => Task.FromResult<string?>("<ECF/>");

        public Task<(int? Etapa, int? TipoComprobante, bool NoEnviar)> GetConfiguracionLegacyAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<(int?, int?, bool)>((3, 2, false));

        private EcfDocumentoResumen Resumen() => new("ventas", "FACTURAS", Fuente!.Documento, Fuente.FechaEmision, Fuente.Ncf, Fuente.Tipo,
            Fuente.Comprador?.Rnc ?? "", Fuente.Comprador?.Nombre ?? "", "RD$", Fuente.MontoTotal, Fuente.Estatus, "", "", false, true);
    }

    private sealed class FakeGateway : IEcfGateway
    {
        public int Calls;
        public EcfEnvio? UltimoEnvio { get; private set; }

        public Task<EcfRespuestaDgii> EnviarAsync(EcfEnvio envio, CancellationToken cancellationToken = default)
        {
            Calls++;
            UltimoEnvio = envio;
            return Task.FromResult(new EcfRespuestaDgii("En Proceso", "qa-track", null, "Token: eyJabc.def.ghi", null, null));
        }

        public Task<EcfRespuestaDgii> ConsultarEstadoAsync(string trackId, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new EcfRespuestaDgii("Aceptado", trackId, "1", null, true, DateTime.Now));
        }

        public Task<EcfRespuestaDgii> EnviarAprobacionComercialAsync(string xmlFirmado, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new EcfRespuestaDgii("Aceptado", null, null, null, null, null));
        }
    }

    private sealed class FakeBitacora : IEcfBitacoraWriter
    {
        public List<EcfRegistroBitacora> Registros { get; } = [];

        public Task RegistrarAsync(EcfRegistroBitacora registro, CancellationToken cancellationToken = default)
        {
            Registros.Add(registro);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSigner : IEcfSigner
    {
        public bool CertificadoConfigurado => false;

        public DukeERP.Domain.Common.Results.Result<EcfFirma> Firmar(XDocument documento, bool agregarFechaHoraFirma, DateTime fechaHoraFirma) =>
            DukeERP.Domain.Common.Results.Result<EcfFirma>.Failure(DukeERP.Domain.Common.Errors.Error.Conflict("Ecf.CertificadoNoConfigurado", "Sin certificado."));
    }
}
