using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.Nomina;

/// <summary>
/// Reglas puras de RR. HH. El legacy calculaba en el cliente FoxPro (sin fuente) y las tablas de vacaciones no
/// existen en la base, así que las reglas siguen el Código de Trabajo dominicano (etiqueta I en la spec).
/// </summary>
public static class RrhhCalculos
{
    /// <summary>Divisor del salario diario (sueldo mensual / 23.83), práctica laboral dominicana (I).</summary>
    public const decimal DivisorSalarioDiario = 23.83m;

    /// <summary>Fecha vacía del legacy FoxPro (fecsal/fecnac = 1900-01-01).</summary>
    public static readonly DateTime FechaVacia = new(1900, 1, 1);

    public static bool EsFechaVacia(DateTime? fecha) => fecha is null || fecha.Value.Date <= FechaVacia;

    /// <summary>Años y meses completos de servicio entre el ingreso y la fecha de corte.</summary>
    public static (int Anios, int Meses) Servicio(DateTime ingreso, DateTime aLaFecha)
    {
        if (aLaFecha.Date < ingreso.Date) return (0, 0);
        var meses = ((aLaFecha.Year - ingreso.Year) * 12) + aLaFecha.Month - ingreso.Month;
        if (aLaFecha.Day < ingreso.Day && !EsUltimoDiaDelMes(aLaFecha)) meses--;
        meses = Math.Max(0, meses);
        return (meses / 12, meses);
    }

    /// <summary>
    /// Días de vacaciones: 14 días laborables tras un año, 18 tras cinco (art. 177); proporcional por meses
    /// completos si no cumple el año (art. 180: 5 meses = 6 días … 11 meses = 12 días; menos de 5 = 0).
    /// </summary>
    public static int DiasVacaciones(int anios, int mesesTotales)
    {
        if (anios >= 5) return 18;
        if (anios >= 1) return 14;
        return mesesTotales >= 5 ? Math.Min(mesesTotales, 11) + 1 : 0;
    }

    public static decimal SueldoDiario(decimal sueldoMensual) => NominaCalculator.Redondear(sueldoMensual / DivisorSalarioDiario);

    public static DerechoVacaciones Derecho(int codigo, string nombre, DateTime ingreso, decimal sueldoMensual, DateTime aLaFecha)
    {
        var (anios, meses) = Servicio(ingreso, aLaFecha);
        var dias = DiasVacaciones(anios, meses);
        DateTime inicio, final;
        if (anios >= 1)
        {
            inicio = ingreso.Date.AddYears(anios - 1);
            final = ingreso.Date.AddYears(anios).AddDays(-1);
        }
        else
        {
            inicio = ingreso.Date;
            final = aLaFecha.Date;
        }

        var diario = SueldoDiario(sueldoMensual);
        var regla = anios >= 5 ? "Art. 177: 18 días laborables (5 años o más)"
            : anios >= 1 ? "Art. 177: 14 días laborables (1 a 4 años)"
            : dias > 0 ? $"Art. 180: proporcional por {meses} meses completos"
            : "Menos de 5 meses de servicio: sin derecho";
        return new DerechoVacaciones(codigo, nombre, ingreso.Date, aLaFecha.Date, anios, meses, dias, final.Year, inicio, final,
            sueldoMensual, diario, NominaCalculator.Redondear(dias * diario), regla);
    }

    /// <summary>Valores del registro (pago) de vacaciones a partir de la solicitud y la ficha (I).</summary>
    public static LiquidacionVacaciones Liquidacion(DerechoVacaciones derecho, int diasSolicitados)
    {
        ArgumentNullException.ThrowIfNull(derecho);
        var dias = Math.Max(0, diasSolicitados);
        return new LiquidacionVacaciones(
            // Ambos parámetros del SP son int: se envían enteros (lección de QA: los Int no aceptan "1.00").
            BalanceAcumulado: (int)Math.Max(0, derecho.DiasCorrespondientes - dias),
            UltimoSalario: (int)Math.Round(derecho.SueldoMensual, 0, MidpointRounding.AwayFromZero),
            derecho.InicioDevengado,
            derecho.FinalDevengado,
            derecho.SueldoMensual,
            derecho.SueldoDiario,
            dias,
            NominaCalculator.Redondear(dias * derecho.SueldoDiario));
    }

    /// <summary>Salario de Navidad: 1/12 del salario ordinario devengado en el año (art. 219; base = tipo 1 SUELDO).</summary>
    public static decimal Regalia(decimal devengado) => NominaCalculator.Redondear(Math.Max(0m, devengado) / 12m);

