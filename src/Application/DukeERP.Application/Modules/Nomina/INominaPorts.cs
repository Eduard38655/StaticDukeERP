using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Nomina;

/// <summary>501–505 y 529: catálogos de nómina (escritura Dapper directa con bloqueo: no existen SP).</summary>
public interface INominaCatalogos
{
    Task<IReadOnlyList<CatalogoNomina>> ListarCatalogoAsync(CatalogoNominaTipo tipo, CancellationToken cancellationToken = default);
    Task<Result<CatalogoNomina>> CrearCatalogoAsync(CatalogoNominaTipo tipo, CatalogoNominaCommand command, CancellationToken cancellationToken = default);
    Task<Result<CatalogoNomina>> ActualizarCatalogoAsync(CatalogoNominaTipo tipo, int codigo, CatalogoNominaCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HorarioNomina>> ListarHorariosAsync(CancellationToken cancellationToken = default);
    Task<Result<HorarioNomina>> CrearHorarioAsync(HorarioNominaCommand command, CancellationToken cancellationToken = default);
    Task<Result<HorarioNomina>> ActualizarHorarioAsync(int codigo, HorarioNominaCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TipoIngresoDeduccion>> ListarTiposAsync(CancellationToken cancellationToken = default);
    Task<Result<TipoIngresoDeduccion>> CrearTipoAsync(TipoIngresoDeduccionCommand command, CancellationToken cancellationToken = default);
    Task<Result<TipoIngresoDeduccion>> ActualizarTipoAsync(int codigo, TipoIngresoDeduccionCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IngresoDeduccionFijo>> ListarFijosAsync(int codigoEmpleado, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<IngresoDeduccionFijo>>> ReemplazarFijosAsync(int codigoEmpleado, IngresosDeduccionesFijosCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TramoIsr>> ListarIsrAsync(CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<TramoIsr>>> ReemplazarIsrAsync(TablaIsrCommand command, CancellationToken cancellationToken = default);
}

/// <summary>500 / 550: empleados (no hay SP de alta/modificación: escritura directa con bloqueo).</summary>
public interface IEmpleadosNomina
{
    Task<IReadOnlyList<EmpleadoNominaResumen>> ListarResumenAsync(string? search, bool incluirInactivos, CancellationToken cancellationToken = default);
    Task<Result<int>> CrearAsync(EmpleadoNominaCommand command, CancellationToken cancellationToken = default);
    Task<Result<int>> ActualizarAsync(int codigo, EmpleadoNominaCommand command, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EmpleadoReporte>> ReporteAsync(int? nulo, int? departamento, int? tipoNomina, int? mesNacimiento, CancellationToken cancellationToken = default);
}

/// <summary>526 / 576: préstamos (pa_nom_prestamos_empleados) y consultas.</summary>
public interface INominaPrestamos
{
    Task<IReadOnlyList<PrestamoEmpleado>> ListarAsync(int? codigoEmpleado, DateTime? desde, DateTime? hasta, bool incluirAnulados, bool soloConBalance, CancellationToken cancellationToken = default);
    Task<PrestamoEmpleado?> ObtenerAsync(string numero, CancellationToken cancellationToken = default);
    Task<Result<string>> CrearAsync(PrestamoCommand command, CancellationToken cancellationToken = default);
    Task<Result<string>> ActualizarAsync(string numero, PrestamoCommand command, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BalancePrestamoEmpleado>> BalancesAsync(DateTime? aLaFecha, int? codigoEmpleado, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CobroPrestamo>> CobrosAsync(int? codigoEmpleado, DateTime? desde, DateTime? hasta, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CobroPrestamoDetalle>> CobroDetalleAsync(int numeroCobro, CancellationToken cancellationToken = default);
    Task<EstadoPrestamos?> EstadoAsync(int codigoEmpleado, DateTime desde, DateTime hasta, CancellationToken cancellationToken = default);
}

/// <summary>527 / 575: ingresos y deducciones variables (pa_nom_registros).</summary>
public interface INominaRegistros
{
    Task<IReadOnlyList<RegistroVariable>> ListarAsync(DateTime? desde, DateTime? hasta, int? codigoTipo, bool incluirAnulados, CancellationToken cancellationToken = default);
    Task<RegistroVariableDetalle?> ObtenerAsync(int numero, CancellationToken cancellationToken = default);
    Task<Result<int>> CrearAsync(RegistroVariableCommand command, CancellationToken cancellationToken = default);
    Task<Result<int>> ActualizarAsync(int numero, RegistroVariableCommand command, CancellationToken cancellationToken = default);
}

/// <summary>525 / 528 / 551: lectura de insumos, persistencia (pa_nom_nomina) y cierre (pa_nom_nomina_cierre).</summary>
public interface INominaStore
{
    Task<DatosCalculoNomina> CargarDatosCalculoAsync(CalcularNominaRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NominaResumen>> ListarAsync(DateTime? desde, DateTime? hasta, CancellationToken cancellationToken = default);
    Task<NominaDetalle?> ObtenerAsync(int numero, CancellationToken cancellationToken = default);
    Task<Result<int>> GuardarAsync(int? numero, NominaCalculada nomina, string nota, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CuentaContableNomina>> ListarCuentasAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlySet<string>> CuentasValidasAsync(IEnumerable<string> cuentas, CancellationToken cancellationToken = default);
    Task<Result<CierreNominaResultado>> CerrarAsync(
        NominaDetalle nomina,
        CerrarNominaCommand command,
        IReadOnlyList<AsientoNominaLinea>? asiento,
        IReadOnlyList<PrestamoDescontado> prestamos,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NominaHistorialEmpleado>> HistorialAsync(int? codigoEmpleado, DateTime desde, DateTime hasta, CancellationToken cancellationToken = default);
}
