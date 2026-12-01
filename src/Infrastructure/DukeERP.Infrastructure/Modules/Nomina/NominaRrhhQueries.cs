using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Nomina;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Modules.InventoryProcesses;
using DukeERP.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DukeERP.Infrastructure.Modules.Nomina;

/// <summary>Tablas que escriben los pa_nom_empleados_* (columnas tomadas de sus INSERT; hoy no existen en duke/duke2).</summary>
internal static class RrhhTablas
{
    public const string Solicitud = "nomdbfempleados_solicitud_vacaciones";
    public const string Aprobacion = "nomdbfempleados_aprobacion_vacaciones";
    public const string Registro = "nomdbfempleados_registro_vacaciones";
    public const string Licencia = "nomdbfempleados_licencia_medica";
    public const string Permiso = "nomdbfempleados_permisos";
    public const string Ausencia = "nomdbfempleados_ausencia";
    public const string Capacitacion = "nomdbfempleados_capacitacion";
    public const string CambioSueldo = "nomdbfempleados_cambio_sueldo";

    public static (string Proceso, string Procedimiento, string Tabla) Novedad(NovedadRrhhTipo tipo) => tipo switch
    {
        NovedadRrhhTipo.Licencia => ("Licencias", "pa_nom_empleados_licencia", Licencia),
        NovedadRrhhTipo.Permiso => ("Permisos", "pa_nom_empleados_permisos", Permiso),
        NovedadRrhhTipo.Ausencia => ("Ausencias", "pa_nom_empleados_ausencia", Ausencia),
        NovedadRrhhTipo.Capacitacion => ("Capacitación", "pa_nom_empleados_capacitacion", Capacitacion),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo)),
    };

    public static readonly (string Proceso, string Procedimiento, string Tabla)[] Procesos =
    [
        ("Solicitud de vacaciones", "pa_nom_empleados_solicitud_vacaciones", Solicitud),
        ("Aprobación de vacaciones", "pa_nom_empleados_aprobacion_vacaciones", Aprobacion),
        ("Registro de vacaciones", "pa_nom_empleados_registro_vacaciones", Registro),
        Novedad(NovedadRrhhTipo.Licencia),
        Novedad(NovedadRrhhTipo.Permiso),
        Novedad(NovedadRrhhTipo.Ausencia),
        Novedad(NovedadRrhhTipo.Capacitacion),
        ("Cambio de sueldo", "pa_nom_empleados_cambio_sueldo", CambioSueldo),
        ("Cobros manuales de préstamos", "pa_nom_cobros_prestamos_empleados", "nomdbfcobros"),
    ];
}

/// <summary>Resultado interpretado de un pa_nom_* (Retorno / cErrorMessage / cErrorNumber).</summary>
internal sealed record RrhhResultadoSp(string Retorno, string? Mensaje, bool Tecnico)
{
    public int? Numero => decimal.TryParse(Retorno, NumberStyles.Number, CultureInfo.InvariantCulture, out var valor) && valor > 0
                          && string.IsNullOrWhiteSpace(Mensaje) && !Tecnico
        ? (int)valor
        : null;

    public static RrhhResultadoSp Interpretar(IEnumerable<IReadOnlyDictionary<string, object?>> filas)
    {
        string retorno = string.Empty;
        string? mensaje = null;
        var tecnico = false;
        foreach (var fila in filas)
        {
            if (ProcedureResultReader.Text(fila, "Retorno") is { } valor) retorno = valor.Trim();
            if (ProcedureResultReader.Text(fila, "cErrorMessage") is { } texto && !string.IsNullOrWhiteSpace(texto)) mensaje = texto.Trim();
            if (ProcedureResultReader.Text(fila, "cErrorNumber") is { Length: > 0 }) tecnico = true;
        }

        return new RrhhResultadoSp(retorno, mensaje, tecnico);
    }
}

/// <summary>Parámetros escalares de los pa_nom_empleados_* (fechas como date, enteros como int).</summary>
internal static class RrhhParametros
{
    public const string Insertar = "INSERTAR";
    public const string Modificar = "MODIFICAR";

    public static DynamicParameters Solicitud(int registro, SolicitudVacacionesCommand c)
    {
        var p = Base(registro);
        p.Add("cFecha_solicitud", c.FechaSolicitud.Date, DbType.Date);
        p.Add("nCodigo_empleado", c.CodigoEmpleado, DbType.Int32);
        p.Add("nAno_vacaciones", c.AnoVacaciones, DbType.Int32);
        p.Add("cFecha_inicio", c.FechaInicio.Date, DbType.Date);
        p.Add("cFecha_final", c.FechaFinal.Date, DbType.Date);
        p.Add("nDias_solicitados", c.DiasSolicitados, DbType.Int32);
        p.Add("cTrabaja_vacaciones", Texto(c.TrabajaVacaciones), DbType.String, size: 100);
        p.Add("cObservaciones", Texto(c.Observaciones), DbType.String, size: 100);
        return Fin(p, c.Codusu, registro);
    }

    public static DynamicParameters Aprobacion(int solicitud, int codigoEmpleado, AprobacionVacacionesCommand c)
    {
        var p = Base(0);
        p.Add("cProceso", Insertar, DbType.String, size: 15);
        p.Add("nCodigo_empleado", codigoEmpleado, DbType.Int32);
        p.Add("nNumero_solicitud", solicitud, DbType.Int32);
        p.Add("cFecha_aprobacion", c.FechaAprobacion.Date, DbType.Date);
        p.Add("cObservaciones", Texto(c.Observaciones), DbType.String, size: 100);
        p.Add("nAutorizado_por", c.AutorizadoPor, DbType.Int32);
        p.Add("nUsuario_registro", c.Codusu, DbType.Int32);
        return p;
    }

    public static DynamicParameters RegistroVacaciones(int registro, RegistroVacacionesCommand c, LiquidacionVacaciones l)
    {
        var p = Base(registro);
        p.Add("cFecha", c.Fecha.Date, DbType.Date);
        p.Add("nNumero_solicitud", c.NumeroSolicitud, DbType.Int32);
        p.Add("nBalance_acumulado", l.BalanceAcumulado, DbType.Int32);
        p.Add("nUltimo_salario", l.UltimoSalario, DbType.Int32);
        // En el SP @cFecha_inicio/@cFecha_final se guardan en Inicio_devengado/Final_devengado.
        p.Add("cFecha_inicio", l.InicioDevengado.Date, DbType.Date);
        p.Add("cFecha_final", l.FinalDevengado.Date, DbType.Date);
        p.Add("nSueldo_mensual", l.SueldoMensual, DbType.Decimal, precision: 18, scale: 2);
        p.Add("nSueldo_diario", l.SueldoDiario, DbType.Decimal, precision: 18, scale: 2);
        p.Add("nDias_vacaciones", l.DiasVacaciones, DbType.Decimal, precision: 18, scale: 4);
        p.Add("nMonto_vacaciones", l.MontoVacaciones, DbType.Decimal, precision: 18, scale: 2);
        p.Add("nDias_previos", c.DiasPrevios, DbType.Decimal, precision: 18, scale: 4);
        p.Add("nDias_posterior", c.DiasPosterior, DbType.Decimal, precision: 18, scale: 4);
        p.Add("cFecha_pago", c.FechaPago.Date, DbType.Date);
        return Fin(p, c.Codusu, registro);
    }