    /// <summary>Días laborables (lunes a viernes) entre dos fechas: sugerencia de la web, editable (I).</summary>
    public static int DiasLaborables(DateTime inicio, DateTime final)
    {
        var dias = 0;
        for (var dia = inicio.Date; dia <= final.Date; dia = dia.AddDays(1))
        {
            if (dia.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday) dias++;
        }

        return dias;
    }

    private static bool EsUltimoDiaDelMes(DateTime fecha) => fecha.Day == DateTime.DaysInMonth(fecha.Year, fecha.Month);
}

public static class RrhhErrors
{
    public static Error TablaInexistente(string proceso, string procedimiento, string tabla) => Error.Conflict(
        "Rrhh.TablaInexistente",
        $"{proceso} no está disponible: {procedimiento} escribe en dbo.{tabla}, que no existe en esta base de datos. " +
        "DukeERP no modifica la estructura; el administrador de la base debe crear la tabla legacy.");

    public static Error ProcedimientoFallo(string procedimiento) => Error.Failure(
        "Rrhh.ProcedimientoFallo", $"{procedimiento} no confirmó la operación. Revise los datos e intente de nuevo; el detalle técnico quedó en el registro del servidor.");

    public static Error ProcedimientoRechazo(string procedimiento) => Error.Validation(
        "Rrhh.ProcedimientoRechazo", $"{procedimiento} rechazó los datos enviados. Verifique los campos obligatorios.");

    /// <summary>pa_nom_cobros* insertan en nomdbfcobros sin la columna NOT NULL numpre: el SP revierte y no registra nada.</summary>
    public static Error CobroDefectoHeredado { get; } = Error.Conflict(
        "Rrhh.CobroDefectoHeredado",
        "El procedimiento legacy de cobros no pudo guardar: inserta nomdbfcobros sin la columna obligatoria numpre (defecto heredado). " +
        "El cobro no se registró y los balances no cambiaron.");

    public static Error Ocupado { get; } = Error.Conflict("Rrhh.Ocupado", "Otro usuario está registrando este proceso; intente de nuevo.");

    public static Error EmpleadoNoEncontrado(int codigo) => Error.NotFound("Rrhh.EmpleadoNoEncontrado", $"No existe el empleado {codigo}.");

    public static Error RegistroNoEncontrado(string entidad, int registro) => Error.NotFound("Rrhh.RegistroNoEncontrado", $"No existe {entidad} {registro}.");

    public static Error Validacion(string mensaje) => Error.Validation("Rrhh.Validacion", mensaje);
}

public static class RrhhValidaciones
{
    private const int Texto = 100;

