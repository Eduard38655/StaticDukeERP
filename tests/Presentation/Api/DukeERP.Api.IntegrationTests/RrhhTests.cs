using System.Reflection;
using DukeERP.Api.Controllers;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Nomina;
using DukeERP.Infrastructure.Modules.Nomina;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>
/// RR. HH.: reglas puras (vacaciones, regalía), validaciones, parámetros de los pa_nom_empleados_* según sus
/// definiciones, XML de pa_nom_cobros_prestamos_empleados, interpretación de resultados y permisos. Sin BD.
/// </summary>
public sealed class RrhhTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] ParametrosSolicitud =
        ["nRegistro", "cFecha_solicitud", "nCodigo_empleado", "nAno_vacaciones", "cFecha_inicio", "cFecha_final", "nDias_solicitados",
         "cTrabaja_vacaciones", "cObservaciones", "nUsuario_registro", "cProceso"];

    private static readonly string[] ParametrosAprobacion =
        ["nRegistro", "cProceso", "nCodigo_empleado", "nNumero_solicitud", "cFecha_aprobacion", "cObservaciones", "nAutorizado_por", "nUsuario_registro"];

    private static readonly string[] ParametrosRegistro =
        ["nRegistro", "cFecha", "nNumero_solicitud", "nBalance_acumulado", "nUltimo_salario", "cFecha_inicio", "cFecha_final", "nSueldo_mensual",
         "nSueldo_diario", "nDias_vacaciones", "nMonto_vacaciones", "nDias_previos", "nDias_posterior", "cFecha_pago", "nUsuario_registro", "cProceso"];

    private static readonly string[] ParametrosAusencia =
        ["nRegistro", "cFecha_ausencia", "nCodigo_empleado", "nId_ausencia", "cFecha_inicio", "cFecha_final", "nMedio_dia", "cNotificado_por",
         "cNota", "nUsuario_registro", "cProceso"];

    private static readonly string[] ParametrosLicencia =
        ["nRegistro", "nCodigo_empleado", "cDescripcion", "cFecha_inicio", "cFecha_final", "ndias", "nId_licencia", "nUsuario_registro", "cProceso"];

    private static readonly string[] ParametrosPermiso =
        ["nRegistro", "nCodigo_empleado", "cDescripcion", "cFecha_inicio", "cFecha_final", "ndias", "nId_permiso", "nUsuario_registro", "cProceso"];

    private static readonly string[] ParametrosCapacitacion =
        ["nRegistro", "nCodigo_empleado", "cDescripcion", "cFecha_inicio", "cFecha_final", "nHoras", "cCentro_estudios", "nId_capacitacion",
         "nUsuario_registro", "cProceso"];

    private static readonly string[] ParametrosCambioSueldo =
        ["nRegistro", "nCodigo_empleado", "nsueldo_actual", "nNuevo_sueldo", "nAutorizado_por", "cMotivo", "nUsuario_registro", "cProceso"];

    private static readonly string[] NodosCobro = ["Nomemp", "Feccob", "Codemp", "Codusu", "Totcob", "Numref", "Totefe", "Totche", "Tottar"];
    private static readonly string[] NodosDetalleCobro = ["Numpre", "Moncob", "Fecpre", "Balpre"];

    [Theory]
    [InlineData("2025-01-10", "2025-06-09", 0, 4, 0)]
    [InlineData("2025-01-10", "2025-06-10", 0, 5, 6)]
    [InlineData("2025-01-10", "2025-12-10", 0, 11, 12)]
    [InlineData("2025-01-10", "2026-01-10", 1, 12, 14)]
    [InlineData("2020-03-01", "2025-02-28", 4, 59, 14)]
    [InlineData("2020-03-01", "2025-03-01", 5, 60, 18)]
    [InlineData("2025-01-31", "2025-06-30", 0, 5, 6)]
    public void DiasDeVacacionesSiguenElCodigoDeTrabajo(string ingreso, string corte, int anios, int meses, int dias)
    {
        var servicio = RrhhCalculos.Servicio(DateTime.Parse(ingreso, System.Globalization.CultureInfo.InvariantCulture), DateTime.Parse(corte, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal((anios, meses), servicio);
        Assert.Equal(dias, RrhhCalculos.DiasVacaciones(servicio.Anios, servicio.Meses));
    }

    [Fact]
    public void DerechoYLiquidacionEnvianEnterosDondeElSpLosExige()
    {
        var derecho = RrhhCalculos.Derecho(7, "EMPLEADO 7", new DateTime(2022, 4, 15), 25000m, new DateTime(2025, 5, 1));
        Assert.Equal(3, derecho.AniosServicio);
        Assert.Equal(14, derecho.DiasCorrespondientes);
        Assert.Equal(new DateTime(2024, 4, 15), derecho.InicioDevengado);
        Assert.Equal(new DateTime(2025, 4, 14), derecho.FinalDevengado);
        Assert.Equal(2025, derecho.AnoVacaciones);
        Assert.Equal(1049.10m, derecho.SueldoDiario); // 25,000 / 23.83
        Assert.Equal(14687.40m, derecho.MontoEstimado);

        var liquidacion = RrhhCalculos.Liquidacion(derecho with { SueldoMensual = 25000.50m }, 10);
        Assert.Equal(4, liquidacion.BalanceAcumulado);
        Assert.Equal(25001, liquidacion.UltimoSalario);
        Assert.Equal(10m * derecho.SueldoDiario, liquidacion.MontoVacaciones);
    }

    [Fact]
    public void RegaliaEsUnDozavoDelSalarioOrdinario()
    {
        Assert.Equal(20000m, RrhhCalculos.Regalia(240000m));
        Assert.Equal(19291.67m, RrhhCalculos.Regalia(231500m));
        Assert.Equal(0m, RrhhCalculos.Regalia(-5m));
        Assert.Equal(5, RrhhCalculos.DiasLaborables(new DateTime(2026, 11, 2), new DateTime(2026, 11, 8)));
        Assert.True(RrhhCalculos.EsFechaVacia(new DateTime(1900, 1, 1)));
    }

    [Fact]
    public void ValidacionesRechazanDatosQueElSpTambienRechazaria()
    {
        var solicitud = new SolicitudVacacionesCommand
        {
            FechaSolicitud = new DateTime(2026, 11, 1), CodigoEmpleado = 3, AnoVacaciones = 2026,
            FechaInicio = new DateTime(2026, 11, 2), FechaFinal = new DateTime(2026, 11, 6), DiasSolicitados = 5,
        };
        Assert.Null(RrhhValidaciones.Solicitud(solicitud));
        Assert.NotNull(RrhhValidaciones.Solicitud(solicitud with { DiasSolicitados = 6 }));
        Assert.NotNull(RrhhValidaciones.Solicitud(solicitud with { FechaFinal = new DateTime(2026, 11, 1) }));
        Assert.NotNull(RrhhValidaciones.Aprobacion(new AprobacionVacacionesCommand { FechaAprobacion = DateTime.Today }));

        var licencia = new NovedadRrhhCommand
        {
            CodigoEmpleado = 3, Descripcion = "LICENCIA", FechaInicio = new DateTime(2026, 1, 1), FechaFinal = new DateTime(2026, 1, 3), Dias = 3, IdTipo = 1,
        };
        Assert.Null(RrhhValidaciones.Novedad(NovedadRrhhTipo.Licencia, licencia));
        Assert.NotNull(RrhhValidaciones.Novedad(NovedadRrhhTipo.Licencia, licencia with { Dias = 0 }));
        Assert.NotNull(RrhhValidaciones.Novedad(NovedadRrhhTipo.Capacitacion, licencia));
        Assert.NotNull(RrhhValidaciones.Novedad(NovedadRrhhTipo.Ausencia, licencia));
        Assert.Null(RrhhValidaciones.Novedad(NovedadRrhhTipo.Ausencia, licencia with { MedioDia = 1 }));

        Assert.NotNull(RrhhValidaciones.CambioSueldo(new CambioSueldoCommand { CodigoEmpleado = 1, NuevoSueldo = 1000m, Motivo = "AUMENTO" }));
        Assert.NotNull(RrhhValidaciones.Salida(new SalidaEmpleadoCommand { FechaSalida = new DateTime(2026, 1, 1) }));

        var cobro = new CobroPrestamoCommand
        {
            Fecha = new DateTime(2026, 11, 5), CodigoEmpleado = 3, Lineas = [new("M000000001", 100m), new("M000000002", 50m)],
        };
        Assert.Null(RrhhValidaciones.Cobro(cobro));
        Assert.Equal(150m, RrhhValidaciones.TotalCobro(cobro));
        Assert.NotNull(RrhhValidaciones.Cobro(cobro with { Efectivo = 100m }));
        Assert.Null(RrhhValidaciones.Cobro(cobro with { Efectivo = 100m, Cheque = 50m }));
        Assert.NotNull(RrhhValidaciones.Cobro(cobro with { Lineas = [new("M000000001", 100m), new("m000000001", 1m)] }));
    }

    [Fact]
    public void ParametrosCoincidenConLasFirmasDeLosProcedimientos()
    {
        var solicitud = new SolicitudVacacionesCommand { FechaSolicitud = DateTime.Today, CodigoEmpleado = 3, Codusu = 7 };
        Assert.Equal(ParametrosSolicitud.Order(), RrhhParametros.Solicitud(0, solicitud).ParameterNames.Order());
        Assert.Equal("INSERTAR", RrhhParametros.Solicitud(0, solicitud).Get<string>("cProceso"));
        Assert.Equal("MODIFICAR", RrhhParametros.Solicitud(4, solicitud).Get<string>("cProceso"));
        Assert.Equal(ParametrosAprobacion.Order(), RrhhParametros.Aprobacion(1, 3, new AprobacionVacacionesCommand()).ParameterNames.Order());

        var liquidacion = new LiquidacionVacaciones(4, 25001, DateTime.Today, DateTime.Today, 25000m, 1049.10m, 10m, 10491m);
        var registro = RrhhParametros.RegistroVacaciones(0, new RegistroVacacionesCommand { NumeroSolicitud = 1 }, liquidacion);
        Assert.Equal(ParametrosRegistro.Order(), registro.ParameterNames.Order());
        Assert.IsType<int>(registro.Get<object>("nUltimo_salario"));
        Assert.IsType<int>(registro.Get<object>("nBalance_acumulado"));

        var novedad = new NovedadRrhhCommand { CodigoEmpleado = 3 };
        Assert.Equal(ParametrosAusencia.Order(), RrhhParametros.Novedad(NovedadRrhhTipo.Ausencia, 0, novedad).ParameterNames.Order());
        Assert.Equal(ParametrosLicencia.Order(), RrhhParametros.Novedad(NovedadRrhhTipo.Licencia, 0, novedad).ParameterNames.Order());
        Assert.Equal(ParametrosPermiso.Order(), RrhhParametros.Novedad(NovedadRrhhTipo.Permiso, 0, novedad).ParameterNames.Order());
        Assert.Equal(ParametrosCapacitacion.Order(), RrhhParametros.Novedad(NovedadRrhhTipo.Capacitacion, 0, novedad).ParameterNames.Order());
        Assert.Equal(ParametrosCambioSueldo.Order(), RrhhParametros.CambioSueldo(1000m, new CambioSueldoCommand()).ParameterNames.Order());
    }

    [Fact]
    public void XmlDeCobroSigueAlProcedimientoYEnviaEnterosSinDecimales()
    {
        var cobro = new CobroPrestamoCommand
        {
            Fecha = new DateTime(2026, 11, 5), CodigoEmpleado = 3, Referencia = "REF-1", Codusu = 7,
            Lineas = [new("M000000001", 100m), new("M000000002", 50.5m)],
        };
        var prestamos = new[]
        {
            new PrestamoParaCobro("M000000001", 3, new DateTime(2026, 1, 1), 500m, 0),
            new PrestamoParaCobro("M000000002", 3, new DateTime(2026, 2, 1), 60m, 0),
        };
        var xml = RrhhParametros.CobroXml(cobro, "EMPLEADO 3", prestamos);
        Assert.Equal("Encabezado", xml.Name.LocalName);
        Assert.Equal(NodosCobro, xml.Elements().Where(nodo => nodo.Name != "Detalle").Select(nodo => nodo.Name.LocalName));
        Assert.Equal("3", xml.Element("Codemp")!.Value);
        Assert.Equal("7", xml.Element("Codusu")!.Value);
        Assert.Equal("150.50", xml.Element("Totcob")!.Value);
        Assert.Equal("150.50", xml.Element("Totefe")!.Value);
        Assert.Equal("2026-11-05", xml.Element("Feccob")!.Value);
        var detalles = xml.Elements("Detalle").ToList();
        Assert.Equal(2, detalles.Count);
        Assert.Equal(NodosDetalleCobro, detalles[0].Elements().Select(nodo => nodo.Name.LocalName));
        Assert.Equal("50.50", detalles[1].Element("Balpre")!.Value);
        Assert.Equal("2026-02-01", detalles[1].Element("Fecpre")!.Value);
    }

    [Fact]
    public void InterpretaRetornoValidacionYErrorTecnico()
    {
        Assert.Equal(5, RrhhResultadoSp.Interpretar([Fila(("Retorno", 5))]).Numero);
        var rechazo = RrhhResultadoSp.Interpretar([Fila(("Retorno", -1), ("cErrorMessage", "Error: El código del empleado no es válido."))]);
        Assert.Null(rechazo.Numero);
        Assert.False(rechazo.Tecnico);
        var tecnico = RrhhResultadoSp.Interpretar([Fila(("Retorno", 0), ("cErrorNumber", 515), ("cErrorMessage", "Cannot insert the value NULL into column 'numpre'"))]);
        Assert.Null(tecnico.Numero);
        Assert.True(tecnico.Tecnico);
        Assert.Contains("numpre", tecnico.Mensaje, StringComparison.Ordinal);
        Assert.Null(RrhhResultadoSp.Interpretar([]).Numero);
    }

    [Fact]
    public void AccionesDeRrhhTienenPermisoLegacyYRutas()
    {
        var acciones = typeof(HumanResourcesController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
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
                     "api/payroll/hr/availability", "api/payroll/hr/vacations/requests", "api/payroll/hr/vacations/requests/{registro:int}/approve",
                     "api/payroll/hr/vacations/records", "api/payroll/hr/vacations/entitlement/{codigoEmpleado:int}", "api/payroll/hr/leaves/{tipo}",
                     "api/payroll/hr/salary-changes", "api/payroll/hr/separations", "api/payroll/hr/employees/{codigo:int}/separation",
                     "api/payroll/hr/employees/{codigo:int}/balance", "api/payroll/hr/loan-payments", "api/payroll/hr/christmas-bonus",
                     "api/payroll/hr/christmas-bonus/receipts/{numeroNomina:int}",
                 })
        {
            Assert.Contains(ruta, rutas);
        }

        Assert.NotNull(factory.Services.CreateScope().ServiceProvider.GetService<INominaRrhh>());
    }

    [Fact]
    public void ProcesosDeclaranTablaYProcedimiento()
    {
        Assert.All(RrhhTablas.Procesos, proceso =>
        {
            Assert.StartsWith("pa_nom_", proceso.Procedimiento, StringComparison.Ordinal);
            Assert.StartsWith("nomdbf", proceso.Tabla, StringComparison.Ordinal);
        });
        Assert.Contains("TablaInexistente", RrhhErrors.TablaInexistente("x", "y", "z").Code, StringComparison.Ordinal);
    }

    private static Dictionary<string, object?> Fila(params (string Columna, object Valor)[] columnas) =>
        columnas.ToDictionary(item => item.Columna, item => (object?)item.Valor, StringComparer.OrdinalIgnoreCase);
}