    public static DynamicParameters Novedad(NovedadRrhhTipo tipo, int registro, NovedadRrhhCommand c)
    {
        var p = Base(registro);
        p.Add("nCodigo_empleado", c.CodigoEmpleado, DbType.Int32);
        p.Add("cFecha_inicio", c.FechaInicio.Date, DbType.Date);
        p.Add("cFecha_final", c.FechaFinal.Date, DbType.Date);
        switch (tipo)
        {
            case NovedadRrhhTipo.Licencia:
                p.Add("cDescripcion", Texto(c.Descripcion), DbType.String, size: 100);
                p.Add("ndias", c.Dias, DbType.Int32);
                p.Add("nId_licencia", c.IdTipo, DbType.Int32);
                break;
            case NovedadRrhhTipo.Permiso:
                p.Add("cDescripcion", Texto(c.Descripcion), DbType.String, size: 100);
                p.Add("ndias", c.Dias, DbType.Int32);
                p.Add("nId_permiso", c.IdTipo, DbType.Int32);
                break;
            case NovedadRrhhTipo.Capacitacion:
                p.Add("cDescripcion", Texto(c.Descripcion), DbType.String, size: 100);
                p.Add("nHoras", c.Horas, DbType.Int32);
                p.Add("cCentro_estudios", Texto(c.CentroEstudios), DbType.String, size: 100);
                p.Add("nId_capacitacion", c.IdTipo, DbType.Int32);
                break;
            case NovedadRrhhTipo.Ausencia:
                p.Add("cFecha_ausencia", (c.FechaAusencia ?? c.FechaInicio).Date, DbType.Date);
                p.Add("nId_ausencia", c.IdTipo, DbType.Int32);
                p.Add("nMedio_dia", c.MedioDia, DbType.Int32);
                p.Add("cNotificado_por", Texto(c.NotificadoPor), DbType.String, size: 100);
                p.Add("cNota", Texto(c.Nota), DbType.String, size: 100);
                break;
        }

        return Fin(p, c.Codusu, registro);
    }

    public static DynamicParameters CambioSueldo(decimal sueldoActual, CambioSueldoCommand c)
    {
        var p = Base(0);
        p.Add("nCodigo_empleado", c.CodigoEmpleado, DbType.Int32);
        p.Add("nsueldo_actual", sueldoActual, DbType.Decimal, precision: 18, scale: 2);
        p.Add("nNuevo_sueldo", NominaCalculator.Redondear(c.NuevoSueldo), DbType.Decimal, precision: 18, scale: 2);
        p.Add("nAutorizado_por", c.AutorizadoPor, DbType.Int32);
        p.Add("cMotivo", Texto(c.Motivo), DbType.String, size: 100);
        return Fin(p, c.Codusu, 0);
    }

    /// <summary>pa_nom_cobros_prestamos_empleados(@cDetalle_xml): Encabezado + Detalle por préstamo.</summary>
    public static XElement CobroXml(CobroPrestamoCommand c, string nombreEmpleado, IReadOnlyList<PrestamoParaCobro> prestamos)
    {
        ArgumentNullException.ThrowIfNull(c);
        var total = RrhhValidaciones.TotalCobro(c);
        var formas = c.Efectivo + c.Cheque + c.Tarjeta;
        var encabezado = new XElement("Encabezado",
            new XElement("Nomemp", Recortar(nombreEmpleado, 100)),
            new XElement("Feccob", Fecha(c.Fecha)),
            new XElement("Codemp", c.CodigoEmpleado),
            new XElement("Codusu", c.Codusu),
            new XElement("Totcob", Monto(total)),
            new XElement("Numref", Recortar(c.Referencia, 10)),
            new XElement("Totefe", Monto(formas == 0 ? total : c.Efectivo)),
            new XElement("Totche", Monto(c.Cheque)),
            new XElement("Tottar", Monto(c.Tarjeta)));
        foreach (var linea in c.Lineas)
        {
            var prestamo = prestamos.First(item => string.Equals(item.Numero, linea.NumeroPrestamo.Trim(), StringComparison.OrdinalIgnoreCase));
            encabezado.Add(new XElement("Detalle",
                new XElement("Numpre", prestamo.Numero),
                new XElement("Moncob", Monto(linea.Monto)),
                new XElement("Fecpre", Fecha(prestamo.Fecha)),
                // El SP guarda Balpre = balance actual − este valor: se envía el monto para dejar el balance resultante.
                new XElement("Balpre", Monto(linea.Monto))));
        }

        return encabezado;
    }

    private static DynamicParameters Base(int registro)
    {
        var p = new DynamicParameters();
        p.Add("nRegistro", registro, DbType.Int32);
        return p;
    }

    private static DynamicParameters Fin(DynamicParameters p, int usuario, int registro)
    {
        p.Add("nUsuario_registro", usuario, DbType.Int32);
        p.Add("cProceso", registro > 0 ? Modificar : Insertar, DbType.String, size: 15);
        return p;
    }

    private static string Texto(string? valor) => Recortar(valor, 100);

    private static string Recortar(string? valor, int maximo)
    {
        var texto = (valor ?? string.Empty).Trim();
        return texto.Length <= maximo ? texto : texto[..maximo];
    }

    private static string Fecha(DateTime fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Monto(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);
}

/// <summary>
/// RR. HH.: llama los pa_nom_empleados_* tal cual (sin transacción .NET; ellos abren la suya) con sp_getapplock de
/// sesión. Como sus tablas no existen hoy, primero verifica OBJECT_ID y responde Rrhh.TablaInexistente en vez de
/// provocar el error 208 (no capturable por el TRY del SP, que dejaría su transacción abierta).
/// </summary>
public sealed partial class NominaRrhhQueries(ISqlConnectionFactory connectionFactory, ILogger<NominaRrhhQueries>? logger = null) : INominaRrhh
{
    private const string RecursoEmpleados = "DukeERP:nomdbfempleados:write";
    private const string RecursoPrestamos = "DukeERP:nomdbfprestamos:write";
    private const int Timeout = 60;
    private readonly ILogger log = logger ?? (ILogger)NullLogger.Instance;

    private sealed record FichaEmpleado(string Nombre, DateTime FechaIngreso, decimal Sueldo, int Nulo);

