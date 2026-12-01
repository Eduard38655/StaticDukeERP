namespace DukeERP.Application.Modules.Nomina;

// Recursos humanos (amplía Nómina). Ver specs/migration/rrhh-spec.md.

/// <summary>Novedades de empleado con procedimiento pa_nom_empleados_* de parámetros escalares.</summary>
public enum NovedadRrhhTipo
{
    Licencia,
    Permiso,
    Ausencia,
    Capacitacion,
}

/// <summary>Proceso legacy de RR. HH. y si su tabla destino existe en la base conectada.</summary>
public sealed record DisponibilidadRrhh(string Proceso, string Procedimiento, string Tabla, bool Disponible);

/// <summary>Lista de una tabla de RR. HH. que puede no existir: <c>Disponible = false</c> devuelve lista vacía.</summary>
public sealed record ListaRrhh<T>(bool Disponible, string Tabla, IReadOnlyList<T> Registros);

// ---------------------------------------------------------------- Vacaciones

public sealed record DerechoVacaciones(
    int CodigoEmpleado,
    string NombreEmpleado,
    DateTime FechaIngreso,
    DateTime ALaFecha,
    int AniosServicio,
    int MesesServicio,
    decimal DiasCorrespondientes,
    int AnoVacaciones,
    DateTime InicioDevengado,
    DateTime FinalDevengado,
    decimal SueldoMensual,
    decimal SueldoDiario,
    decimal MontoEstimado,
    string Regla);

public sealed record SolicitudVacaciones(
    int Registro,
    DateTime FechaSolicitud,
    int CodigoEmpleado,
    string NombreEmpleado,
    int AnoVacaciones,
    DateTime FechaInicio,
    DateTime FechaFinal,
    int DiasSolicitados,
    string TrabajaVacaciones,
    string Observaciones,
    int Aprobada,
    int AutorizadoPor,
    int Nulo);

public sealed record SolicitudVacacionesCommand
{
    public DateTime FechaSolicitud { get; init; }
    public int CodigoEmpleado { get; init; }
    public int AnoVacaciones { get; init; }
    public DateTime FechaInicio { get; init; }
    public DateTime FechaFinal { get; init; }
    public int DiasSolicitados { get; init; }
    public string TrabajaVacaciones { get; init; } = string.Empty;
    public string Observaciones { get; init; } = string.Empty;

    /// <summary>Lo reemplaza AuthenticatedActorFilter con el usuario autenticado.</summary>
    public int Codusu { get; set; }
}

public sealed record AprobacionVacacionesCommand
{
    public DateTime FechaAprobacion { get; init; }
    public int AutorizadoPor { get; init; }
    public string Observaciones { get; init; } = string.Empty;

    /// <summary>Lo reemplaza AuthenticatedActorFilter con el usuario autenticado.</summary>
    public int Codusu { get; set; }
}

public sealed record RegistroVacaciones(
    int Registro,
    DateTime Fecha,
    int NumeroSolicitud,
    int CodigoEmpleado,
    string NombreEmpleado,
    int BalanceAcumulado,
    int UltimoSalario,
    DateTime InicioDevengado,
    DateTime FinalDevengado,
    decimal SueldoMensual,
    decimal SueldoDiario,
    decimal DiasVacaciones,
    decimal MontoVacaciones,
    decimal DiasPrevios,
    decimal DiasPosterior,
    DateTime FechaPago,
    int Nulo);

/// <summary>El servidor calcula días, sueldo diario y monto desde la solicitud aprobada y la ficha del empleado.</summary>
public sealed record RegistroVacacionesCommand
{
    public DateTime Fecha { get; init; }
    public int NumeroSolicitud { get; init; }
    public DateTime FechaPago { get; init; }
    public decimal DiasPrevios { get; init; }
    public decimal DiasPosterior { get; init; }

    /// <summary>Lo reemplaza AuthenticatedActorFilter con el usuario autenticado.</summary>
    public int Codusu { get; set; }
}

/// <summary>Valores que se envían a pa_nom_empleados_registro_vacaciones.</summary>
public sealed record LiquidacionVacaciones(
    int BalanceAcumulado,
    int UltimoSalario,
    DateTime InicioDevengado,
    DateTime FinalDevengado,
    decimal SueldoMensual,
    decimal SueldoDiario,
    decimal DiasVacaciones,
    decimal MontoVacaciones);

// ---------------------------------------------------------------- Licencias, permisos, ausencias, capacitación

public sealed record NovedadRrhh(
    int Registro,
    NovedadRrhhTipo Tipo,
    int CodigoEmpleado,
    string NombreEmpleado,
    string Descripcion,
    DateTime FechaInicio,
    DateTime FechaFinal,
    int Dias,
    int Horas,
    string CentroEstudios,
    int IdTipo,
    DateTime? FechaAusencia,
    int MedioDia,
    string NotificadoPor,
    string Nota,
    int Nulo);

