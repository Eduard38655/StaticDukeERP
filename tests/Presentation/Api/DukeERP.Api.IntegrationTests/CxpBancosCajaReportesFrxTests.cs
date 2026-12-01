using System.Net;
using System.Net.Http.Json;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.CxpReportes;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Results;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>
/// Tercera ola de reportes FRX (C:\Sistema_SPS\Reports\PorPagar, \Bancos y \CajaChica): cálculos de pie, rutas,
/// permisos y enlace de filtros. Ninguna prueba abre la base de datos (dobles de los servicios de reportes).
/// </summary>
public sealed class CxpBancosCajaReportesFrxTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static Dictionary<string, object?> F(params (string Clave, object? Valor)[] valores) =>
        valores.ToDictionary(v => v.Clave, v => v.Valor, StringComparer.Ordinal);

    [Fact]
    public void PorcentajesDeAntiguedadReplicanCxprepantigueda001()
    {
        var pie = ReportesFrx.PorcentajesAntiguedad(new Dictionary<string, decimal>
        {
            ["de1a15"] = 2169482.75m, ["de16a30"] = 1806048.82m, ["de31a45"] = 2137346.89m, ["de46a60"] = 2279262.06m,
            ["de61a90"] = 2751737.70m, ["mas90"] = 5476105.54m, ["balance"] = 16619983.76m,
        });
        Assert.Equal(["% 1 a 15", "% 16 a 30", "% 31 a 45", "% 46 a 60", "% 61 a 90", "% Más de 90", "% Balance"], pie.Select(p => p.Etiqueta));
        Assert.Equal(13.05m, pie[0].Valor);
        Assert.Equal(32.95m, pie[5].Valor);
        Assert.Equal(100m, pie[6].Valor);
        Assert.All(pie, p => Assert.Equal("porcentaje", p.Tipo));
        Assert.All(ReportesFrx.PorcentajesAntiguedad(new Dictionary<string, decimal>()), p => Assert.Equal(0m, p.Valor));
    }

    [Fact]
    public void AcumuladoIgnoraAnuladosYPieDeEstadoCuadra()
    {
        var filas = ReportesFrx.Acumular(
        [
            F(("debito", 0m), ("credito", 100m)),
            F(("debito", 40m), ("credito", 0m), (ReporteBuilder.ClaveNulo, true)),
            F(("debito", 30m), ("credito", 0m)),
        ], "credito", "debito", 10m);
        Assert.Equal([110m, 110m, 80m], filas.Select(f => (decimal)f["acumulado"]!));

        var pie = ReportesFrx.PieEstadoCuenta(771257.96m, 2849478.85m, 1308446.06m);
        Assert.Equal(2312290.75m, pie[^1].Valor);
        Assert.Equal("Bal. anterior", pie[0].Etiqueta);
    }

    [Fact]
    public void PieDeMovimientosPorSuplidorSumaPorTipoDeRegistro()
    {
        // tipo_registro de pa_cxp_movimientos_suplidor: 1 factura, 2 pago, 3 «NOTA DE CREDITO» (tipreg 1), 4 «NOTA DE DEBITO» (tipreg 2).
        var pie = ReportesFrx.PieMovimientosSuplidor(926109.28m,
        [
            F(("tipoRegistro", 1), ("credito", 2849478.85m), ("debito", 0m)),
            F(("tipoRegistro", 2), ("credito", 0m), ("debito", 1302835.47m)),
            F(("tipoRegistro", 3), ("credito", 5610.59m), ("debito", 0m)),
            F(("tipoRegistro", 4), ("credito", 0m), ("debito", 20m)),
        ]);
        var valores = pie.ToDictionary(p => p.Etiqueta, p => p.Valor);
        Assert.Equal(2849478.85m, valores["Más facturas"]);
        Assert.Equal(1302835.47m, valores["Menos pagos"]);
        Assert.Equal(5610.59m, valores["Más notas crédito"]);
        Assert.Equal(20m, valores["Menos notas de débito"]);
        Assert.Equal(1552233.97m, valores["Balance"]);
        Assert.Equal(2478343.25m, valores["Balance con anterior"]);
    }

    [Fact]
    public void ResumenPorCuentaYTotalesPorGastoExcluyenAnulados()
    {
        var cuenta = ReportesFrx.ResumenCuenta("733 BP", 100m,
        [
            F(("debito", 50m), ("credito", 0m)),
            F(("debito", 0m), ("credito", 30m)),
            F(("debito", 0m), ("credito", 999m), (ReporteBuilder.ClaveNulo, true)),
        ]);
        Assert.Equal(120m, cuenta["balance"]);

        var columnas = new[] { new ReporteColumna("monto", "Monto", "moneda", true), new ReporteColumna("itbis", "ITBIS", "moneda", true) };
        var resumen = ReportesFrx.TotalesPorGasto(
        [
            F(("gasto", 2), ("gastoDescripcion", "B"), ("monto", 10m), ("itbis", 1.8m)),
            F(("gasto", 1), ("gastoDescripcion", "A"), ("monto", 5m), ("itbis", 0.9m)),
            F(("gasto", 1), ("gastoDescripcion", "A"), ("monto", 7m), ("itbis", 0m), (ReporteBuilder.ClaveNulo, true)),
        ], columnas);
        Assert.Equal(["01 · A", "02 · B"], resumen.Select(g => g.Titulo));
        Assert.Equal(5m, resumen[0].Totales["monto"]);
        Assert.All(resumen, g => Assert.Empty(g.Filas));
        Assert.Equal("Uno dos", ReportesFrx.UnirNotas(" Uno ", null, "", "dos"));
    }

    [Fact]
    public void RutasYPermisosDeLosReportesNuevos()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToArray();
        (string Ruta, int Codigo, int[] Alternativos)[] esperadas =
        [
            ("api/cxp/reports/supplier-history", 74, [119, 79, 80]),
            ("api/cxp/reports/supplier-movements", 74, [119]),
            ("api/cxp/reports/invoice-movements", 74, [79]),
            ("api/cxp/reports/minor-expenses", 72, []),
            ("api/petty-cash/reports/expenses", 72, []),
            ("api/petty-cash/reports/invoices", 72, []),
            ("api/petty-cash/reports/replenishments", 72, []),
            ("api/petty-cash/reports/credit-notes", 72, []),
        ];
        foreach (var (ruta, codigo, alternativos) in esperadas)
        {
            var endpoint = Assert.Single(endpoints, e => e.RoutePattern.RawText == ruta &&
                e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains("GET") == true);
            var acceso = endpoint.Metadata.GetMetadata<RequireAccessAttribute>()!;
            Assert.Equal(codigo, acceso.Code);
            Assert.Equal(alternativos, acceso.AlternativeCodes);
        }
    }

    [Fact]
    public async Task CajaChicaEnlazaFiltrosYRespetaElPermiso72SinTocarSql()
    {
        var fake = new FakeCaja();
        using var api = new CancellationApiTestFactory(services =>
        {
            services.RemoveAll<ICajaChicaReports>();
            services.AddSingleton<ICajaChicaReports>(fake);
        });
        using var client = api.CreateClient();
        api.Repository.Permissions = [new AccessGrant(72, "GASTOS MENORES", true, false, false, false, false)];
        await CancellationApiTestFactory.LoginAsync(client);

        var respuesta = await client.GetAsync("/api/petty-cash/reports/credit-notes?numero=15&modo=nota&incluirNulos=false");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<Dictionary<string, object?>>();
        Assert.Equal("cajrepdebcre01", cuerpo!["formato"]?.ToString());
        Assert.Equal("15", fake.Ultimo?.Numero);
        Assert.False(fake.Ultimo?.IncluirNulos);
        Assert.Equal(0, api.Sql.OpenCount);

        // El código 72 no autoriza los reportes de saldos CxP (74 / 119).
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/cxp/reports/supplier-movements?desde=2026-01-01&hasta=2026-01-31")).StatusCode);
        Assert.Equal(0, api.Sql.OpenCount);
    }

    [Fact]
    public async Task AnonimoNoLlegaALosReportesNuevos()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/petty-cash/reports/invoices?desde=2026-01-01&hasta=2026-01-31")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/cxp/reports/invoice-movements?numero=G000010545")).StatusCode);
    }

    private sealed class FakeCaja : ICajaChicaReports
    {
        internal ReporteFiltro? Ultimo { get; private set; }

        private Task<Result<ReporteTabular>> Responder(ReporteFiltro filtro, string formato)
        {
            Ultimo = filtro;
            var reporte = ReporteBuilder.Crear("72", "Prueba", string.Empty, [], []) with { Formato = formato };
            return Task.FromResult(Result<ReporteTabular>.Success(reporte));
        }

        public Task<Result<ReporteTabular>> ExpensesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default) => Responder(filtro, "cajrepgastos001");

        public Task<Result<ReporteTabular>> InvoicesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default) => Responder(filtro, "cajrepregistros001");

        public Task<Result<ReporteTabular>> ReplenishmentsAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default) => Responder(filtro, "cajreprEPOSICION001");

        public Task<Result<ReporteTabular>> CreditNotesAsync(ReporteFiltro filtro, CancellationToken cancellationToken = default) => Responder(filtro, "cajrepdebcre01");
    }
}