    private sealed class FilaSolicitud
    {
        public int Registro { get; set; }
        public int CodigoEmpleado { get; set; }
        public int DiasSolicitados { get; set; }
        public DateTime FechaInicio { get; set; }
        public int Aprobada { get; set; }
        public int Nulo { get; set; }
    }

    private sealed class FilaNovedad
    {
        public int Registro { get; set; }
        public int CodigoEmpleado { get; set; }
        public string NombreEmpleado { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public DateTime FechaInicio { get; set; }
        public DateTime FechaFinal { get; set; }
        public int Dias { get; set; }
        public int Horas { get; set; }
        public string CentroEstudios { get; set; } = string.Empty;
        public int IdTipo { get; set; }
        public DateTime? FechaAusencia { get; set; }
        public int MedioDia { get; set; }
        public string NotificadoPor { get; set; } = string.Empty;
        public string Nota { get; set; } = string.Empty;
        public int Nulo { get; set; }
    }

    private sealed class FilaRegalia
    {
        public int CodigoEmpleado { get; set; }
        public string NombreEmpleado { get; set; } = string.Empty;
        public string Cedula { get; set; } = string.Empty;
        public string Cargo { get; set; } = string.Empty;
        public string Departamento { get; set; } = string.Empty;
        public DateTime FechaIngreso { get; set; }
        public decimal SueldoActual { get; set; }
        public int Nominas { get; set; }
        public decimal Devengado { get; set; }
        public int Nulo { get; set; }
    }

    // ------------------------------------------------------------------ Disponibilidad

    public async Task<IReadOnlyList<DisponibilidadRrhh>> DisponibilidadAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var resultado = new List<DisponibilidadRrhh>();
        foreach (var (proceso, procedimiento, tabla) in RrhhTablas.Procesos)
        {
            resultado.Add(new DisponibilidadRrhh(proceso, procedimiento, tabla, await ExisteAsync(connection, tabla, cancellationToken)));
        }

        // Ponches: no existe tabla de marcaciones en duke/duke2/duke_comun (nomrepponches001-002 sin fuente de datos).
        resultado.Add(new DisponibilidadRrhh("Ponches", string.Empty, string.Empty, false));
        return resultado;
    }

    // ------------------------------------------------------------------ Vacaciones

    public async Task<DerechoVacaciones?> DerechoVacacionesAsync(int codigoEmpleado, DateTime aLaFecha, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var ficha = await FichaAsync(connection, codigoEmpleado, cancellationToken);
        return ficha is null ? null : RrhhCalculos.Derecho(codigoEmpleado, ficha.Nombre, ficha.FechaIngreso, ficha.Sueldo, aLaFecha);
    }

    public async Task<ListaRrhh<SolicitudVacaciones>> SolicitudesAsync(int? codigoEmpleado, bool soloPendientes, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        if (!await ExisteAsync(connection, RrhhTablas.Solicitud, cancellationToken)) return new(false, RrhhTablas.Solicitud, []);
        const string sql = $"""
            SELECT CAST(s.Registro AS int) AS Registro, CAST(s.Fecha_solicitud AS datetime) AS FechaSolicitud,
                   CAST(s.Codigo_empleado AS int) AS CodigoEmpleado, ISNULL(RTRIM(e.nomemp), N'') AS NombreEmpleado,
                   CAST(ISNULL(s.Ano_vacaciones, 0) AS int) AS AnoVacaciones, CAST(s.Fecha_inicio AS datetime) AS FechaInicio,
                   CAST(s.Fecha_final AS datetime) AS FechaFinal, CAST(ISNULL(s.Dias_solicitados, 0) AS int) AS DiasSolicitados,
                   CAST(ISNULL(s.Trabaja_vacaciones, N'') AS nvarchar(100)) AS TrabajaVacaciones,
                   CAST(ISNULL(s.Observaciones, N'') AS nvarchar(100)) AS Observaciones,
                   CAST(ISNULL(s.Solicitud_aprobada, 0) AS int) AS Aprobada, CAST(ISNULL(s.Autorizado_por, 0) AS int) AS AutorizadoPor,
                   CAST(ISNULL(s.Nulo, 0) AS int) AS Nulo
            FROM dbo.{RrhhTablas.Solicitud} s
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = s.Codigo_empleado
            WHERE (@Codigo IS NULL OR s.Codigo_empleado = @Codigo)
              AND (@SoloPendientes = 0 OR (ISNULL(s.Solicitud_aprobada, 0) = 0 AND ISNULL(s.Nulo, 0) = 0))
            ORDER BY s.Registro DESC;
            """;
        var filas = await connection.QueryAsync<SolicitudVacaciones>(new CommandDefinition(sql,
            new { Codigo = codigoEmpleado, SoloPendientes = soloPendientes ? 1 : 0 }, commandTimeout: Timeout, cancellationToken: cancellationToken));
        return new(true, RrhhTablas.Solicitud, filas.AsList());
    }

    public async Task<Result<int>> GuardarSolicitudAsync(int? registro, SolicitudVacacionesCommand command, CancellationToken cancellationToken = default)
    {
        if (RrhhValidaciones.Solicitud(command) is { } error) return Result<int>.Failure(error);
        const string procedimiento = "pa_nom_empleados_solicitud_vacaciones";
        return await EjecutarAsync("Solicitud de vacaciones", procedimiento, [RrhhTablas.Solicitud], RrhhTablas.Solicitud, async connection =>
        {
            var ficha = await FichaAsync(connection, command.CodigoEmpleado, cancellationToken);
            if (ficha is null) return Result<DynamicParameters>.Failure(RrhhErrors.EmpleadoNoEncontrado(command.CodigoEmpleado));
            if (registro is null && ficha.Nulo != 0) return Result<DynamicParameters>.Failure(RrhhErrors.Validacion("El empleado está inactivo."));
            if (registro is not null)
            {
                var actual = await SolicitudAsync(connection, registro.Value, cancellationToken);
                if (actual is null) return Result<DynamicParameters>.Failure(RrhhErrors.RegistroNoEncontrado("la solicitud", registro.Value));
                if (actual.Nulo != 0 || actual.Aprobada != 0)
                    return Result<DynamicParameters>.Failure(Error.Conflict("Rrhh.SolicitudNoModificable", "La solicitud ya fue aprobada o está anulada y no admite cambios."));
            }

            return Result<DynamicParameters>.Success(RrhhParametros.Solicitud(registro ?? 0, command));
        }, cancellationToken);
    }