public sealed record NovedadRrhhCommand
{
    public int CodigoEmpleado { get; init; }
    public string Descripcion { get; init; } = string.Empty;
    public DateTime FechaInicio { get; init; }
    public DateTime FechaFinal { get; init; }

    /// <summary>Licencias y permisos (int, el SP rechaza 0).</summary>
    public int Dias { get; init; }

    /// <summary>Capacitación (int, el SP rechaza 0).</summary>
    public int Horas { get; init; }

    public string CentroEstudios { get; init; } = string.Empty;

    /// <summary>Id_licencia / Id_permiso / Id_ausencia / Id_capacitacion (sin catálogo en la base).</summary>
    public int IdTipo { get; init; }

    public DateTime? FechaAusencia { get; init; }

    /// <summary>Ausencias: 1 día completo, 2 mañana, 3 tarde (el SP exige &gt; 0).</summary>
    public int MedioDia { get; init; }

    public string NotificadoPor { get; init; } = string.Empty;
    public string Nota { get; init; } = string.Empty;

    /// <summary>Lo reemplaza AuthenticatedActorFilter con el usuario autenticado.</summary>
    public int Codusu { get; set; }
}

// ---------------------------------------------------------------- Cambio de sueldo

public sealed record CambioSueldo(
    int Registro,
    int CodigoEmpleado,
    string NombreEmpleado,
    decimal SueldoActual,
    decimal NuevoSueldo,
    int AutorizadoPor,
    string Motivo,
    DateTime FechaRegistro,
    int Nulo);

public sealed record CambioSueldoCommand
{
    public int CodigoEmpleado { get; init; }
    public decimal NuevoSueldo { get; init; }
    public int AutorizadoPor { get; init; }
    public string Motivo { get; init; } = string.Empty;

    /// <summary>Lo reemplaza AuthenticatedActorFilter con el usuario autenticado.</summary>
    public int Codusu { get; set; }
}

// ---------------------------------------------------------------- Salida / despido (motsal, fecsal)

public sealed record SalidaEmpleado(
    int CodigoEmpleado,
    string NombreEmpleado,
    string Cedula,
    string Cargo,
    string Departamento,
    string Telefono,
    DateTime FechaIngreso,
    DateTime? FechaSalida,
    string Motivo,
    decimal Sueldo,
    int Nulo);

public sealed record SalidaEmpleadoCommand
{
    public DateTime FechaSalida { get; init; }
    public string Motivo { get; init; } = string.Empty;

    /// <summary>true (por defecto) inactiva al empleado (nulo = 1) para excluirlo de nóminas.</summary>
    public bool Inactivar { get; init; } = true;
}

// ---------------------------------------------------------------- Balance, cobros, regalía

public sealed record BalanceEmpleadoRrhh(
    int CodigoEmpleado,
    string NombreEmpleado,
    decimal BalanceFicha,
    decimal BalanceProcedimiento,
    decimal BalancePrestamosActivos,
    decimal Cuota);

public sealed record CobroPrestamoLinea(string NumeroPrestamo, decimal Monto);

public sealed record CobroPrestamoCommand
{
    public DateTime Fecha { get; init; }
    public int CodigoEmpleado { get; init; }
    public string Referencia { get; init; } = string.Empty;
    public decimal Efectivo { get; init; }
    public decimal Cheque { get; init; }
    public decimal Tarjeta { get; init; }
    public IReadOnlyList<CobroPrestamoLinea> Lineas { get; init; } = [];

    /// <summary>Lo reemplaza AuthenticatedActorFilter con el usuario autenticado.</summary>
    public int Codusu { get; set; }
}

/// <summary>Préstamo activo validado para el cobro (fecha y balance actuales).</summary>
public sealed record PrestamoParaCobro(string Numero, int CodigoEmpleado, DateTime Fecha, decimal Balance, int Nulo);

public sealed record RegaliaEmpleado(
    int CodigoEmpleado,
    string NombreEmpleado,
    string Cedula,
    string Cargo,
    string Departamento,
    DateTime FechaIngreso,
    decimal SueldoActual,
    int Nominas,
    decimal Devengado,
    decimal Regalia,
    int Nulo);

public sealed record ReciboRegalia(
    int NumeroNomina,
    DateTime FechaInicial,
    DateTime FechaFinal,
    int Nomreg,
    int CodigoEmpleado,
    string NombreEmpleado,
    string Cedula,
    string Cargo,
    string Departamento,
    DateTime FechaIngreso,
    decimal Sueldo,
    decimal Monto);
