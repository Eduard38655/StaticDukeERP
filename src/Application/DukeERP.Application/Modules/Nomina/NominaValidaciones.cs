using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.Nomina;

/// <summary>Validaciones puras previas a escribir: longitudes según las columnas reales de nomdbf*.</summary>
public static class NominaValidaciones
{
    public static Error? Catalogo(CatalogoNominaCommand? command, int longitudMaxima)
    {
        if (command is null || string.IsNullOrWhiteSpace(command.Descripcion)) return NominaErrors.DescripcionRequerida;
        if (command.Descripcion.Trim().Length > longitudMaxima) return NominaErrors.DescripcionLarga(longitudMaxima);
        return command.Nulo is 0 or 1 ? null : NominaErrors.EstadoInvalido;
    }

    public static Error? Horario(HorarioNominaCommand? command)
    {
        if (command is null || string.IsNullOrWhiteSpace(command.Descripcion)) return NominaErrors.DescripcionRequerida;
        if (command.Descripcion.Trim().Length > 50) return NominaErrors.DescripcionLarga(50);
        foreach (var hora in new[] { command.EntradaManana, command.SalidaManana, command.EntradaTarde, command.SalidaTarde })
        {
            if ((hora ?? string.Empty).Trim().Length > 10)
            {
                return NominaErrors.Validacion("Las horas del horario no pueden exceder 10 caracteres (ej. 08:00).");
            }
        }

        return command.Nulo is 0 or 1 ? null : NominaErrors.EstadoInvalido;
    }

    public static Error? Tipo(TipoIngresoDeduccionCommand? command)
    {
        if (command is null || string.IsNullOrWhiteSpace(command.Descripcion)) return NominaErrors.DescripcionRequerida;
        if (command.Descripcion.Trim().Length > 40) return NominaErrors.DescripcionLarga(40);
        if (command.Funcion is not (NominaCalculator.FuncionIngreso or NominaCalculator.FuncionDeduccion))
        {
            return NominaErrors.Validacion("La función debe ser 1 (ingreso) o 2 (deducción).");
        }

        if (command.PorcentajeEmpleado is < 0 or > 100 || command.PorcentajeCompania is < 0 or > 100)
        {
            return NominaErrors.Validacion("Los porcentajes deben estar entre 0 y 100.");
        }

        if (command.Tope < 0) return NominaErrors.Validacion("El tope no puede ser negativo.");
        if ((command.CuentaContable ?? string.Empty).Trim().Length > 25)
        {
            return NominaErrors.Validacion("La cuenta contable no puede exceder 25 caracteres.");
        }

        if ((command.Representante ?? string.Empty).Trim().Length > 70 ||
            (command.TelefonoRepresentante ?? string.Empty).Trim().Length > 50 ||
            (command.CelularRepresentante ?? string.Empty).Trim().Length > 50)
        {
            return NominaErrors.Validacion("Los datos del representante exceden la longitud permitida.");
        }

        if (command.CotizableIsr is not (0 or 1) || command.AplicaDeduccion is not (0 or 1))
        {
            return NominaErrors.Validacion("Cotizable ISR y aplica deducción deben ser 0 o 1.");
        }

        return command.Nulo is 0 or 1 ? null : NominaErrors.EstadoInvalido;
    }

    public static Error? Fijos(IngresosDeduccionesFijosCommand? command)
    {
        if (command is null) return NominaErrors.Validacion("Debe enviar las líneas de ingresos/deducciones fijos.");
        if (command.Lineas.Any(linea => linea.Valor < 0)) return NominaErrors.AjusteNegativo;
        return command.Lineas.GroupBy(linea => linea.CodigoTipo).Any(grupo => grupo.Count() > 1)
            ? NominaErrors.Validacion("Cada tipo de ingreso/deducción puede aparecer una sola vez por empleado.")
            : null;
    }

    public static Error? Isr(TablaIsrCommand? command)
    {
        if (command is null) return NominaErrors.Validacion("Debe enviar los tramos de la tabla de retención.");
        var tramos = command.Tramos.OrderBy(tramo => tramo.Desde).ToList();
        for (var i = 0; i < tramos.Count; i++)
        {
            var tramo = tramos[i];
            if (tramo.Desde < 0 || tramo.Hasta < tramo.Desde)
            {
                return NominaErrors.Validacion("Cada tramo debe tener un monto final mayor o igual al inicial.");
            }

            if (tramo.Tasa is < 0 or > 100) return NominaErrors.Validacion("La tasa debe estar entre 0 y 100.");
            if (i > 0 && tramo.Desde <= tramos[i - 1].Hasta)
            {
                return NominaErrors.Validacion("Los tramos de la tabla de retención no pueden solaparse.");
            }
        }

        return null;
    }