    public async Task<Result<int>> AprobarSolicitudAsync(int solicitud, AprobacionVacacionesCommand command, CancellationToken cancellationToken = default)
    {
        if (RrhhValidaciones.Aprobacion(command) is { } error) return Result<int>.Failure(error);
        const string procedimiento = "pa_nom_empleados_aprobacion_vacaciones";
        return await EjecutarAsync("Aprobación de vacaciones", procedimiento, [RrhhTablas.Solicitud, RrhhTablas.Aprobacion], RrhhTablas.Aprobacion, async connection =>
        {
            var actual = await SolicitudAsync(connection, solicitud, cancellationToken);
            if (actual is null) return Result<DynamicParameters>.Failure(RrhhErrors.RegistroNoEncontrado("la solicitud", solicitud));
            if (actual.Nulo != 0) return Result<DynamicParameters>.Failure(RrhhErrors.Validacion("La solicitud está anulada."));
            if (actual.Aprobada != 0) return Result<DynamicParameters>.Failure(Error.Conflict("Rrhh.SolicitudAprobada", "La solicitud ya fue aprobada."));
            var autoriza = await FichaAsync(connection, command.AutorizadoPor, cancellationToken);
            if (autoriza is null || autoriza.Nulo != 0) return Result<DynamicParameters>.Failure(RrhhErrors.Validacion("El empleado que autoriza no existe o está inactivo."));
            return Result<DynamicParameters>.Success(RrhhParametros.Aprobacion(solicitud, actual.CodigoEmpleado, command));
        }, cancellationToken);
    }

    public async Task<ListaRrhh<RegistroVacaciones>> RegistrosVacacionesAsync(int? codigoEmpleado, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        if (!await ExisteAsync(connection, RrhhTablas.Registro, cancellationToken) || !await ExisteAsync(connection, RrhhTablas.Solicitud, cancellationToken))
            return new(false, RrhhTablas.Registro, []);
        const string sql = $"""
            SELECT CAST(r.Registro AS int) AS Registro, CAST(r.Fecha AS datetime) AS Fecha, CAST(r.Numero_solicitud AS int) AS NumeroSolicitud,
                   CAST(ISNULL(s.Codigo_empleado, 0) AS int) AS CodigoEmpleado, ISNULL(RTRIM(e.nomemp), N'') AS NombreEmpleado,
                   CAST(ISNULL(r.Balance_acumulado, 0) AS int) AS BalanceAcumulado, CAST(ISNULL(r.Ultimo_salario, 0) AS int) AS UltimoSalario,
                   CAST(r.Inicio_devengado AS datetime) AS InicioDevengado, CAST(r.Final_devengado AS datetime) AS FinalDevengado,
                   CAST(ISNULL(r.Sueldo_mensual, 0) AS numeric(18,2)) AS SueldoMensual, CAST(ISNULL(r.Sueldo_diario, 0) AS numeric(18,2)) AS SueldoDiario,
                   CAST(ISNULL(r.Dias_vacaciones, 0) AS numeric(18,4)) AS DiasVacaciones, CAST(ISNULL(r.Monto_vacaciones, 0) AS numeric(18,2)) AS MontoVacaciones,
                   CAST(ISNULL(r.Dias_previos, 0) AS numeric(18,4)) AS DiasPrevios, CAST(ISNULL(r.Dias_posterior, 0) AS numeric(18,4)) AS DiasPosterior,
                   CAST(r.Fecha_pago AS datetime) AS FechaPago, CAST(ISNULL(r.Nulo, 0) AS int) AS Nulo
            FROM dbo.{RrhhTablas.Registro} r
            LEFT JOIN dbo.{RrhhTablas.Solicitud} s ON s.Registro = r.Numero_solicitud
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = s.Codigo_empleado
            WHERE (@Codigo IS NULL OR s.Codigo_empleado = @Codigo)
            ORDER BY r.Registro DESC;
            """;
        var filas = await connection.QueryAsync<RegistroVacaciones>(new CommandDefinition(sql, new { Codigo = codigoEmpleado },
            commandTimeout: Timeout, cancellationToken: cancellationToken));
        return new(true, RrhhTablas.Registro, filas.AsList());
    }

    public async Task<Result<int>> GuardarRegistroVacacionesAsync(int? registro, RegistroVacacionesCommand command, CancellationToken cancellationToken = default)
    {
        if (RrhhValidaciones.Registro(command) is { } error) return Result<int>.Failure(error);
        const string procedimiento = "pa_nom_empleados_registro_vacaciones";
        return await EjecutarAsync("Registro de vacaciones", procedimiento, [RrhhTablas.Solicitud, RrhhTablas.Registro], RrhhTablas.Registro, async connection =>
        {
            var solicitud = await SolicitudAsync(connection, command.NumeroSolicitud, cancellationToken);
            if (solicitud is null) return Result<DynamicParameters>.Failure(RrhhErrors.RegistroNoEncontrado("la solicitud", command.NumeroSolicitud));
            if (solicitud.Nulo != 0 || solicitud.Aprobada == 0)
                return Result<DynamicParameters>.Failure(RrhhErrors.Validacion("Solo se registran (pagan) solicitudes aprobadas y activas."));
            var duplicados = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"""
                SELECT COUNT(1) FROM dbo.{RrhhTablas.Registro}
                WHERE Numero_solicitud = @Solicitud AND ISNULL(Nulo, 0) = 0 AND (@Registro = 0 OR Registro <> @Registro);
                """, new { Solicitud = command.NumeroSolicitud, Registro = registro ?? 0 }, commandTimeout: Timeout, cancellationToken: cancellationToken));
            if (duplicados > 0) return Result<DynamicParameters>.Failure(Error.Conflict("Rrhh.VacacionesRegistradas", "Esa solicitud ya tiene un registro de vacaciones."));
            if (registro is not null)
            {
                var existe = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.{RrhhTablas.Registro} WHERE Registro = @Registro AND ISNULL(Nulo, 0) = 0;",
                    new { Registro = registro.Value }, commandTimeout: Timeout, cancellationToken: cancellationToken));
                if (existe == 0) return Result<DynamicParameters>.Failure(RrhhErrors.RegistroNoEncontrado("el registro de vacaciones", registro.Value));
            }

