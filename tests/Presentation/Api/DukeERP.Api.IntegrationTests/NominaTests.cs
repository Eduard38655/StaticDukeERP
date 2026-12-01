using System.Reflection;
using DukeERP.Api.Controllers;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Nomina;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Modules.Nomina;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>
/// Nómina: cálculo puro reconstruido de la nómina legacy 1 (valores agregados, sin datos personales),
/// XML de pa_nom_* según sus definiciones, orquestación con dobles y contrato de permisos. Sin BD.
/// </summary>
public sealed class NominaTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly IReadOnlyList<TipoIngresoDeduccion> Tipos =
    [
        Tipo(1, "SUELDO", 1), Tipo(2, "PRESTAMOS", 2), Tipo(3, "AFP", 2, 2.87m), Tipo(4, "SFS", 2, 3.04m),
        Tipo(5, "ISR", 2), Tipo(7, "HORAS EXTRAS", 1), Tipo(8, "DIA NO LABORADO", 2),
    ];

    private static readonly int[] OrdenEsperado = [1, 2, 3, 4, 5];
    private static readonly string[] NodosDetalle = ["Codemp", "Monnom", "Numche", "Numreg"];
    private static readonly string[] OrdenRegistro = ["1", "2"];

    private static TipoIngresoDeduccion Tipo(int codigo, string descripcion, int funcion, decimal porcentaje = 0m, decimal tope = 0m, string cuenta = "") =>
        new(codigo, descripcion, funcion, porcentaje, 0m, tope, cuenta, "", "", "", 1, 0, 0);

    private static EmpleadoParaNomina Empleado(int codigo, decimal sueldo, int sinAfp = 0, int sinArs = 0, int sinIsr = 0, decimal cuota = 0m, decimal balance = 0m) =>
        new(codigo, $"EMPLEADO {codigo}", "000", "CARGO", "DEPTO", "", sueldo, 2, sinAfp, sinArs, sinIsr, cuota, balance);

    private static CalcularNominaRequest Quincena(params AjusteNomina[] ajustes) => new()
    {
        FechaInicial = new DateTime(2025, 1, 1),
        FechaFinal = new DateTime(2025, 1, 15),
        TipoPago = 2,
        Ajustes = ajustes,
    };

    private static NominaCalculada Calcular(CalcularNominaRequest request, IReadOnlyList<EmpleadoParaNomina> empleados,
        IReadOnlyList<ValorEmpleadoTipo>? variables = null, IReadOnlyList<TipoIngresoDeduccion>? tipos = null)
    {
        var resultado = NominaCalculator.Calcular(request, new DatosCalculoNomina(empleados, tipos ?? Tipos, [], variables ?? []));
        Assert.True(resultado.IsSuccess, resultado.Error.Description);
        return resultado.Value!;
    }

    [Fact]
    public void ReproduceLaNominaLegacyQuincenal()
    {
        // Valores agregados de la nómina 1 (2025-01-01..15): sueldo = sueemp/2, AFP 2.87 % y SFS 3.04 % del sueldo,
        // horas extras (registro variable de 250) no cotizan, empleados sin sueldo se incluyen con neto 0.
        var calculo = Calcular(Quincena(),
            [Empleado(1, 39550m), Empleado(2, 26000m), Empleado(3, 0m), Empleado(4, 44750m)],
            [new ValorEmpleadoTipo(1, 7, 250m)]);

        var conExtras = calculo.Empleados.Single(e => e.CodigoEmpleado == 1);
        Assert.Equal(19775m, Valor(conExtras, 1));
        Assert.Equal(567.54m, Valor(conExtras, 3));
        Assert.Equal(601.16m, Valor(conExtras, 4));
        Assert.Equal(250m, Valor(conExtras, 7));
        Assert.Equal(18856.30m, conExtras.Neto);

        Assert.Equal(12231.70m, calculo.Empleados.Single(e => e.CodigoEmpleado == 2).Neto);
        Assert.Equal(21052.64m, calculo.Empleados.Single(e => e.CodigoEmpleado == 4).Neto);
        var sinSueldo = calculo.Empleados.Single(e => e.CodigoEmpleado == 3);
        Assert.Equal(0m, sinSueldo.Neto);
        Assert.Empty(sinSueldo.Desglose);
        Assert.Equal(18856.30m + 12231.70m + 21052.64m, calculo.Total);
        Assert.Equal(calculo.TotalIngresos - calculo.TotalDeducciones, calculo.Total);
    }

    [Fact]
    public void RespetaExencionesYDescuentaPrestamoHastaElBalance()
    {
        var calculo = Calcular(Quincena(),
            [Empleado(1, 20000m, sinAfp: 1, sinArs: 1, cuota: 1500m, balance: 900m), Empleado(2, 20000m, cuota: 500m, balance: 10000m)]);

        var exento = calculo.Empleados.Single(e => e.CodigoEmpleado == 1);
        Assert.Equal(0m, Valor(exento, 3));
        Assert.Equal(0m, Valor(exento, 4));
        Assert.Equal(900m, Valor(exento, 2));
        Assert.Equal(9100m, exento.Neto);
        Assert.Equal(500m, Valor(calculo.Empleados.Single(e => e.CodigoEmpleado == 2), 2));

        var sinPrestamos = Calcular(Quincena() with { DescontarPrestamos = false }, [Empleado(2, 20000m, cuota: 500m, balance: 10000m)]);
        Assert.Equal(0m, Valor(sinPrestamos.Empleados[0], 2));
    }

    [Fact]
    public void IsrSoloPorAjusteManualYAjustesReemplazanValores()
    {
        var calculo = Calcular(Quincena(new AjusteNomina(1, 5, 1234.56m), new AjusteNomina(1, 8, 100m), new AjusteNomina(1, 1, 10000m)),
            [Empleado(1, 30000m)]);
        var empleado = calculo.Empleados[0];
        Assert.Equal(10000m, Valor(empleado, 1));
        Assert.Equal(287m, Valor(empleado, 3)); // AFP recalculada sobre el sueldo ajustado
        Assert.Equal(1234.56m, Valor(empleado, 5));
        Assert.Equal(10000m - 287m - 304m - 1234.56m - 100m, empleado.Neto);

        var sinAjuste = Calcular(Quincena(), [Empleado(1, 30000m)]);
        Assert.Equal(0m, Valor(sinAjuste.Empleados[0], 5));
    }

    [Fact]
    public void RechazaCalculosInvalidos()
    {
        var datos = new DatosCalculoNomina([Empleado(1, 20000m, sinIsr: 1, balance: 100m)], Tipos, [], []);
        Assert.Equal("Nomina.EmpleadoExento", NominaCalculator.Calcular(Quincena(new AjusteNomina(1, 5, 10m)), datos).Error.Code);
        Assert.Equal("Nomina.PrestamoExcedeBalance", NominaCalculator.Calcular(Quincena(new AjusteNomina(1, 2, 500m)), datos).Error.Code);
        Assert.Equal("Nomina.AjusteEmpleadoInvalido", NominaCalculator.Calcular(Quincena(new AjusteNomina(9, 7, 10m)), datos).Error.Code);
        Assert.Equal("Nomina.AjusteTipoInvalido", NominaCalculator.Calcular(Quincena(new AjusteNomina(1, 99, 10m)), datos).Error.Code);
        Assert.Equal("Nomina.NetoNegativo", NominaCalculator.Calcular(Quincena(new AjusteNomina(1, 8, 50000m)), datos).Error.Code);
        Assert.Equal("Nomina.PeriodoInvalido", NominaCalculator.Calcular(Quincena() with { FechaFinal = new DateTime(2024, 12, 1) }, datos).Error.Code);
        Assert.Equal("Nomina.TipoPagoInvalido", NominaCalculator.Calcular(Quincena() with { TipoPago = 4 }, datos).Error.Code);
        Assert.Equal("Nomina.SinEmpleados", NominaCalculator.Calcular(Quincena() with { EmpleadosExcluidos = [1] }, datos).Error.Code);
        Assert.Equal("Nomina.TotalInvalido", NominaCalculator.Calcular(Quincena(), datos with { Empleados = [Empleado(1, 0m)] }).Error.Code);
    }

    [Fact]
    public void AplicaTopeYReglasDeTipoDePagoInferidas()
    {
        var tipos = Tipos.Select(tipo => tipo.Codigo == 3 ? tipo with { Tope = 5000m } : tipo).ToList();
        var calculo = Calcular(Quincena(), [Empleado(1, 30000m)], tipos: tipos);
        Assert.Equal(143.50m, Valor(calculo.Empleados[0], 3));
        Assert.Equal(30000m, NominaCalculator.SueldoPeriodo(30000m, 1));
        Assert.Equal(15000m, NominaCalculator.SueldoPeriodo(30000m, 2));
        Assert.Equal(6923.08m, NominaCalculator.SueldoPeriodo(30000m, 3));
        Assert.NotEmpty(Calcular(Quincena() with { TipoPago = 1 }, [Empleado(1, 30000m)]).Advertencias);
    }

    [Fact]
    public void AsientoDeCierreCuadraYReportaCuentasFaltantes()
    {
        var tipos = new[]
        {
            Tipo(1, "SUELDO", 1, cuenta: "6101"), Tipo(2, "PRESTAMOS", 2, cuenta: "1205"),
            Tipo(3, "AFP", 2, 2.87m, cuenta: "2105"), Tipo(4, "SFS", 2, 3.04m, cuenta: "2106"),
        };
        var calculo = Calcular(Quincena(), [Empleado(1, 20000m, cuota: 500m, balance: 1000m)], tipos: tipos);
        var detalle = Detalle(calculo);
        var validas = new HashSet<string>(["6101", "1205", "2105", "2106", "1101"]);

        var (lineas, faltantes) = NominaContabilidad.ConstruirAsiento(detalle, tipos, "1101", validas);
        Assert.Empty(faltantes);
        Assert.Equal(lineas.Sum(l => l.Debito), lineas.Sum(l => l.Credito));
        Assert.Equal(10000m, lineas.Single(l => l.Cuenta == "6101").Debito);
        Assert.Equal(calculo.Total, lineas.Single(l => l.Cuenta == "1101").Credito);
        Assert.Equal(OrdenEsperado, lineas.Select(l => l.Orden));
        Assert.Equal(500m, NominaContabilidad.PrestamosDescontados(detalle).Single().Monto);

        var (_, sinCuentas) = NominaContabilidad.ConstruirAsiento(detalle, Tipos, null, validas);
        Assert.Contains(sinCuentas, f => f.Contains("cuenta de pago", StringComparison.Ordinal));
        Assert.Contains(sinCuentas, f => f.Contains("no tiene cuenta contable", StringComparison.Ordinal));
    }

    [Fact]
    public void XmlDeNominaContieneLosNodosQueLeePaNomNomina()
    {
        var calculo = Calcular(Quincena() with { TipoNomina = 0 }, [Empleado(1, 20000m), Empleado(2, 0m)]);
        var xml = NominaXml.Nomina(null, calculo, "NOMINA QUINCENA");
        foreach (var nodo in new[] { "Numnom", "Proceso", "Fecini", "Fecfin", "Totnom", "Canemp", "Codtra", "Estnom", "Descot",
                     "Tipnom", "Notnom", "Titingdeducibles", "Codingdeducibles", "Nomreg" })
        {
            Assert.NotNull(xml.Element(nodo));
        }

        Assert.Equal("INSERTAR", xml.Element("Proceso")!.Value);
        Assert.Equal("2025-01-01", xml.Element("Fecini")!.Value);
        Assert.Equal("2", xml.Element("Canemp")!.Value);
        Assert.Equal(2, xml.Elements("Detalle").Count());
        Assert.All(xml.Elements("Detalle"), d => Assert.All(NodosDetalle, n => Assert.NotNull(d.Element(n))));
        Assert.Equal(3, xml.Elements("Desglose").Count()); // sueldo, AFP y SFS del empleado 1; el 2 no tiene desglose
        Assert.Equal("MODIFICAR", NominaXml.Nomina(7, calculo, "").Element("Proceso")!.Value);
        Assert.Equal(calculo.Total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), xml.Element("Totnom")!.Value);
    }

    [Fact]
    public void XmlDeCierrePrestamoYRegistroSiguenLosProcedimientos()
    {
        var resumen = new NominaResumen(4, new DateTime(2025, 1, 1), new DateTime(2025, 1, 15), 100m, 1, 0, 0, "", 0, "");
        var cierre = NominaXml.Cierre(resumen, 2, 15, [new PrestamoDescontado(1, "X", 500m)]);
        Assert.Equal("4", cierre.Element("Numnom")!.Value);
        Assert.Equal("2", cierre.Element("Forpag")!.Value);
        Assert.Equal("NOMINA 4", cierre.Element("Notnom")!.Value);
        Assert.NotNull(cierre.Element("Codtra"));
        Assert.Equal("500.00", cierre.Element("Detalle")!.Element("Monto")!.Value);

        var sinAsiento = NominaXml.Contabilidad(null, 15);
        Assert.Equal(string.Empty, sinAsiento.Element("Codtip")!.Value);
        var asiento = NominaXml.Contabilidad([new AsientoNominaLinea("6101", "SUELDO", 100m, 0m, 1), new AsientoNominaLinea("1101", "NETO", 0m, 100m, 2)], 15);
        Assert.Equal("NO", asiento.Element("Codtip")!.Value);
        Assert.Equal("100.00", asiento.Element("Totdeb")!.Value);
        Assert.Equal(2, asiento.Elements("Detalle").Count());

        var prestamo = NominaXml.Prestamo(null, new PrestamoCommand { Fecha = new DateTime(2025, 2, 1), CodigoEmpleado = 3, Total = 1000m, Cuota = 250m, Nota = "NOTA", Codusu = 9 },
            "EMPLEADO", 1000m, "");
        foreach (var nodo in new[] { "Numpre", "Proceso", "Nomemp", "Notpre", "Fecpre", "Codemp", "Codusu", "Totpre", "Balpre", "Moncuo", "Codtra", "Codtip" })
        {
            Assert.NotNull(prestamo.Element(nodo));
        }

        Assert.Equal("250.00", prestamo.Element("Moncuo")!.Value);

        var comando = new RegistroVariableCommand(new DateTime(2025, 1, 9), 7, [new RegistroVariableLineaCommand(1, 2m, 125m), new RegistroVariableLineaCommand(2, 1m, 10m)]);
        var registro = NominaXml.Registro(null, comando, NominaValidaciones.TotalRegistro(comando));
        Assert.Equal("260.00", registro.Element("Totreg")!.Value);
        Assert.Equal("2", registro.Element("Canemp")!.Value);
        Assert.Equal(OrdenRegistro, registro.Elements("Detalle").Select(d => d.Element("Ordreg")!.Value));
    }

    [Fact]
    public void ValidacionesDeCatalogosYDocumentos()
    {
        Assert.NotNull(NominaValidaciones.Isr(new TablaIsrCommand([new TramoIsr(0, 0m, 100m, 0m), new TramoIsr(0, 50m, 200m, 15m)])));
        Assert.Null(NominaValidaciones.Isr(new TablaIsrCommand([new TramoIsr(0, 0m, 100m, 0m), new TramoIsr(0, 100.01m, 200m, 15m)])));
        Assert.NotNull(NominaValidaciones.Registro(new RegistroVariableCommand(DateTime.Today, 7,
            [new RegistroVariableLineaCommand(1, 1m, 1m), new RegistroVariableLineaCommand(1, 1m, 1m)])));
        Assert.NotNull(NominaValidaciones.Catalogo(new CatalogoNominaCommand(new string('X', 51), 0), 50));
        Assert.NotNull(NominaValidaciones.Tipo(new TipoIngresoDeduccionCommand("X", 3, 0, 0, 0, null, null, null, null, 0, 0, 0)));
        Assert.NotNull(NominaValidaciones.Empleado(new EmpleadoNominaCommand { Nombre = "X", TipoPago = 2, CodigoDepartamento = 1, CodigoHorario = 1, TipoNomina = 1 }));
        Assert.Null(NominaValidaciones.Empleado(new EmpleadoNominaCommand
        {
            Nombre = "X", TipoPago = 2, CodigoDepartamento = 1, CodigoHorario = 1, TipoNomina = 1, FechaIngreso = new DateTime(2025, 1, 1),
        }));
        Assert.NotNull(NominaValidaciones.Prestamo(new PrestamoCommand { CodigoEmpleado = 1, Total = 0m, Fecha = DateTime.Today }));
    }

    [Fact]
    public async Task ServicioNoModificaNiCierraNominasCerradasYExigeCuentas()
    {
        var store = new StoreFalso();
        var servicio = new NominaProcesoService(store, new CatalogosFalsos());

        store.Detalle = Detalle(Calcular(Quincena(), [Empleado(1, 20000m)])) with
        {
            Encabezado = new NominaResumen(1, new DateTime(2025, 1, 1), new DateTime(2025, 1, 15), 100m, 1, 2, 0, "", 0, "0000000001"),
        };
        Assert.Equal("Nomina.NoModificable", (await servicio.GuardarAsync(1, Quincena())).Error.Code);
        Assert.Equal("Nomina.NoModificable", (await servicio.CerrarAsync(1, new CerrarNominaCommand { FormaPago = 1 })).Error.Code);
        Assert.Equal("Nomina.FormaPagoInvalida", (await servicio.CerrarAsync(1, new CerrarNominaCommand { FormaPago = 0 })).Error.Code);

        store.Detalle = store.Detalle with { Encabezado = store.Detalle.Encabezado with { Estado = 0 } };
        var sinCuentas = await servicio.CerrarAsync(1, new CerrarNominaCommand { FormaPago = 1, GenerarAsiento = true, CuentaPago = "1101" });
        Assert.Equal("Nomina.CuentasFaltantes", sinCuentas.Error.Code);
        Assert.Null(store.AsientoEnviado);

        var sinAsiento = await servicio.CerrarAsync(1, new CerrarNominaCommand { FormaPago = 3 });
        Assert.True(sinAsiento.IsSuccess);
        Assert.True(store.Cerrado);

        Assert.True((await servicio.GuardarAsync(null, Quincena())).IsSuccess);
        Assert.Equal(20000m / 2 - 287m - 304m, store.Guardada!.Total);
    }

    [Fact]
    public void AccionesDeNominaTienenPermisoLegacyYRutas()
    {
        var acciones = typeof(PayrollController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.NotEmpty(acciones);
        foreach (var accion in acciones)
        {
            var permiso = accion.GetCustomAttribute<RequireAccessAttribute>();
            Assert.True(permiso is not null && permiso.Code is >= 500 and <= 576, $"{accion.Name} sin permiso de nómina.");
        }

        var rutas = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText).ToHashSet();
        foreach (var ruta in new[]
                 {
                     "api/payroll/employees", "api/payroll/departments", "api/payroll/schedules", "api/payroll/loan-types",
                     "api/payroll/payroll-types", "api/payroll/income-deduction-types", "api/payroll/isr-table", "api/payroll/loans",
                     "api/payroll/records", "api/payroll/runs", "api/payroll/runs/calculate", "api/payroll/runs/{numero:int}/close",
                     "api/payroll/reports/employees", "api/payroll/reports/payroll-history", "api/payroll/loans/statement/{codigoEmpleado:int}",
                 })
        {
            Assert.Contains(ruta, rutas);
        }
    }

    private static decimal Valor(NominaEmpleado empleado, int tipo) =>
        empleado.Desglose.Where(linea => linea.CodigoTipo == tipo).Sum(linea => linea.Valor);

    private static NominaDetalle Detalle(NominaCalculada calculo) =>
        new(new NominaResumen(1, calculo.FechaInicial, calculo.FechaFinal, calculo.Total, calculo.Empleados.Count, 0, 0, "", 0, ""),
            calculo.Empleados);

    private sealed class CatalogosFalsos : INominaCatalogos
    {
        public Task<IReadOnlyList<TipoIngresoDeduccion>> ListarTiposAsync(CancellationToken cancellationToken = default) => Task.FromResult(Tipos);
        public Task<IReadOnlyList<CatalogoNomina>> ListarCatalogoAsync(CatalogoNominaTipo tipo, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<CatalogoNomina>> CrearCatalogoAsync(CatalogoNominaTipo tipo, CatalogoNominaCommand command, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<CatalogoNomina>> ActualizarCatalogoAsync(CatalogoNominaTipo tipo, int codigo, CatalogoNominaCommand command, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<HorarioNomina>> ListarHorariosAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<HorarioNomina>> CrearHorarioAsync(HorarioNominaCommand command, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<HorarioNomina>> ActualizarHorarioAsync(int codigo, HorarioNominaCommand command, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<TipoIngresoDeduccion>> CrearTipoAsync(TipoIngresoDeduccionCommand command, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<TipoIngresoDeduccion>> ActualizarTipoAsync(int codigo, TipoIngresoDeduccionCommand command, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<IngresoDeduccionFijo>> ListarFijosAsync(int codigoEmpleado, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<IngresoDeduccionFijo>>> ReemplazarFijosAsync(int codigoEmpleado, IngresosDeduccionesFijosCommand command, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<TramoIsr>> ListarIsrAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<TramoIsr>>> ReemplazarIsrAsync(TablaIsrCommand command, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class StoreFalso : INominaStore
    {
        public NominaDetalle? Detalle { get; set; }
        public NominaCalculada? Guardada { get; private set; }
        public IReadOnlyList<AsientoNominaLinea>? AsientoEnviado { get; private set; }
        public bool Cerrado { get; private set; }

        public Task<DatosCalculoNomina> CargarDatosCalculoAsync(CalcularNominaRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DatosCalculoNomina([Empleado(1, 20000m)], Tipos, [], []));

        public Task<NominaDetalle?> ObtenerAsync(int numero, CancellationToken cancellationToken = default) => Task.FromResult(Detalle);

        public Task<Result<int>> GuardarAsync(int? numero, NominaCalculada nomina, string nota, CancellationToken cancellationToken = default)
        {
            Guardada = nomina;
            return Task.FromResult(Result<int>.Success(numero ?? 2));
        }

        public Task<IReadOnlySet<string>> CuentasValidasAsync(IEnumerable<string> cuentas, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlySet<string>>(new HashSet<string>(["1101"]));

        public Task<Result<CierreNominaResultado>> CerrarAsync(NominaDetalle nomina, CerrarNominaCommand command,
            IReadOnlyList<AsientoNominaLinea>? asiento, IReadOnlyList<PrestamoDescontado> prestamos, CancellationToken cancellationToken = default)
        {
            AsientoEnviado = asiento;
            Cerrado = true;
            return Task.FromResult(Result<CierreNominaResultado>.Success(new CierreNominaResultado(nomina.Encabezado.Numero, "")));
        }

        public Task<IReadOnlyList<NominaResumen>> ListarAsync(DateTime? desde, DateTime? hasta, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CuentaContableNomina>> ListarCuentasAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<NominaHistorialEmpleado>> HistorialAsync(int? codigoEmpleado, DateTime desde, DateTime hasta, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
