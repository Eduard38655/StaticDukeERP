using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.Nomina;

public static class NominaErrors
{
    public static Error PeriodoInvalido { get; } = Error.Validation(
        "Nomina.PeriodoInvalido", "La fecha inicial no puede ser posterior a la fecha final.");

    public static Error TipoPagoInvalido { get; } = Error.Validation(
        "Nomina.TipoPagoInvalido", "El tipo de pago debe ser 1, 2 o 3.");

    public static Error SinEmpleados { get; } = Error.Validation(
        "Nomina.SinEmpleados", "No hay empleados activos para el tipo de pago y tipo de nómina seleccionados.");

    public static Error TotalInvalido { get; } = Error.Validation(
        "Nomina.TotalInvalido", "El total de la nómina debe ser mayor que cero.");

    public static Error AjusteNegativo { get; } = Error.Validation(
        "Nomina.AjusteNegativo", "Los valores de ingresos y deducciones no pueden ser negativos.");

    public static Error AjusteEmpleadoInvalido(int codigo) => Error.Validation(
        "Nomina.AjusteEmpleadoInvalido", $"El empleado {codigo} no forma parte de esta nómina.");

    public static Error AjusteTipoInvalido(int codigo) => Error.Validation(
        "Nomina.AjusteTipoInvalido", $"El tipo de ingreso/deducción {codigo} no existe o está anulado.");

    public static Error AjusteEmpleadoExento(int empleado, int tipo) => Error.Validation(
        "Nomina.EmpleadoExento", $"El empleado {empleado} está exento del tipo {tipo}; no se le puede aplicar ese descuento.");

    public static Error PrestamoExcedeBalance(int empleado) => Error.Validation(
        "Nomina.PrestamoExcedeBalance", $"El descuento de préstamo del empleado {empleado} excede su balance pendiente.");

    public static Error NetoNegativo(IEnumerable<string> empleados) => Error.Validation(
        "Nomina.NetoNegativo", "Las deducciones superan los ingresos de: " + string.Join(", ", empleados) + ".");

    public static Error NoEncontrada(int numero) => Error.NotFound(
        "Nomina.NoEncontrada", $"No existe la nómina {numero}.");

    public static Error NoModificable(int numero) => Error.Conflict(
        "Nomina.NoModificable", $"La nómina {numero} está cerrada o anulada y no admite cambios.");

    public static Error FormaPagoInvalida { get; } = Error.Validation(
        "Nomina.FormaPagoInvalida", "Seleccione la forma de pago del cierre (1 efectivo, 2 cheque, 3 transferencia).");

    public static Error CuentasFaltantes(IEnumerable<string> faltantes) => Error.Validation(
        "Nomina.CuentasFaltantes", "No se puede generar el asiento: " + string.Join("; ", faltantes) + ".");

    public static Error ProcedimientoFallo(string procedimiento, string? mensaje) => Error.Failure(
        "Nomina.ProcedimientoFallo",
        string.IsNullOrWhiteSpace(mensaje)
            ? $"{procedimiento} no confirmó la operación."
            : $"{procedimiento}: {mensaje.Trim()}");

    public static Error DescripcionRequerida { get; } = Error.Validation(
        "Nomina.DescripcionRequerida", "La descripción es obligatoria.");

    public static Error DescripcionLarga(int maximo) => Error.Validation(
        "Nomina.DescripcionLarga", $"La descripción no puede exceder {maximo} caracteres.");

    public static Error EstadoInvalido { get; } = Error.Validation(
        "Nomina.EstadoInvalido", "El estado nulo debe ser 0 o 1.");

    public static Error Duplicado { get; } = Error.Conflict(
        "Nomina.Duplicado", "Ya existe un registro con esa descripción.");

    public static Error RegistroNoEncontrado(string entidad, string codigo) => Error.NotFound(
        "Nomina.RegistroNoEncontrado", $"No existe {entidad} {codigo}.");

    public static Error Validacion(string mensaje) => Error.Validation("Nomina.Validacion", mensaje);
}
