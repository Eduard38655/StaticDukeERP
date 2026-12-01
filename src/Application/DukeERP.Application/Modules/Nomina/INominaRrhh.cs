using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Nomina;

/// <summary>
/// Recursos humanos sobre los pa_nom_empleados_* existentes (llamados tal cual). Las tablas que esos SP usan
/// pueden no existir: antes de ejecutar se verifica la tabla y se devuelve <see cref="RrhhErrors.TablaInexistente"/>.
/// </summary>
public interface INominaRrhh
{
    Task<IReadOnlyList<DisponibilidadRrhh>> DisponibilidadAsync(CancellationToken cancellationToken = default);

    // Vacaciones: solicitud → aprobación → registro (pago).
    Task<DerechoVacaciones?> DerechoVacacionesAsync(int codigoEmpleado, DateTime aLaFecha, CancellationToken cancellationToken = default);
    Task<ListaRrhh<SolicitudVacaciones>> SolicitudesAsync(int? codigoEmpleado, bool soloPendientes, CancellationToken cancellationToken = default);
    Task<Result<int>> GuardarSolicitudAsync(int? registro, SolicitudVacacionesCommand command, CancellationToken cancellationToken = default);
    Task<Result<int>> AprobarSolicitudAsync(int solicitud, AprobacionVacacionesCommand command, CancellationToken cancellationToken = default);
    Task<ListaRrhh<RegistroVacaciones>> RegistrosVacacionesAsync(int? codigoEmpleado, CancellationToken cancellationToken = default);
    Task<Result<int>> GuardarRegistroVacacionesAsync(int? registro, RegistroVacacionesCommand command, CancellationToken cancellationToken = default);

    // Licencias, permisos, ausencias y capacitación.
    Task<ListaRrhh<NovedadRrhh>> NovedadesAsync(NovedadRrhhTipo tipo, int? codigoEmpleado, CancellationToken cancellationToken = default);
    Task<Result<int>> GuardarNovedadAsync(NovedadRrhhTipo tipo, int? registro, NovedadRrhhCommand command, CancellationToken cancellationToken = default);

    // Cambio de sueldo (historial).
    Task<ListaRrhh<CambioSueldo>> CambiosSueldoAsync(int? codigoEmpleado, CancellationToken cancellationToken = default);
    Task<Result<int>> CambiarSueldoAsync(CambioSueldoCommand command, CancellationToken cancellationToken = default);

    // Salida / despido (nomdbfempleados.fecsal, motsal).
    Task<IReadOnlyList<SalidaEmpleado>> SalidasAsync(DateTime? desde, DateTime? hasta, int? codigoEmpleado, CancellationToken cancellationToken = default);
    Task<Result<SalidaEmpleado>> RegistrarSalidaAsync(int codigoEmpleado, SalidaEmpleadoCommand command, CancellationToken cancellationToken = default);

    // Balance (pa_nom_empleados_balance), cobros manuales (pa_nom_cobros_prestamos_empleados) y regalía.
    Task<BalanceEmpleadoRrhh?> BalanceAsync(int codigoEmpleado, CancellationToken cancellationToken = default);
    Task<Result<int>> RegistrarCobroAsync(CobroPrestamoCommand command, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RegaliaEmpleado>> RegaliaAsync(int anio, int? tipoNomina, bool incluirInactivos, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReciboRegalia>> RecibosRegaliaAsync(int numeroNomina, CancellationToken cancellationToken = default);
}
