namespace DukeERP.Application.Modules.Nomina;

// ==========================================================================
// Catálogos simples (501 departamentos, 503 tipos de préstamo, 504 tipos de nómina)
// ==========================================================================

public enum CatalogoNominaTipo
{
    Departamentos,
    TiposPrestamo,
    TiposNomina,
}

public sealed record CatalogoNomina(int Codigo, string Descripcion, int Nulo);

public sealed record CatalogoNominaCommand(string Descripcion, int Nulo);

// 502 Horarios (nomdbfhorarios: horas char(10)).
public sealed record HorarioNomina(
    int Codigo,
    string Descripcion,
    string EntradaManana,
    string SalidaManana,
    string EntradaTarde,
    string SalidaTarde,
    int Nulo);

public sealed record HorarioNominaCommand(
    string Descripcion,
    string EntradaManana,
    string SalidaManana,
    string EntradaTarde,
    string SalidaTarde,
    int Nulo);

// 505 Ingresos / deducciones (nomdbftipodebcre). Funcion: 1 = ingreso, 2 = deducción.
public sealed record TipoIngresoDeduccion(
    int Codigo,
    string Descripcion,
    int Funcion,
    decimal PorcentajeEmpleado,
    decimal PorcentajeCompania,
    decimal Tope,
    string CuentaContable,
    string Representante,
    string TelefonoRepresentante,
    string CelularRepresentante,
    int CotizableIsr,
    int AplicaDeduccion,
    int Nulo);

public sealed record TipoIngresoDeduccionCommand(
    string Descripcion,
    int Funcion,
    decimal PorcentajeEmpleado,
    decimal PorcentajeCompania,
    decimal Tope,
    string? CuentaContable,
    string? Representante,
    string? TelefonoRepresentante,
    string? CelularRepresentante,
    int CotizableIsr,
    int AplicaDeduccion,
    int Nulo);

// nomdbfdebcrefijos: ingresos / deducciones fijos por empleado.
public sealed record IngresoDeduccionFijo(int CodigoEmpleado, int CodigoTipo, string DescripcionTipo, int Funcion, decimal Valor);

public sealed record IngresoDeduccionFijoLinea(int CodigoTipo, decimal Valor);

public sealed record IngresosDeduccionesFijosCommand(IReadOnlyList<IngresoDeduccionFijoLinea> Lineas);

// 529 Tabla de retención ISR (nomdbfisr). Solo mantenimiento: el ISR no se calcula automáticamente.
public sealed record TramoIsr(int Registro, decimal Desde, decimal Hasta, decimal Tasa);

public sealed record TablaIsrCommand(IReadOnlyList<TramoIsr> Tramos);

// ==========================================================================
// 500 Empleados
// ==========================================================================

public sealed record EmpleadoNominaCommand
{
    public string Nombre { get; init; } = string.Empty;
    public string Direccion { get; init; } = string.Empty;
    public string Telefono { get; init; } = string.Empty;
    public string Celular { get; init; } = string.Empty;
    public string Cedula { get; init; } = string.Empty;
    public string Correo { get; init; } = string.Empty;
    public int CodigoDepartamento { get; init; }
    public int CodigoHorario { get; init; }
    public string Cargo { get; init; } = string.Empty;
    public decimal Sueldo { get; init; }
    public int Vendedor { get; init; }
    public int Mecanico { get; init; }
    public int TipoNomina { get; init; }
    public int TipoPago { get; init; }
    public string Referencia { get; init; } = string.Empty;
    public string CuentaBanco { get; init; } = string.Empty;
    public DateTime FechaIngreso { get; init; }
    public DateTime? FechaNacimiento { get; init; }
    public DateTime? FechaSalida { get; init; }
    public string MotivoSalida { get; init; } = string.Empty;
    public int SinAfp { get; init; }
    public int SinArs { get; init; }
    public int SinIsr { get; init; }
    public int ExcluirNomina { get; init; }
    public int Nulo { get; init; }
}

/// <summary>Listado minimizado para selectores de procesos: sin sueldo ni datos personales.</summary>
public sealed record EmpleadoNominaResumen(int Codigo, string Nombre, string Cedula, string Cargo, int TipoNomina, int TipoPago, int Nulo);

// ==========================================================================
// 526 / 576 Préstamos
// ==========================================================================

public sealed record PrestamoEmpleado(
    string Numero,
    DateTime Fecha,
    int CodigoEmpleado,
    string NombreEmpleado,
    decimal Total,
    decimal Balance,
    decimal CuotaEmpleado,
    int Nulo,
    string Transaccion,
    string Nota,
    int Tipo,
    string Hora,
    string Departamento);

public sealed record PrestamoCommand
{
    public DateTime Fecha { get; init; }
    public int CodigoEmpleado { get; init; }
    public decimal Total { get; init; }
    public decimal Cuota { get; init; }
    public string Nota { get; init; } = string.Empty;
    public int Tipo { get; init; }

    /// <summary>Lo reemplaza AuthenticatedActorFilter con el usuario autenticado.</summary>
    public int Codusu { get; set; }
}

public sealed record BalancePrestamoEmpleado(int CodigoEmpleado, string NombreEmpleado, decimal Balance);

public sealed record CobroPrestamo(
    int Numero,
    DateTime Fecha,
    int CodigoEmpleado,
    string NombreEmpleado,
    string Referencia,
    decimal Total,
    int Nulo,
    string Transaccion,
    decimal BalanceEmpleado);

public sealed record MovimientoEstadoPrestamo(
    DateTime Fecha,
    string Documento,
    string Nomina,
    string Tipo,
    decimal Debito,
    decimal Credito);