    public static Error? Empleado(EmpleadoNominaCommand? command)
    {
        if (command is null || string.IsNullOrWhiteSpace(command.Nombre)) return NominaErrors.Validacion("El nombre del empleado es obligatorio.");
        var largos = new (string Valor, int Maximo, string Campo)[]
        {
            (command.Nombre, 100, "nombre"), (command.Direccion, 100, "dirección"), (command.Telefono, 50, "teléfono"),
            (command.Celular, 20, "celular"), (command.Cedula, 20, "cédula"), (command.Cargo, 50, "cargo"),
            (command.Referencia, 30, "referencia"), (command.CuentaBanco, 30, "cuenta bancaria"),
            (command.Correo, 200, "correo"), (command.MotivoSalida, 200, "motivo de salida"),
        };
        foreach (var (valor, maximo, campo) in largos)
        {
            if ((valor ?? string.Empty).Trim().Length > maximo)
            {
                return NominaErrors.Validacion($"El campo {campo} no puede exceder {maximo} caracteres.");
            }
        }

        if (command.Sueldo < 0) return NominaErrors.Validacion("El sueldo no puede ser negativo.");
        if (!NominaCalculator.TipoPagoValido(command.TipoPago)) return NominaErrors.TipoPagoInvalido;
        if (command.CodigoDepartamento <= 0) return NominaErrors.Validacion("Seleccione el departamento de nómina.");
        if (command.CodigoHorario <= 0) return NominaErrors.Validacion("Seleccione el horario.");
        if (command.TipoNomina <= 0) return NominaErrors.Validacion("Seleccione el tipo de nómina.");
        if (command.FechaIngreso.Year < 1900) return NominaErrors.Validacion("La fecha de ingreso es obligatoria.");
        foreach (var bandera in new[] { command.SinAfp, command.SinArs, command.SinIsr, command.Nulo, command.Vendedor, command.Mecanico, command.ExcluirNomina })
        {
            if (bandera is not (0 or 1)) return NominaErrors.Validacion("Los indicadores del empleado deben ser 0 o 1.");
        }

        return null;
    }

    public static Error? Prestamo(PrestamoCommand? command)
    {
        if (command is null || command.CodigoEmpleado <= 0) return NominaErrors.Validacion("Seleccione el empleado del préstamo.");
        if (command.Total <= 0) return NominaErrors.Validacion("El total del préstamo debe ser mayor que cero.");
        if (command.Cuota < 0) return NominaErrors.Validacion("La cuota no puede ser negativa.");
        if (command.Fecha.Year < 1900) return NominaErrors.Validacion("La fecha del préstamo es obligatoria.");
        return (command.Nota ?? string.Empty).Trim().Length > 70
            ? NominaErrors.Validacion("La nota del préstamo no puede exceder 70 caracteres.")
            : null;
    }

    public static Error? Registro(RegistroVariableCommand? command)
    {
        if (command is null || command.CodigoTipo <= 0) return NominaErrors.Validacion("Seleccione el tipo de ingreso/deducción.");
        if (command.Fecha.Year < 1900) return NominaErrors.Validacion("La fecha del registro es obligatoria.");
        if (command.Lineas.Count == 0) return NominaErrors.Validacion("Agregue al menos un empleado al registro.");
        if (command.Lineas.Any(linea => linea.CodigoEmpleado <= 0 || linea.Cantidad <= 0 || linea.Monto <= 0))
        {
            return NominaErrors.Validacion("Cada línea requiere empleado, cantidad y monto mayores que cero.");
        }

        return command.Lineas.GroupBy(linea => linea.CodigoEmpleado).Any(grupo => grupo.Count() > 1)
            ? NominaErrors.Validacion("Un empleado no puede repetirse en el mismo registro.")
            : null;
    }

    /// <summary>Total del registro = Σ cantidad × monto (view_nom_debcre_Variables.ImpReg).</summary>
    public static decimal TotalRegistro(RegistroVariableCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return NominaCalculator.Redondear(command.Lineas.Sum(linea => linea.Cantidad * linea.Monto));
    }
}