            var ficha = await FichaAsync(connection, solicitud.CodigoEmpleado, cancellationToken);
            if (ficha is null) return Result<DynamicParameters>.Failure(RrhhErrors.EmpleadoNoEncontrado(solicitud.CodigoEmpleado));
            var derecho = RrhhCalculos.Derecho(solicitud.CodigoEmpleado, ficha.Nombre, ficha.FechaIngreso, ficha.Sueldo, solicitud.FechaInicio);
            var liquidacion = RrhhCalculos.Liquidacion(derecho, solicitud.DiasSolicitados);
            return Result<DynamicParameters>.Success(RrhhParametros.RegistroVacaciones(registro ?? 0, command, liquidacion));
        }, cancellationToken);
    }

    // ------------------------------------------------------------------ Licencias, permisos, ausencias, capacitación

    public async Task<ListaRrhh<NovedadRrhh>> NovedadesAsync(NovedadRrhhTipo tipo, int? codigoEmpleado, CancellationToken cancellationToken = default)
    {
        var (_, _, tabla) = RrhhTablas.Novedad(tipo);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        if (!await ExisteAsync(connection, tabla, cancellationToken)) return new(false, tabla, []);
        var columnas = tipo switch
        {
            NovedadRrhhTipo.Licencia => """
                CAST(ISNULL(n.Descripcion, N'') AS nvarchar(100)) AS Descripcion, CAST(ISNULL(n.dias, 0) AS int) AS Dias, 0 AS Horas,
                N'' AS CentroEstudios, CAST(ISNULL(n.id_licencia, 0) AS int) AS IdTipo, CAST(NULL AS datetime) AS FechaAusencia, 0 AS MedioDia,
                N'' AS NotificadoPor, N'' AS Nota
                """,
            NovedadRrhhTipo.Permiso => """
                CAST(ISNULL(n.Descripcion, N'') AS nvarchar(100)) AS Descripcion, CAST(ISNULL(n.dias, 0) AS int) AS Dias, 0 AS Horas,
                N'' AS CentroEstudios, CAST(ISNULL(n.Id_permiso, 0) AS int) AS IdTipo, CAST(NULL AS datetime) AS FechaAusencia, 0 AS MedioDia,
                N'' AS NotificadoPor, N'' AS Nota
                """,
            NovedadRrhhTipo.Capacitacion => """
                CAST(ISNULL(n.Descripcion, N'') AS nvarchar(100)) AS Descripcion, 0 AS Dias, CAST(ISNULL(n.Horas, 0) AS int) AS Horas,
                CAST(ISNULL(n.Centro_estudios, N'') AS nvarchar(100)) AS CentroEstudios, CAST(ISNULL(n.Id_capacitacion, 0) AS int) AS IdTipo,
                CAST(NULL AS datetime) AS FechaAusencia, 0 AS MedioDia, N'' AS NotificadoPor, N'' AS Nota
                """,
            _ => """
                N'' AS Descripcion, DATEDIFF(day, n.Fecha_inicio, n.Fecha_final) + 1 AS Dias, 0 AS Horas, N'' AS CentroEstudios,
                CAST(ISNULL(n.Id_ausencia, 0) AS int) AS IdTipo, CAST(n.Fecha_ausencia AS datetime) AS FechaAusencia,
                CAST(ISNULL(n.Medio_dia, 0) AS int) AS MedioDia, CAST(ISNULL(n.Notificado_por, N'') AS nvarchar(100)) AS NotificadoPor,
                CAST(ISNULL(n.Nota, N'') AS nvarchar(100)) AS Nota
                """,
        };
        var sql = $"""
            SELECT CAST(n.Registro AS int) AS Registro, CAST(n.Codigo_empleado AS int) AS CodigoEmpleado, ISNULL(RTRIM(e.nomemp), N'') AS NombreEmpleado,
                   CAST(n.Fecha_inicio AS datetime) AS FechaInicio, CAST(n.Fecha_final AS datetime) AS FechaFinal,
                   {columnas},
                   CAST(ISNULL(n.Nulo, 0) AS int) AS Nulo
            FROM dbo.{tabla} n
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = n.Codigo_empleado
            WHERE (@Codigo IS NULL OR n.Codigo_empleado = @Codigo)
            ORDER BY n.Fecha_inicio DESC, n.Registro DESC;
            """;
        var filas = await connection.QueryAsync<FilaNovedad>(new CommandDefinition(sql, new { Codigo = codigoEmpleado },
            commandTimeout: Timeout, cancellationToken: cancellationToken));
        return new(true, tabla, filas.Select(fila => new NovedadRrhh(fila.Registro, tipo, fila.CodigoEmpleado, fila.NombreEmpleado.Trim(),
            fila.Descripcion.Trim(), fila.FechaInicio, fila.FechaFinal, fila.Dias, fila.Horas, fila.CentroEstudios.Trim(), fila.IdTipo,
            fila.FechaAusencia, fila.MedioDia, fila.NotificadoPor.Trim(), fila.Nota.Trim(), fila.Nulo)).ToList());
    }

    public async Task<Result<int>> GuardarNovedadAsync(NovedadRrhhTipo tipo, int? registro, NovedadRrhhCommand command, CancellationToken cancellationToken = default)
    {
        if (RrhhValidaciones.Novedad(tipo, command) is { } error) return Result<int>.Failure(error);
        var (proceso, procedimiento, tabla) = RrhhTablas.Novedad(tipo);
        return await EjecutarAsync(proceso, procedimiento, [tabla], tabla, async connection =>
        {
            var ficha = await FichaAsync(connection, command.CodigoEmpleado, cancellationToken);
            if (ficha is null) return Result<DynamicParameters>.Failure(RrhhErrors.EmpleadoNoEncontrado(command.CodigoEmpleado));
            if (registro is null && ficha.Nulo != 0) return Result<DynamicParameters>.Failure(RrhhErrors.Validacion("El empleado está inactivo."));
            if (registro is not null)
            {
                var existe = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                    $"SELECT COUNT(1) FROM dbo.{tabla} WHERE Registro = @Registro AND ISNULL(Nulo, 0) = 0;",
                    new { Registro = registro.Value }, commandTimeout: Timeout, cancellationToken: cancellationToken));
                if (existe == 0) return Result<DynamicParameters>.Failure(RrhhErrors.RegistroNoEncontrado("el registro", registro.Value));
            }

            return Result<DynamicParameters>.Success(RrhhParametros.Novedad(tipo, registro ?? 0, command));
        }, cancellationToken);
    }

    // ------------------------------------------------------------------ Cambio de sueldo

    public async Task<ListaRrhh<CambioSueldo>> CambiosSueldoAsync(int? codigoEmpleado, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        if (!await ExisteAsync(connection, RrhhTablas.CambioSueldo, cancellationToken)) return new(false, RrhhTablas.CambioSueldo, []);
        const string sql = $"""
            SELECT CAST(c.Registro AS int) AS Registro, CAST(c.Codigo_empleado AS int) AS CodigoEmpleado, ISNULL(RTRIM(e.nomemp), N'') AS NombreEmpleado,
                   CAST(ISNULL(c.Sueldo_actual, 0) AS numeric(18,2)) AS SueldoActual, CAST(ISNULL(c.Nuevo_sueldo, 0) AS numeric(18,2)) AS NuevoSueldo,
                   CAST(ISNULL(c.Autorizado_por, 0) AS int) AS AutorizadoPor, CAST(ISNULL(c.Motivo, N'') AS nvarchar(100)) AS Motivo,
                   CAST(c.Fecha_registro AS datetime) AS FechaRegistro, CAST(ISNULL(c.Nulo, 0) AS int) AS Nulo
            FROM dbo.{RrhhTablas.CambioSueldo} c
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = c.Codigo_empleado
            WHERE (@Codigo IS NULL OR c.Codigo_empleado = @Codigo)
            ORDER BY c.Registro DESC;
            """;
        var filas = await connection.QueryAsync<CambioSueldo>(new CommandDefinition(sql, new { Codigo = codigoEmpleado },
            commandTimeout: Timeout, cancellationToken: cancellationToken));
        return new(true, RrhhTablas.CambioSueldo, filas.AsList());
    }

    public async Task<Result<int>> CambiarSueldoAsync(CambioSueldoCommand command, CancellationToken cancellationToken = default)
    {
        if (RrhhValidaciones.CambioSueldo(command) is { } error) return Result<int>.Failure(error);
        // El SP también actualiza nomdbfempleados.sueemp: se usa el mismo bloqueo que el mantenimiento de empleados (500).
        return await EjecutarAsync("Cambio de sueldo", "pa_nom_empleados_cambio_sueldo", [RrhhTablas.CambioSueldo], "nomdbfempleados", async connection =>
        {
            var ficha = await FichaAsync(connection, command.CodigoEmpleado, cancellationToken);
            if (ficha is null) return Result<DynamicParameters>.Failure(RrhhErrors.EmpleadoNoEncontrado(command.CodigoEmpleado));
            if (ficha.Nulo != 0) return Result<DynamicParameters>.Failure(RrhhErrors.Validacion("El empleado está inactivo."));
            if (NominaCalculator.Redondear(command.NuevoSueldo) == ficha.Sueldo)
                return Result<DynamicParameters>.Failure(RrhhErrors.Validacion("El nuevo sueldo es igual al actual."));
            var autoriza = await FichaAsync(connection, command.AutorizadoPor, cancellationToken);
            if (autoriza is null || autoriza.Nulo != 0) return Result<DynamicParameters>.Failure(RrhhErrors.Validacion("El empleado que autoriza no existe o está inactivo."));
            return Result<DynamicParameters>.Success(RrhhParametros.CambioSueldo(ficha.Sueldo, command));
        }, cancellationToken);
    }

    // ------------------------------------------------------------------ Salida / despido

    private const string SelectSalida = """
        SELECT e.CodEmp AS CodigoEmpleado, ISNULL(RTRIM(e.nomemp), N'') AS NombreEmpleado, ISNULL(RTRIM(e.cedemp), N'') AS Cedula,
               ISNULL(RTRIM(e.caremp), N'') AS Cargo, ISNULL(RTRIM(d.desdep), N'') AS Departamento, ISNULL(RTRIM(e.telemp), N'') AS Telefono,
               e.fecing AS FechaIngreso, CASE WHEN e.fecsal > '19000101' THEN e.fecsal END AS FechaSalida,
               ISNULL(RTRIM(e.motsal), N'') AS Motivo, e.sueemp AS Sueldo, e.nulo AS Nulo
        FROM dbo.nomdbfempleados e
        LEFT JOIN dbo.nomdbfdepartamentos d ON d.Coddep = e.coddep
        """;

    public async Task<IReadOnlyList<SalidaEmpleado>> SalidasAsync(DateTime? desde, DateTime? hasta, int? codigoEmpleado, CancellationToken cancellationToken = default)
    {
        const string sql = SelectSalida + """

            WHERE (@Codigo IS NOT NULL AND e.CodEmp = @Codigo)
               OR (@Codigo IS NULL AND e.fecsal > '19000101'
                   AND (@Desde IS NULL OR e.fecsal >= @Desde) AND (@Hasta IS NULL OR e.fecsal < DATEADD(day, 1, @Hasta)))
            ORDER BY e.fecsal, e.nomemp;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<SalidaEmpleado>(new CommandDefinition(sql,
            new { Codigo = codigoEmpleado, Desde = desde?.Date, Hasta = hasta?.Date }, commandTimeout: Timeout, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<Result<SalidaEmpleado>> RegistrarSalidaAsync(int codigoEmpleado, SalidaEmpleadoCommand command, CancellationToken cancellationToken = default)
    {
        if (RrhhValidaciones.Salida(command) is { } error) return Result<SalidaEmpleado>.Failure(error);

        // No existe SP de salida: escritura Dapper directa en transacción con el bloqueo del mantenimiento de empleados.
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, RecursoEmpleados, cancellationToken);
            var ficha = await connection.QuerySingleOrDefaultAsync<FichaEmpleado>(new CommandDefinition(
                "SELECT RTRIM(nomemp) AS Nombre, fecing AS FechaIngreso, sueemp AS Sueldo, nulo AS Nulo FROM dbo.nomdbfempleados WITH (UPDLOCK) WHERE CodEmp = @Codigo;",
                new { Codigo = codigoEmpleado }, transaction, Timeout, cancellationToken: cancellationToken));
            if (ficha is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<SalidaEmpleado>.Failure(RrhhErrors.EmpleadoNoEncontrado(codigoEmpleado));
            }

            if (command.FechaSalida.Date < ficha.FechaIngreso.Date)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<SalidaEmpleado>.Failure(RrhhErrors.Validacion("La fecha de salida no puede ser anterior a la fecha de ingreso."));
            }

            var filas = await connection.ExecuteAsync(new CommandDefinition("""
                UPDATE dbo.nomdbfempleados
                SET fecsal = @Fecha, motsal = @Motivo, nulo = CASE WHEN @Inactivar = 1 THEN 1 ELSE nulo END
                WHERE CodEmp = @Codigo;
                """, new { Codigo = codigoEmpleado, Fecha = command.FechaSalida.Date, Motivo = command.Motivo.Trim(), Inactivar = command.Inactivar ? 1 : 0 },
                transaction, Timeout, cancellationToken: cancellationToken));
            if (filas != 1)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<SalidaEmpleado>.Failure(RrhhErrors.EmpleadoNoEncontrado(codigoEmpleado));
            }

            var salida = await connection.QuerySingleAsync<SalidaEmpleado>(new CommandDefinition(SelectSalida + " WHERE e.CodEmp = @Codigo;",
                new { Codigo = codigoEmpleado }, transaction, Timeout, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            return Result<SalidaEmpleado>.Success(salida);
        }
        catch (TimeoutException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return Result<SalidaEmpleado>.Failure(RrhhErrors.Ocupado);
        }
    }

    // ------------------------------------------------------------------ Balance, cobros, regalía

    public async Task<BalanceEmpleadoRrhh?> BalanceAsync(int codigoEmpleado, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var ficha = await connection.QuerySingleOrDefaultAsync<(string Nombre, decimal Balance, decimal Cuota, decimal Activos)>(new CommandDefinition("""
            SELECT RTRIM(e.nomemp), e.balemp, e.cuopre,
                   (SELECT ISNULL(SUM(p.balpre), 0) FROM dbo.nomdbfprestamos p WHERE p.codemp = e.CodEmp AND p.nulo = 0)
            FROM dbo.nomdbfempleados e WHERE e.CodEmp = @Codigo;
            """, new { Codigo = codigoEmpleado }, commandTimeout: Timeout, cancellationToken: cancellationToken));
        if (ficha.Nombre is null) return null;

        // Procedimiento de solo lectura existente; suma también préstamos anulados (defecto heredado documentado).
        var parametros = new DynamicParameters();
        parametros.Add("Codigo_empleado", codigoEmpleado, DbType.Int32);
        parametros.Add("Balance", dbType: DbType.Decimal, direction: ParameterDirection.Output, precision: 18, scale: 2);
        await connection.ExecuteAsync(new CommandDefinition("dbo.pa_nom_empleados_balance", parametros,
            commandType: CommandType.StoredProcedure, commandTimeout: Timeout, cancellationToken: cancellationToken));
        return new BalanceEmpleadoRrhh(codigoEmpleado, ficha.Nombre.Trim(), ficha.Balance, parametros.Get<decimal?>("Balance") ?? 0m, ficha.Activos, ficha.Cuota);
    }

    public async Task<Result<int>> RegistrarCobroAsync(CobroPrestamoCommand command, CancellationToken cancellationToken = default)
    {
        if (RrhhValidaciones.Cobro(command) is { } error) return Result<int>.Failure(error);
        if (command.Codusu <= 0) return Result<int>.Failure(RrhhErrors.Validacion("No se identificó el usuario que registra el cobro."));
        const string procedimiento = "pa_nom_cobros_prestamos_empleados";

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireSessionAsync(connection, RecursoPrestamos, cancellationToken);
        }
        catch (TimeoutException)
        {
            return Result<int>.Failure(RrhhErrors.Ocupado);
        }

        try
        {
            var ficha = await FichaAsync(connection, command.CodigoEmpleado, cancellationToken);
            if (ficha is null) return Result<int>.Failure(RrhhErrors.EmpleadoNoEncontrado(command.CodigoEmpleado));
            var numeros = command.Lineas.Select(linea => linea.NumeroPrestamo.Trim()).ToArray();
            var prestamos = (await connection.QueryAsync<PrestamoParaCobro>(new CommandDefinition("""
                SELECT RTRIM(numpre) AS Numero, codemp AS CodigoEmpleado, fecpre AS Fecha, balpre AS Balance, nulo AS Nulo
                FROM dbo.nomdbfprestamos WHERE numpre IN @Numeros;
                """, new { Numeros = numeros }, commandTimeout: Timeout, cancellationToken: cancellationToken))).AsList();
            foreach (var linea in command.Lineas)
            {
                var prestamo = prestamos.FirstOrDefault(item => string.Equals(item.Numero, linea.NumeroPrestamo.Trim(), StringComparison.OrdinalIgnoreCase));
                if (prestamo is null || prestamo.CodigoEmpleado != command.CodigoEmpleado)
                    return Result<int>.Failure(RrhhErrors.Validacion($"El préstamo {linea.NumeroPrestamo.Trim()} no existe o no pertenece al empleado."));
                if (prestamo.Nulo != 0) return Result<int>.Failure(RrhhErrors.Validacion($"El préstamo {prestamo.Numero} está anulado."));
                if (linea.Monto > prestamo.Balance)
                    return Result<int>.Failure(RrhhErrors.Validacion($"El cobro del préstamo {prestamo.Numero} excede su balance ({prestamo.Balance.ToString("0.00", CultureInfo.InvariantCulture)})."));
            }

            var parametros = new DynamicParameters();
            parametros.Add("cDetalle_xml", RrhhParametros.CobroXml(command, ficha.Nombre, prestamos).ToString(SaveOptions.DisableFormatting), DbType.Xml);
            parametros.Add("Contabilidad_xml", NominaXml.Contabilidad(null, command.Codusu).ToString(SaveOptions.DisableFormatting), DbType.Xml);
            var resultado = await LeerAsync(connection, procedimiento, parametros, cancellationToken);
            if (resultado.Numero is { } numero) return Result<int>.Success(numero);
            Diagnostico(procedimiento, resultado);
            // Defecto heredado: nomdbfcobros.numpre es NOT NULL y el SP no lo inserta; el SP revierte todo.
            return Result<int>.Failure(resultado.Mensaje?.Contains("numpre", StringComparison.OrdinalIgnoreCase) == true
                ? RrhhErrors.CobroDefectoHeredado
                : RrhhErrors.ProcedimientoFallo(procedimiento));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, RecursoPrestamos, CancellationToken.None);
        }
    }

    public async Task<IReadOnlyList<RegaliaEmpleado>> RegaliaAsync(int anio, int? tipoNomina, bool incluirInactivos, CancellationToken cancellationToken = default)
    {
        // Base: salario ordinario (tipo 1 SUELDO) de nóminas no anuladas ni de regalía (nomreg = 0) iniciadas en el año.
        const string sql = """
            SELECT e.CodEmp AS CodigoEmpleado, ISNULL(RTRIM(e.nomemp), N'') AS NombreEmpleado, ISNULL(RTRIM(e.cedemp), N'') AS Cedula,
                   ISNULL(RTRIM(e.caremp), N'') AS Cargo, ISNULL(RTRIM(d.desdep), N'') AS Departamento, e.fecing AS FechaIngreso,
                   e.sueemp AS SueldoActual, ISNULL(s.Nominas, 0) AS Nominas, ISNULL(s.Devengado, 0) AS Devengado, e.nulo AS Nulo
            FROM dbo.nomdbfempleados e
            LEFT JOIN dbo.nomdbfdepartamentos d ON d.Coddep = e.coddep
            LEFT JOIN (
                SELECT d2.codemp, COUNT(DISTINCT n.numnom) AS Nominas, SUM(d2.valor) AS Devengado
                FROM dbo.nomdbfnomina n
                INNER JOIN dbo.nomdbfdetnomina2 d2 ON d2.numnom = n.numnom
                WHERE n.nulo = 0 AND ISNULL(n.nomreg, 0) = 0 AND d2.codtip = 1
                  AND n.fecini >= @Desde AND n.fecini < @Hasta
                GROUP BY d2.codemp
            ) s ON s.codemp = e.CodEmp
            WHERE (@TipoNomina IS NULL OR e.tipnom = @TipoNomina)
              AND (@IncluirInactivos = 1 OR e.nulo = 0 OR ISNULL(s.Devengado, 0) > 0)
            ORDER BY e.nomemp;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var filas = await connection.QueryAsync<FilaRegalia>(new CommandDefinition(sql, new
        {
            Desde = new DateTime(anio, 1, 1),
            Hasta = new DateTime(anio + 1, 1, 1),
            TipoNomina = tipoNomina,
            IncluirInactivos = incluirInactivos ? 1 : 0,
        }, commandTimeout: Timeout, cancellationToken: cancellationToken));
        return filas.Select(fila => new RegaliaEmpleado(fila.CodigoEmpleado, fila.NombreEmpleado, fila.Cedula, fila.Cargo, fila.Departamento,
            fila.FechaIngreso, fila.SueldoActual, fila.Nominas, fila.Devengado, RrhhCalculos.Regalia(fila.Devengado), fila.Nulo)).ToList();
    }

    public async Task<IReadOnlyList<ReciboRegalia>> RecibosRegaliaAsync(int numeroNomina, CancellationToken cancellationToken = default)
    {
        // nomrepnomina009 (recibo de descargo de salario de Navidad) lee view_nom_regalia; una fila por empleado.
        const string sql = """
            SELECT DISTINCT r.numnom AS NumeroNomina, r.fecini AS FechaInicial, r.fecfin AS FechaFinal, ISNULL(r.nomreg, 0) AS Nomreg,
                   r.codemp AS CodigoEmpleado, ISNULL(RTRIM(r.nomemp), N'') AS NombreEmpleado, ISNULL(RTRIM(r.cedemp), N'') AS Cedula,
                   ISNULL(RTRIM(r.caremp), N'') AS Cargo, ISNULL(RTRIM(r.desdep), N'') AS Departamento, r.fecing AS FechaIngreso,
                   r.sueemp AS Sueldo, r.monnom AS Monto
            FROM dbo.view_nom_regalia r
            WHERE r.numnom = @Numero AND r.nulo = 0
            ORDER BY NombreEmpleado;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ReciboRegalia>(new CommandDefinition(sql, new { Numero = numeroNomina },
            commandTimeout: Timeout, cancellationToken: cancellationToken))).AsList();
    }

    // ------------------------------------------------------------------ Infraestructura común

    private static async Task<bool> ExisteAsync(DbConnection connection, string tabla, CancellationToken cancellationToken) =>
        await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT CASE WHEN OBJECT_ID(@Nombre, N'U') IS NULL THEN 0 ELSE 1 END;",
            new { Nombre = "dbo." + tabla }, commandTimeout: Timeout, cancellationToken: cancellationToken)) == 1;

    private static Task<FichaEmpleado?> FichaAsync(DbConnection connection, int codigo, CancellationToken cancellationToken) =>
        connection.QuerySingleOrDefaultAsync<FichaEmpleado>(new CommandDefinition(
            "SELECT RTRIM(nomemp) AS Nombre, fecing AS FechaIngreso, sueemp AS Sueldo, nulo AS Nulo FROM dbo.nomdbfempleados WHERE CodEmp = @Codigo;",
            new { Codigo = codigo }, commandTimeout: Timeout, cancellationToken: cancellationToken));

    private static Task<FilaSolicitud?> SolicitudAsync(DbConnection connection, int registro, CancellationToken cancellationToken) =>
        connection.QuerySingleOrDefaultAsync<FilaSolicitud>(new CommandDefinition($"""
            SELECT CAST(Registro AS int) AS Registro, CAST(Codigo_empleado AS int) AS CodigoEmpleado, CAST(ISNULL(Dias_solicitados, 0) AS int) AS DiasSolicitados,
                   CAST(Fecha_inicio AS datetime) AS FechaInicio, CAST(ISNULL(Solicitud_aprobada, 0) AS int) AS Aprobada, CAST(ISNULL(Nulo, 0) AS int) AS Nulo
            FROM dbo.{RrhhTablas.Solicitud} WHERE Registro = @Registro;
            """, new { Registro = registro }, commandTimeout: Timeout, cancellationToken: cancellationToken));

    /// <summary>Verifica tablas, toma el bloqueo de sesión, prepara parámetros (validaciones con BD) y ejecuta el SP.</summary>
    private async Task<Result<int>> EjecutarAsync(
        string proceso,
        string procedimiento,
        IReadOnlyList<string> tablasRequeridas,
        string recurso,
        Func<DbConnection, Task<Result<DynamicParameters>>> preparar,
        CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        foreach (var tabla in tablasRequeridas)
        {
            if (!await ExisteAsync(connection, tabla, cancellationToken))
                return Result<int>.Failure(RrhhErrors.TablaInexistente(proceso, procedimiento, tabla));
        }

        var bloqueo = recurso == "nomdbfempleados" ? RecursoEmpleados : $"DukeERP:{recurso}:write";
        try
        {
            await SqlApplicationLock.AcquireSessionAsync(connection, bloqueo, cancellationToken);
        }
        catch (TimeoutException)
        {
            return Result<int>.Failure(RrhhErrors.Ocupado);
        }

        try
        {
            var preparado = await preparar(connection);
            if (!preparado.IsSuccess) return Result<int>.Failure(preparado.Error);
            var resultado = await LeerAsync(connection, "dbo." + procedimiento, preparado.Value!, cancellationToken);
            if (resultado.Numero is { } numero) return Result<int>.Success(numero);
            Diagnostico(procedimiento, resultado);
            // Retorno -1 + cErrorMessage = validación del SP; 0 + cErrorNumber = error capturado y revertido.
            return Result<int>.Failure(resultado.Tecnico ? RrhhErrors.ProcedimientoFallo(procedimiento) : RrhhErrors.ProcedimientoRechazo(procedimiento));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, bloqueo, CancellationToken.None);
        }
    }

    private static async Task<RrhhResultadoSp> LeerAsync(DbConnection connection, string procedimiento, DynamicParameters parametros, CancellationToken cancellationToken)
    {
        var filas = new List<IReadOnlyDictionary<string, object?>>();
        try
        {
            await ProcedureResultReader.ReadIntoAsync(connection, new CommandDefinition(procedimiento, parametros,
                commandType: CommandType.StoredProcedure, commandTimeout: Timeout, cancellationToken: cancellationToken), filas, cancellationToken);
            return RrhhResultadoSp.Interpretar(filas);
        }
        catch (SqlException ex)
        {
            // Errores no capturables por el TRY del SP (p. ej. 208 objeto inexistente) dejan su BEGIN TRANSACTION abierto.
            await connection.ExecuteAsync(new CommandDefinition("IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;", cancellationToken: CancellationToken.None));
            var parcial = RrhhResultadoSp.Interpretar(filas);
            return parcial with { Mensaje = string.IsNullOrWhiteSpace(parcial.Mensaje) ? ex.Message : $"{parcial.Mensaje} | {ex.Message}", Tecnico = true };
        }
    }

    private void Diagnostico(string procedimiento, RrhhResultadoSp resultado) =>
        LogProcedimientoFallido(log, procedimiento, resultado.Retorno, resultado.Mensaje ?? string.Empty);

    [LoggerMessage(5301, LogLevel.Warning, "RR. HH.: {Procedimiento} no confirmó la operación (Retorno '{Retorno}'): {Mensaje}")]
    private static partial void LogProcedimientoFallido(ILogger logger, string procedimiento, string retorno, string mensaje);
}
