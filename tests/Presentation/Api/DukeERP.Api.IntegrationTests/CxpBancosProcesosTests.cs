using System.Net;
using System.Net.Http.Json;
using System.Xml.Linq;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.BancosProcesos;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.CxpProcesos;
using DukeERP.Application.Modules.CxpReportes;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Modules.BancosProcesos;
using DukeERP.Infrastructure.Modules.CxpProcesos;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>
/// Procesos CxP/Bancos sobre procedimientos legacy. Las pruebas usan dobles: ninguna abre la base de datos.
/// Los nodos XML esperados se tomaron de OBJECT_DEFINITION de cada procedimiento (T.Item.query('Nodo')).
/// </summary>
public sealed class CxpBancosProcesosTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly DateTime Hoy = new(2026, 11, 5);

    private static RegistroFacturaInput Registro() => new()
    {
        Fecha = Hoy,
        Vencimiento = Hoy.AddDays(30),
        Referencia = "FT-100",
        Suplidor = 30,
        TipoGasto = 9,
        Concepto = 1,
        Ncf = "B0100002816",
        Sucursal = 1,
        Moneda = 1,
        Tasa = 1,
        Bienes = new MontosFiscalesInput { Gravado = 29788.23m, Exento = 500m, Itbis = 5361.87m },
    };

    [Fact]
    public void RegistroCalculaTotalesComoElLegacy()
    {
        var (total, itbis, exento) = CxpProcesosRules.TotalesRegistro(Registro());
        Assert.Equal(35650.10m, total);
        Assert.Equal(5361.87m, itbis);
        Assert.Equal(500m, exento);
        Assert.Null(CxpProcesosRules.ValidarRegistro(Registro(), Hoy));
    }

    [Theory]
    [InlineData("B0100002816", true)]
    [InlineData("E310000032867", true)]
    [InlineData("B01000", false)]
    [InlineData("A0100002816", false)]
    public void NcfSeValidaPorFormato(string ncf, bool valido) => Assert.Equal(valido, CxpProcesosRules.NcfValido(ncf));

    [Fact]
    public void RegistroRechazaFechaFuturaYNcfInvalido()
    {
        var error = CxpProcesosRules.ValidarRegistro(Registro() with { Fecha = Hoy.AddDays(11), Vencimiento = Hoy.AddDays(40), Ncf = "X" }, Hoy);
        Assert.NotNull(error);
        Assert.Contains("fecha futura", error!.Description, StringComparison.Ordinal);
        Assert.Contains("NCF", error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void RegistroInformalExigeTipoDeComprobanteYNoNcf()
    {
        Assert.Null(CxpProcesosRules.ValidarRegistro(Registro() with { NcfInformal = true, Ncf = string.Empty, TipoNcf = "11" }, Hoy));
        Assert.NotNull(CxpProcesosRules.ValidarRegistro(Registro() with { NcfInformal = true, Ncf = string.Empty, TipoNcf = string.Empty }, Hoy));
    }

    [Fact]
    public void AsientoDebeCuadrarYCoincidirConElDocumento()
    {
        var lineas = new[]
        {
            new LineaContableInput { Cuenta = "213.01.01", Debito = 5361.87m },
            new LineaContableInput { Cuenta = "511.01", Debito = 30288.23m },
            new LineaContableInput { Cuenta = "211.01", Credito = 35650.10m },
        };
        Assert.Null(CxpProcesosRules.ValidarAsiento(new AsientoContableInput { TipoEntrada = "FT", Lineas = lineas }, 35650.10m));
        Assert.NotNull(CxpProcesosRules.ValidarAsiento(new AsientoContableInput { TipoEntrada = "FT", Lineas = lineas }, 100m));
        Assert.NotNull(CxpProcesosRules.ValidarAsiento(new AsientoContableInput { TipoEntrada = "FT", Lineas = lineas[..2] }, 35650.10m));
        Assert.NotNull(CxpProcesosRules.ValidarAsiento(new AsientoContableInput
        {
            TipoEntrada = "FT",
            Lineas = [new LineaContableInput { Cuenta = "1", Debito = 1, Credito = 1 }, new LineaContableInput { Cuenta = "2", Credito = 1 }],
        }, 0));
    }

    private static PagoFacturasInput Pago() => new()
    {
        Fecha = Hoy,
        Suplidor = 30,
        Sucursal = 1,
        Moneda = 1,
        Tasa = 1,
        Cheque = 3288.47m,
        Facturas = [new PagoFacturaDetalleInput { Registro = "G000010493", Monto = 3880.39m, Descuento = 591.92m }],
        Banco = new MovimientoPagoInput { Cuenta = 1, TipoMovimiento = 1, Beneficiario = "GRUPO COMETA", Concepto = "Saldo Fac. 83850" },
    };

    [Fact]
    public void PagoUsaNetoDeMontoMenosDescuentosYRetenciones()
    {
        // Pago I000002160: Σmonpag 3,880.39 − descuento 591.92 = totpag 3,288.47.
        Assert.Equal(3288.47m, CxpProcesosRules.NetoPago(Pago().Facturas));
        var balances = new Dictionary<string, decimal> { ["G000010493"] = 3880.39m };
        Assert.Null(CxpProcesosRules.ValidarPago(Pago(), balances, Hoy));
    }

    [Fact]
    public void PagoRechazaDesgloseQueNoCuadraSobrepagoYFacturaAjena()
    {
        var balances = new Dictionary<string, decimal> { ["G000010493"] = 1000m };
        var error = CxpProcesosRules.ValidarPago(Pago() with { Cheque = 100m }, balances, Hoy)!.Description;
        Assert.Contains("desglose", error, StringComparison.Ordinal);
        Assert.Contains("supera su balance", error, StringComparison.Ordinal);
        var ajena = CxpProcesosRules.ValidarPago(Pago(), new Dictionary<string, decimal>(), Hoy)!.Description;
        Assert.Contains("no está pendiente", ajena, StringComparison.Ordinal);
    }

    [Fact]
    public void ChequeYTransferenciaNoSePuedenCombinarYRequierenCuenta()
    {
        Assert.NotNull(CxpProcesosRules.ValidarBanco(new MovimientoPagoInput { Cuenta = 1, TipoMovimiento = 1, Beneficiario = "X" }, 1, 1));
        Assert.NotNull(CxpProcesosRules.ValidarBanco(null, 1, 0));
        Assert.NotNull(CxpProcesosRules.ValidarBanco(new MovimientoPagoInput { Cuenta = 1, TipoMovimiento = 7, Beneficiario = "X" }, 1, 0));
        Assert.Null(CxpProcesosRules.ValidarBanco(null, 0, 0));
    }

    [Fact]
    public void ConceptoBancarioDistingueSaldoYAbono() =>
        Assert.Equal(
            "Saldo Fac. 43185, Abono Fac. 1259883 Por 48224.12",
            CxpProcesosRules.ConceptoPago([("43185", 100m, 100m), ("1259883", 48224.12m, 60000m)]));

    [Fact]
    public void NotaDeDebitoNoPuedeSuperarElBalance()
    {
        var nota = new NotaDebCreInput
        {
            Fecha = Hoy, Tipo = 1, Suplidor = 30, Concepto = "Devolución", Sucursal = 1, Moneda = 1, Tasa = 1,
            Facturas = [new NotaDetalleInput { Registro = "H1", Monto = 200m, Itbis = 30m }],
        };
        Assert.NotNull(CxpProcesosRules.ValidarNota(nota, new Dictionary<string, decimal> { ["H1"] = 100m }, Hoy));
        Assert.Null(CxpProcesosRules.ValidarNota(nota with { Tipo = 2 }, new Dictionary<string, decimal> { ["H1"] = 0m }, Hoy));
    }

    [Fact]
    public void ConciliacionReproduceLaHistoricaNumcon1()
    {
        var movimientos = new[]
        {
            new ConciliacionMovimiento(1, Hoy, 0, 2, "DP", "Depósitos", 5439588.89m, 0, "T"),
            new ConciliacionMovimiento(2, Hoy, 1, 1, "CK", "Cheques", 0, 4865744.36m, "T"),
        };
        Assert.Equal(2901150.94m, BancosProcesosRules.BalanceConciliado(2327306.41m, movimientos));
        var preparada = new ConciliacionPreparada(1, "733220081", "BANCO POPULAR", Hoy, 0, 0, movimientos);
        var error = BancosProcesosRules.ValidarConciliacion(new ConciliacionInput
        {
            Cuenta = 1, Fecha = Hoy, Sucursal = 1, Lineas = [new ConciliacionLineaInput { Registro = 1, Conciliado = true }],
        }, preparada);
        Assert.Contains("posterior", error!.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void MovimientoUsaFuncionDelTipoParaDebitoOCredito()
    {
        Assert.Equal((100m, 0m), BancosProcesosRules.Importes(1, 100m));
        Assert.Equal((0m, 100m), BancosProcesosRules.Importes(2, 100m));
    }

    [Fact]
    public void XmlDeRegistroIncluyeTodosLosNodosQueLeePaCxpRegistrosFacturas()
    {
        string[] nodos =
        [
            "Fecreg", "Numreg", "Nomsup", "Ncfreg", "Proceso", "Tipo_ncf", "Codsup", "Codusu", "Sucursal", "Moneda", "Ncf_informal",
            "Ncf_pago_exterior", "Codgas", "Ncfinf", "Totreg", "Tasa", "Refreg", "Balreg", "Totitb", "Fecven", "Codcon", "Notre1", "Notre2",
            "Notre3", "Tipreg", "Totretisr", "Totretitb", "Codisr", "Coditb", "Monexe", "Codtipret", "Servicio_gravado", "Servicio_exento",
            "Servicio_isc", "Servicio_otros", "Servicio_propina", "Servicio_itbis", "Bienes_gravado", "Bienes_exento", "Bienes_isc",
            "Bienes_otros", "Bienes_propina", "Bienes_itbis", "Itbiscosto", "Itbis_proporcionalidad",
        ];
        var xml = CxpProcesosXml.Registro(Registro() with { Compras = ["C0001"] }, string.Empty, "INSERTAR", "GRUPO COMETA", 15);
        foreach (var nodo in nodos) Assert.NotNull(xml.Element(nodo));
        Assert.Equal("35650.10", xml.Element("Totreg")!.Value);
        Assert.Equal(xml.Element("Totreg")!.Value, xml.Element("Balreg")!.Value);
        Assert.Equal("C0001", xml.Element("DetalleCompra")!.Element("Numfac")!.Value);
    }

    [Fact]
    public void RegistroXmlSendsPlaceholderNumberOnInsert()
    {
        // QA real 2026-11-05: pa_cxp_registros_facturas rechaza INSERTAR con Numreg vacío (precedencia OR/AND).
        Assert.Equal("0", CxpProcesosXml.Registro(Registro(), string.Empty, "INSERTAR", "GRUPO COMETA", 15).Element("Numreg")!.Value);
        Assert.Equal("H000001080", CxpProcesosXml.Registro(Registro(), "H000001080", "MODIFICAR", "GRUPO COMETA", 15).Element("Numreg")!.Value);
    }

    [Fact]
    public void XmlDePagoBancoYContabilidadCubrenLosProcedimientos()
    {
        var pago = CxpProcesosXml.Pago(Pago(), "GRUPO COMETA", 15);
        foreach (var nodo in new[] { "Fecpag", "Nomsup", "Numsol", "Codsup", "Codusu", "Codtipret", "Sucursal", "Moneda", "Totpag", "Totefe", "Totche", "Tottar", "Tottra", "Totretisr", "Tasa", "Totdes", "Totretitb", "Notpag", "Numtar" })
            Assert.NotNull(pago.Element(nodo));
        Assert.Equal("3288.47", pago.Element("Totpag")!.Value);
        var detalle = pago.Element("Detalle")!;
        foreach (var nodo in new[] { "Numreg", "Monpag", "Mondes", "Monretitb", "Descue", "Monretisr" }) Assert.NotNull(detalle.Element(nodo));

        var banco = CxpProcesosXml.BancoDocumento(Pago().Banco, Hoy, 3288.47m, 30, 1, 1, 15, string.Empty);
        foreach (var nodo in new[] { "Proceso", "Desreg", "Ncfreg", "Notre1", "Notre2", "Notre3", "Numsol", "Fecreg", "Codtip", "Codcue", "Sucursal", "Retorno", "Totdeb", "Totcre", "Numche", "Tasa", "Impche", "Nulo", "Feccan", "Notcan", "Usucan", "Estreg", "Marcar", "Regini", "Codusu", "Totretisr", "Totretitb", "Cheend", "Totcap", "Totint", "Ncfmod", "Tipent", "Totcom", "Codsup", "Numreg", "Codtra" })
            Assert.NotNull(banco.Element(nodo));
        Assert.Equal("0", banco.Element("Retorno")!.Value);
        Assert.Equal("INSERTAR", banco.Element("Proceso")!.Value);
        Assert.Equal(string.Empty, CxpProcesosXml.BancoDocumento(null, Hoy, 0, 30, 1, 1, 15, string.Empty).Element("Proceso")!.Value);

        var sinAsiento = CxpProcesosXml.Contabilidad(null, 15);
        Assert.Equal(string.Empty, sinAsiento.Element("Codtip")!.Value);
        var asiento = CxpProcesosXml.Contabilidad(new AsientoContableInput
        {
            TipoEntrada = "ck",
            Lineas = [new LineaContableInput { Cuenta = "211.01", Debito = 10 }, new LineaContableInput { Cuenta = "111.02.01", Credito = 10 }],
        }, 15);
        Assert.Equal("CK", asiento.Element("Codtip")!.Value);
        Assert.Equal("0", asiento.Element("Retorno")!.Value);
        Assert.Equal(["1", "2"], asiento.Elements("Detalle").Select(d => d.Element("Orden")!.Value));
    }

    [Fact]
    public void XmlDeEgresoNoAceptaNumeroDelClienteYDevuelveRetorno()
    {
        var egreso = CxpProcesosXml.Egreso(new EgresoInput
        {
            Fecha = Hoy, Beneficiario = "JUAN", Concepto = "PAGO SERVICIO", Sucursal = 1, Moneda = 1, Tasa = 1, Efectivo = 500,
        }, "INSERTAR", string.Empty, 15);
        Assert.Null(egreso.Element("Numreg"));
        Assert.Equal("1", egreso.Element("Retorno")!.Value);
        foreach (var nodo in new[] { "Fecreg", "Nomsup", "Proceso", "Conreg", "Codtra", "Codusu", "Sucursal", "Moneda", "Totreg", "Tasa", "Refreg", "Comreg", "Faccer", "Codsup", "Balreg", "Tipreg", "Totefe", "Tottar", "Tottra", "Numregban", "Numsol", "Totche", "Numche" })
            Assert.NotNull(egreso.Element(nodo));
    }

    [Fact]
    public void XmlDeNotaSolicitudYConciliacionTienenSusNodos()
    {
        var nota = CxpProcesosXml.Nota(new NotaDebCreInput
        {
            Fecha = Hoy, Tipo = 2, Suplidor = 30, Concepto = "Ajuste", Sucursal = 1, Moneda = 1, Tasa = 1,
            Facturas = [new NotaDetalleInput { Registro = "H1", Monto = 118, Itbis = 18 }],
        }, "GRUPO", 15);
        foreach (var nodo in new[] { "Fecreg", "Nomsup", "Codsup", "Codusu", "Sucursal", "Moneda", "Tipreg", "Totreg", "Tasa", "Conreg", "Ncf", "Refreg", "Totitb", "Debcom", "Totimp" })
            Assert.NotNull(nota.Element(nodo));
        Assert.Equal("100.00", nota.Element("Detalle")!.Element("Monimp")!.Value);

        var solicitud = CxpProcesosXml.Solicitud(new SolicitudChequeInput
        {
            Fecha = Hoy, Suplidor = 30, Beneficiario = "GRUPO", Concepto = "Pago", Cuenta = 1, Sucursal = 1,
            Facturas = [new SolicitudDetalleInput { Registro = "H1", Monto = 100, RetencionIsr = 2 }],
        }, string.Empty, "INSERTAR", string.Empty, 15);
        Assert.Equal("98.00", solicitud.Element("Totsol")!.Value);
        foreach (var nodo in new[] { "Numreg", "Monpag", "Refreg", "Monretitb", "Mondes", "Monretisr" })
            Assert.NotNull(solicitud.Element("Detalle")!.Element(nodo));

        var movimientos = new[] { new ConciliacionMovimiento(7, Hoy, 1001, 1, "CK", new string('X', 90), 0, 10, "T"), new ConciliacionMovimiento(8, Hoy, 0, 2, "DP", "DEP", 20, 0, "T") };
        var preparada = new ConciliacionPreparada(1, "733", "BP", Hoy.AddMonths(-1), 100, 110, movimientos);
        var conciliacion = BancosXml.Conciliacion(new ConciliacionInput
        {
            Cuenta = 1, Fecha = Hoy, Sucursal = 1, Lineas = [new ConciliacionLineaInput { Registro = 7, Conciliado = true }],
        }, preparada, 90, 20, 15, Hoy);
        Assert.Equal(["C", "T"], conciliacion.Elements("Detalle").Select(d => d.Element("Estreg")!.Value));
        Assert.Equal(70, conciliacion.Element("Detalle")!.Element("Desreg")!.Value.Length);
        foreach (var nodo in new[] { "Feccon", "Codcue", "Codusu", "Sucursal", "Totcon", "Balant", "Fecant", "Fecha_registro", "Balance_transito", "Balance_libro" })
            Assert.NotNull(conciliacion.Element(nodo));
    }

    [Fact]
    public void ConceptosDeChequeSePartenEnHastaTresLineasDeCien()
    {
        var lineas = BancoConceptos.Partir(string.Join(' ', Enumerable.Repeat("Abono Fac. 1259883 Por 48224.12,", 12)));
        Assert.Equal(3, lineas.Count);
        Assert.All(lineas, linea => Assert.True(linea.Length <= 100));
        Assert.Empty(BancoConceptos.Partir("   "));
    }

    [Fact]
    public void ResultadoLegacyLeeElUltimoConjuntoYPriorizaErroresAnidados()
    {
        var ok = LegacyProcedure.Interpret([Row(("Retorno", "CK00000001")), Row(("Retorno", "I000002202"), ("Registro_banco", 3830))]);
        Assert.True(ok.Success);
        Assert.Equal("I000002202", ok.Retorno);
        var anidado = LegacyProcedure.Interpret([Row(("Retorno", ""), ("cErrorMessage", "Error: La transacci¢n no est  cuadrada")), Row(("Retorno", ""), ("cErrorMessage", "No pudo salvar"))]);
        Assert.False(anidado.Success);
        Assert.Equal("La transacción no está cuadrada", anidado.ErrorMessage);
        Assert.False(LegacyProcedure.Interpret([Row(("Retorno", 0))]).Success);
        Assert.False(LegacyProcedure.Interpret([]).Success);
    }

    [Fact]
    public void ReportesNoSumanAnuladosYUsanTramosDeAntiguedad()
    {
        var columnas = new[] { new ReporteColumna("monto", "Monto", "moneda", true) };
        IReadOnlyDictionary<string, object?>[] filas =
        [
            new Dictionary<string, object?> { ["monto"] = 10m },
            new Dictionary<string, object?> { ["monto"] = 5m, [ReporteBuilder.ClaveNulo] = true },
        ];
        var grupo = ReporteBuilder.Grupo("", "", filas, columnas);
        Assert.Equal(10m, grupo.Totales["monto"]);
        Assert.Equal(1, grupo.Conteo);
        Assert.Equal("de1a15", ReporteBuilder.Tramo(0));
        Assert.Equal("de61a90", ReporteBuilder.Tramo(90));
        Assert.Equal("mas90", ReporteBuilder.Tramo(91));
        Assert.NotNull(ReporteBuilder.ValidarRango(new ReporteFiltro { Desde = Hoy, Hasta = Hoy.AddDays(-1) }, true));
        Assert.NotNull(ReporteBuilder.ValidarRango(new ReporteFiltro(), true));
    }

    [Fact]
    public void RutasYPermisosLegacyEstanDeclarados()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToArray();
        (string Ruta, string Metodo, int Codigo)[] esperadas =
        [
            ("api/cxp/procesos/registros", "POST", 68), ("api/cxp/procesos/registros/{number}", "PUT", 68),
            ("api/cxp/procesos/registros/{number}/cancel", "POST", 68), ("api/cxp/procesos/pagos", "POST", 69),
            ("api/cxp/procesos/pagos", "GET", 80), ("api/cxp/procesos/pagos/{number}/cancel", "POST", 69),
            ("api/cxp/procesos/pagos-adelantados", "POST", 69), ("api/cxp/procesos/pagos-adelantados/aplicaciones", "POST", 69),
            ("api/cxp/procesos/notas", "POST", 70), ("api/cxp/procesos/notas/{number}/cancel", "POST", 70),
            ("api/cxp/procesos/egresos", "POST", 71), ("api/cxp/procesos/egresos/{number}", "PUT", 71),
            ("api/cxp/notas-debito-credito", "GET", 81),
            ("api/banks/procesos/movimientos", "POST", 425), ("api/banks/procesos/movimientos/{number:int}/cancel", "POST", 425),
            ("api/banks/procesos/solicitudes", "POST", 426), ("api/banks/procesos/cheques", "POST", 427),
            ("api/banks/procesos/conciliacion", "POST", 428), ("api/cxp/reports/suppliers", "GET", 119),
            ("api/cxp/reports/invoice-records", "GET", 73), ("api/cxp/reports/pending", "GET", 74), ("api/cxp/reports/payments", "GET", 75),
            ("api/cxp/reports/notes", "GET", 76), ("api/banks/reports/movements", "GET", 429), ("api/banks/reports/check-requests", "GET", 451),
            ("api/banks/reports/checks", "GET", 452), ("api/petty-cash/expenses", "POST", 72),
        ];
        foreach (var (ruta, metodo, codigo) in esperadas)
        {
            var endpoint = Assert.Single(endpoints, e => e.RoutePattern.RawText == ruta &&
                e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains(metodo) == true);
            Assert.Equal(codigo, endpoint.Metadata.GetMetadata<RequireAccessAttribute>()!.Code);
        }

        Assert.DoesNotContain(endpoints, e => e.RoutePattern.RawText is "api/cxp/registros" or "api/cxp/egresos" or "api/banks/registers" &&
            e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains("POST") == true);
    }

    [Fact]
    public async Task PagoAutenticadoUsaElUsuarioDeLaSesionYNoTocaSql()
    {
        var fake = new FakeCxp();
        using var api = new CancellationApiTestFactory(services =>
        {
            services.RemoveAll<ICxpProcesses>();
            services.AddSingleton<ICxpProcesses>(fake);
        });
        using var client = api.CreateClient();
        api.Repository.Permissions = [new AccessGrant(69, "PAGOS", true, true, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);
        await CancellationApiTestFactory.AddCsrfAsync(client);

        var response = await client.PostAsJsonAsync("/api/cxp/procesos/pagos", new { fecha = "2026-11-05", suplidor = 30, codusu = 1, facturas = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(9001, fake.Usuario);
        Assert.Equal(0, api.Sql.OpenCount);

        var sinPermiso = await client.PostAsJsonAsync("/api/cxp/procesos/registros", new { fecha = "2026-11-05" });
        Assert.Equal(HttpStatusCode.Forbidden, sinPermiso.StatusCode);
        Assert.Equal(1, fake.Llamadas);
    }

    [Fact]
    public async Task AnonimoNoLlegaALosProcesos()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/cxp/procesos/contexto")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/banks/reports/checks?desde=2026-01-01&hasta=2026-01-31")).StatusCode);
    }

    private static Dictionary<string, object?> Row(params (string Key, object? Value)[] values) =>
        values.ToDictionary(v => v.Key, v => v.Value, StringComparer.OrdinalIgnoreCase);

    private sealed class FakeCxp : ICxpProcesses
    {
        internal int Usuario { get; private set; }
        internal int Llamadas { get; private set; }

        private Task<Result<DocumentoGuardado>> Guardar(int user)
        {
            Usuario = user;
            Llamadas++;
            return Task.FromResult(Result<DocumentoGuardado>.Success(new DocumentoGuardado("QA0000001")));
        }

        public Task<Result<CxpProcesosContexto>> GetContextAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<CxpCuentaContableItem>>> SearchAccountsAsync(string? search, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<CxpSuplidorResumen>> GetSupplierAsync(int supplierId, int currency, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<CxpFacturaPendiente>>> GetPendingInvoicesAsync(int supplierId, int currency, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<CxpFacturaPendiente>>> GetSupplierInvoicesAsync(int supplierId, int currency, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<CxpAdelantoPendiente>>> GetPendingAdvancesAsync(int supplierId, int currency, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<CxpRegistroDetalle>> GetRecordAsync(string number, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<DocumentoGuardado>> CreateRecordAsync(RegistroFacturaInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> UpdateRecordAsync(string number, RegistroFacturaInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> CancelRecordAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<PagedResult<CxpPagoResumen>>> GetPaymentsAsync(CxpPagoFiltro filter, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<CxpPagoDetalle>> GetPaymentAsync(string number, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<DocumentoGuardado>> CreatePaymentAsync(PagoFacturasInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> CancelPaymentAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> CreateAdvanceAsync(PagoAdelantadoInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> ApplyAdvancesAsync(AplicacionAdelantosInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> CreateNoteAsync(NotaDebCreInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> CancelNoteAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> CreateExpenseAsync(EgresoInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> UpdateExpenseAsync(string number, EgresoInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> CancelExpenseAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> CreateCheckRequestAsync(SolicitudChequeInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> UpdateCheckRequestAsync(string number, SolicitudChequeInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
        public Task<Result<DocumentoGuardado>> CancelCheckRequestAsync(string number, CancelacionInput input, int user, CancellationToken cancellationToken = default) => Guardar(user);
    }
}