public sealed record EstadoPrestamos(
    int CodigoEmpleado,
    string NombreEmpleado,
    decimal BalanceAnterior,
    IReadOnlyList<MovimientoEstadoPrestamo> Movimientos);

public sealed record CobroPrestamoDetalle(int NumeroCobro, string NumeroPrestamo, decimal Monto, DateTime FechaPrestamo, decimal BalancePrestamo);

// ==========================================================================
// 527 / 575 Ingresos y deducciones variables (nomdbfregistros / nomdbfdetregistros)
// ==========================================================================

public sealed record RegistroVariable(
    int Numero,
    DateTime Fecha,
    int CodigoTipo,
    string DescripcionTipo,
    int Funcion,
    decimal Total,
    int CantidadEmpleados,
    int Nulo,
    string Hora);

public sealed record RegistroVariableLinea(int CodigoEmpleado, string NombreEmpleado, string Cargo, decimal Cantidad, decimal Monto, int Orden);

public sealed record RegistroVariableDetalle(RegistroVariable Encabezado, IReadOnlyList<RegistroVariableLinea> Lineas);

public sealed record RegistroVariableLineaCommand(int CodigoEmpleado, decimal Cantidad, decimal Monto);

public sealed record RegistroVariableCommand(DateTime Fecha, int CodigoTipo, IReadOnlyList<RegistroVariableLineaCommand> Lineas);

// ==========================================================================
// 525 / 528 / 551 Nómina
// ==========================================================================

public sealed record NominaResumen(
    int Numero,
    DateTime FechaInicial,
    DateTime FechaFinal,
    decimal Total,
    int CantidadEmpleados,
    int Estado,
    int Nulo,
    string Nota,
    int TipoNomina,
    string Transaccion);

public sealed record NominaDesglose(int CodigoTipo, string Descripcion, int Funcion, decimal Valor);

public sealed record NominaEmpleado(
    int CodigoEmpleado,
    string Nombre,
    string Cedula,
    string Cargo,
    string Departamento,
    string CuentaBanco,
    decimal Ingresos,
    decimal Deducciones,
    decimal Neto,
    IReadOnlyList<NominaDesglose> Desglose);

public sealed record NominaDetalle(NominaResumen Encabezado, IReadOnlyList<NominaEmpleado> Empleados);

/// <summary>Ajuste manual de un tipo de ingreso/deducción para un empleado (reemplaza el valor calculado).</summary>
public sealed record AjusteNomina(int CodigoEmpleado, int CodigoTipo, decimal Valor);

public sealed record CalcularNominaRequest
{
    public DateTime FechaInicial { get; init; }
    public DateTime FechaFinal { get; init; }

    /// <summary>nomdbfempleados.tippag: 2 = quincenal (confirmado). 1 y 3 inferidos (ver spec).</summary>
    public int TipoPago { get; init; } = 2;

    /// <summary>nomdbftipos.CodTip; 0 = todos los tipos (como la nómina legacy 1).</summary>
    public int TipoNomina { get; init; }

    public bool DescontarPrestamos { get; init; } = true;
    public IReadOnlyList<AjusteNomina> Ajustes { get; init; } = [];
    public IReadOnlyList<int> EmpleadosExcluidos { get; init; } = [];
    public string Nota { get; init; } = string.Empty;
}

public sealed record NominaCalculada(
    DateTime FechaInicial,
    DateTime FechaFinal,
    int TipoPago,
    int TipoNomina,
    decimal Total,
    decimal TotalIngresos,
    decimal TotalDeducciones,
    IReadOnlyList<NominaEmpleado> Empleados,
    IReadOnlyList<string> Advertencias);

public sealed record CerrarNominaCommand
{
    /// <summary>Se guarda en nomdbfnomina.estnom (pa_nom_nomina_cierre usa Forpag). Debe ser mayor que 0.</summary>
    public int FormaPago { get; init; }
    public bool GenerarAsiento { get; init; }
    public string? CuentaPago { get; init; }

    /// <summary>Lo reemplaza AuthenticatedActorFilter con el usuario autenticado.</summary>
    public int Codusu { get; set; }
}

public sealed record AsientoNominaLinea(string Cuenta, string Descripcion, decimal Debito, decimal Credito, int Orden);

public sealed record CierreNominaPreview(
    NominaResumen Nomina,
    IReadOnlyList<AsientoNominaLinea> Lineas,
    IReadOnlyList<PrestamoDescontado> Prestamos,
    IReadOnlyList<string> Faltantes);

public sealed record PrestamoDescontado(int CodigoEmpleado, string Nombre, decimal Monto);

public sealed record CierreNominaResultado(int Numero, string Transaccion);

public sealed record CuentaContableNomina(string Codigo, string Descripcion);

// ==========================================================================
// Reportes 550 / 551
// ==========================================================================

public sealed record EmpleadoReporte(
    int Codigo,
    string Nombre,
    string Cedula,
    string Direccion,
    string Telefono,
    string Celular,
    string Departamento,
    string Cargo,
    string TipoNomina,
    decimal Sueldo,
    decimal CuotaPrestamo,
    decimal Balance,
    string CuentaBanco,
    DateTime? FechaNacimiento,
    DateTime? FechaIngreso,
    int Nulo);

public sealed record NominaHistorialEmpleado(
    int Numero,
    DateTime FechaInicial,
    DateTime FechaFinal,
    int CodigoEmpleado,
    string Nombre,
    decimal Neto,
    IReadOnlyList<NominaDesglose> Desglose);

public sealed record NominaResumenReporte(NominaResumen Nomina, IReadOnlyList<NominaDesglose> Totales);