    public static Error? Solicitud(SolicitudVacacionesCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CodigoEmpleado <= 0) return RrhhErrors.Validacion("Seleccione el empleado.");
        if (Vacia(command.FechaSolicitud)) return RrhhErrors.Validacion("La fecha de la solicitud es obligatoria.");
        if (Periodo(command.FechaInicio, command.FechaFinal) is { } periodo) return periodo;
        if (command.AnoVacaciones is < 1950 or > 2100) return RrhhErrors.Validacion("El año de vacaciones no es válido.");
        var calendario = (command.FechaFinal.Date - command.FechaInicio.Date).Days + 1;
        if (command.DiasSolicitados <= 0 || command.DiasSolicitados > calendario)
            return RrhhErrors.Validacion($"Los días solicitados deben estar entre 1 y {calendario}.");
        return Largo(command.TrabajaVacaciones, "Trabaja en vacaciones") ?? Largo(command.Observaciones, "Observaciones");
    }

    public static Error? Aprobacion(AprobacionVacacionesCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (Vacia(command.FechaAprobacion)) return RrhhErrors.Validacion("La fecha de aprobación es obligatoria.");
        if (command.AutorizadoPor <= 0) return RrhhErrors.Validacion("Seleccione el empleado que autoriza las vacaciones.");
        return Largo(command.Observaciones, "Observaciones");
    }

    public static Error? Registro(RegistroVacacionesCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.NumeroSolicitud <= 0) return RrhhErrors.Validacion("Seleccione la solicitud de vacaciones.");
        if (Vacia(command.Fecha)) return RrhhErrors.Validacion("La fecha del registro es obligatoria.");
        if (Vacia(command.FechaPago)) return RrhhErrors.Validacion("La fecha de pago es obligatoria.");
        if (command.DiasPrevios < 0 || command.DiasPosterior < 0) return RrhhErrors.Validacion("Los días previos y posteriores no pueden ser negativos.");
        return null;
    }

    public static Error? Novedad(NovedadRrhhTipo tipo, NovedadRrhhCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CodigoEmpleado <= 0) return RrhhErrors.Validacion("Seleccione el empleado.");
        if (Periodo(command.FechaInicio, command.FechaFinal) is { } periodo) return periodo;
        if (command.IdTipo <= 0) return RrhhErrors.Validacion("Seleccione el tipo.");
        switch (tipo)
        {
            case NovedadRrhhTipo.Licencia:
            case NovedadRrhhTipo.Permiso:
                if (string.IsNullOrWhiteSpace(command.Descripcion)) return RrhhErrors.Validacion("La descripción es obligatoria.");
                if (command.Dias <= 0) return RrhhErrors.Validacion("Los días deben ser mayores que cero.");
                break;
            case NovedadRrhhTipo.Capacitacion:
                if (string.IsNullOrWhiteSpace(command.Descripcion)) return RrhhErrors.Validacion("La descripción es obligatoria.");
                if (command.Horas <= 0) return RrhhErrors.Validacion("Las horas deben ser mayores que cero.");
                if (string.IsNullOrWhiteSpace(command.CentroEstudios)) return RrhhErrors.Validacion("El centro de estudios es obligatorio.");
                break;
            case NovedadRrhhTipo.Ausencia:
                if (command.MedioDia is < 1 or > 3) return RrhhErrors.Validacion("Indique si la ausencia es de día completo, mañana o tarde.");
                break;
        }

        return Largo(command.Descripcion, "Descripción") ?? Largo(command.CentroEstudios, "Centro de estudios")
            ?? Largo(command.NotificadoPor, "Notificado por") ?? Largo(command.Nota, "Nota");
    }

    public static Error? CambioSueldo(CambioSueldoCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CodigoEmpleado <= 0) return RrhhErrors.Validacion("Seleccione el empleado.");
        if (command.NuevoSueldo <= 0) return RrhhErrors.Validacion("El nuevo sueldo debe ser mayor que cero.");
        if (command.AutorizadoPor <= 0) return RrhhErrors.Validacion("Seleccione el empleado que autoriza el cambio.");
        if (string.IsNullOrWhiteSpace(command.Motivo)) return RrhhErrors.Validacion("El motivo es obligatorio.");
        return Largo(command.Motivo, "Motivo");
    }

    public static Error? Salida(SalidaEmpleadoCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (Vacia(command.FechaSalida)) return RrhhErrors.Validacion("La fecha de salida es obligatoria.");
        if (string.IsNullOrWhiteSpace(command.Motivo)) return RrhhErrors.Validacion("El motivo de salida es obligatorio.");
        return command.Motivo.Trim().Length > 200 ? RrhhErrors.Validacion("El motivo no puede exceder 200 caracteres.") : null;
    }

    public static Error? Cobro(CobroPrestamoCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CodigoEmpleado <= 0) return RrhhErrors.Validacion("Seleccione el empleado.");
        if (Vacia(command.Fecha)) return RrhhErrors.Validacion("La fecha del cobro es obligatoria.");
        if (command.Lineas is null || command.Lineas.Count == 0) return RrhhErrors.Validacion("Indique al menos un préstamo a cobrar.");
        if (command.Lineas.Any(linea => string.IsNullOrWhiteSpace(linea.NumeroPrestamo) || linea.Monto <= 0))
            return RrhhErrors.Validacion("Cada préstamo debe tener número y un monto mayor que cero.");
        if (command.Lineas.Select(linea => linea.NumeroPrestamo.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != command.Lineas.Count)
            return RrhhErrors.Validacion("No repita el mismo préstamo en el cobro.");
        if (command.Efectivo < 0 || command.Cheque < 0 || command.Tarjeta < 0) return RrhhErrors.Validacion("Las formas de pago no pueden ser negativas.");
        var total = TotalCobro(command);
        var formas = command.Efectivo + command.Cheque + command.Tarjeta;
        if (formas != 0 && formas != total) return RrhhErrors.Validacion("La suma de efectivo, cheque y tarjeta debe ser igual al total cobrado.");
        return (command.Referencia ?? string.Empty).Trim().Length > 10 ? RrhhErrors.Validacion("La referencia no puede exceder 10 caracteres.") : null;
    }

    public static decimal TotalCobro(CobroPrestamoCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return NominaCalculator.Redondear(command.Lineas.Sum(linea => linea.Monto));
    }

    private static bool Vacia(DateTime fecha) => fecha.Date <= RrhhCalculos.FechaVacia;

    private static Error? Periodo(DateTime inicio, DateTime final)
    {
        if (Vacia(inicio) || Vacia(final)) return RrhhErrors.Validacion("Las fechas de inicio y final son obligatorias.");
        return inicio.Date > final.Date ? RrhhErrors.Validacion("La fecha inicial no puede ser posterior a la final.") : null;
    }

    private static Error? Largo(string? valor, string campo) =>
        (valor ?? string.Empty).Trim().Length > Texto ? RrhhErrors.Validacion($"{campo} no puede exceder {Texto} caracteres.") : null;
}
