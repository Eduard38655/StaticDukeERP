using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Nomina;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;

namespace DukeERP.Infrastructure.Modules.Nomina;

/// <summary>
/// 526 Registro de préstamos vía dbo.pa_nom_prestamos_empleados (llamado tal cual) y consultas 576.
/// Defectos heredados documentados en la spec: el balance del empleado (pa_nom_empleados_balance) suma
/// también préstamos anulados; el préstamo no genera entrada contable (Codtip vacío, como hoy en legacy).
/// </summary>
public sealed class NominaPrestamosQueries(ISqlConnectionFactory connectionFactory) : INominaPrestamos
{
    private const string Recurso = "DukeERP:nomdbfprestamos:write";

    private sealed record EmpleadoNombre(string Nombre, int Nulo);

    private const string SelectPrestamo = """
        SELECT RTRIM(p.numpre) AS Numero, p.fecpre AS Fecha, p.codemp AS CodigoEmpleado, ISNULL(RTRIM(e.nomemp), '') AS NombreEmpleado,
               p.totpre AS Total, p.balpre AS Balance, ISNULL(e.cuopre, 0) AS CuotaEmpleado, p.nulo AS Nulo,
               RTRIM(p.codtra) AS Transaccion, RTRIM(p.notpre) AS Nota, ISNULL(p.codtip, 0) AS Tipo, ISNULL(RTRIM(p.horpre), '') AS Hora,
               ISNULL(RTRIM(d.desdep), '') AS Departamento
        FROM dbo.nomdbfprestamos p
        LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = p.codemp
        LEFT JOIN dbo.nomdbfdepartamentos d ON d.Coddep = e.coddep
        """;

    public async Task<IReadOnlyList<PrestamoEmpleado>> ListarAsync(int? codigoEmpleado, DateTime? desde, DateTime? hasta, bool incluirAnulados, bool soloConBalance, CancellationToken cancellationToken = default)
    {
        var sql = SelectPrestamo + """

            WHERE (@CodigoEmpleado IS NULL OR p.codemp = @CodigoEmpleado)
              AND (@Desde IS NULL OR p.fecpre >= @Desde)
              AND (@Hasta IS NULL OR p.fecpre < DATEADD(day, 1, @Hasta))
              AND (@IncluirAnulados = 1 OR p.nulo = 0)
              AND (@SoloConBalance = 0 OR (p.balpre > 0 AND p.nulo = 0))
            ORDER BY e.nomemp, p.numpre;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<PrestamoEmpleado>(new CommandDefinition(sql, new
        {
            CodigoEmpleado = codigoEmpleado,
            Desde = desde?.Date,
            Hasta = hasta?.Date,
            IncluirAnulados = incluirAnulados ? 1 : 0,
            SoloConBalance = soloConBalance ? 1 : 0,
        }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<PrestamoEmpleado?> ObtenerAsync(string numero, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<PrestamoEmpleado>(new CommandDefinition(
            SelectPrestamo + " WHERE p.numpre = @Numero;", new { Numero = (numero ?? string.Empty).Trim() }, cancellationToken: cancellationToken));
    }

    public Task<Result<string>> CrearAsync(PrestamoCommand command, CancellationToken cancellationToken = default) =>
        GuardarAsync(null, command, cancellationToken);

    public Task<Result<string>> ActualizarAsync(string numero, PrestamoCommand command, CancellationToken cancellationToken = default) =>
        GuardarAsync((numero ?? string.Empty).Trim(), command, cancellationToken);

    private async Task<Result<string>> GuardarAsync(string? numero, PrestamoCommand command, CancellationToken cancellationToken)
    {
        var error = NominaValidaciones.Prestamo(command);
        if (error is not null) return Result<string>.Failure(error);
        if (command.Codusu <= 0) return Result<string>.Failure(NominaErrors.Validacion("No se identificó el usuario que registra el préstamo."));

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireSessionAsync(connection, Recurso, cancellationToken);
        }
        catch (TimeoutException)
        {
            return Result<string>.Failure(Error.Conflict("Nomina.Ocupado", "Otro usuario está registrando préstamos; intente de nuevo."));
        }

        try
        {
            var empleado = await connection.QuerySingleOrDefaultAsync<EmpleadoNombre>(new CommandDefinition(
                "SELECT RTRIM(nomemp) AS Nombre, nulo AS Nulo FROM dbo.nomdbfempleados WHERE CodEmp = @CodigoEmpleado;",
                new { command.CodigoEmpleado }, cancellationToken: cancellationToken));
            if (empleado is null) return Result<string>.Failure(NominaErrors.RegistroNoEncontrado("el empleado", command.CodigoEmpleado.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            if (numero is null && empleado.Nulo != 0) return Result<string>.Failure(NominaErrors.Validacion("El empleado está inactivo."));

            var balance = command.Total;
            var transaccion = string.Empty;
            if (numero is not null)
            {
                var actual = await ObtenerAsync(numero, cancellationToken);
                if (actual is null) return Result<string>.Failure(NominaErrors.RegistroNoEncontrado("el préstamo", numero));
                if (actual.Nulo != 0) return Result<string>.Failure(NominaErrors.Validacion("El préstamo está anulado y no admite cambios."));
                if (actual.CodigoEmpleado != command.CodigoEmpleado)
                {
                    return Result<string>.Failure(NominaErrors.Validacion("No se puede cambiar el empleado de un préstamo existente."));
                }

                // Conserva lo ya cobrado: balance nuevo = total nuevo − (total anterior − balance anterior).
                var cobrado = actual.Total - actual.Balance;
                balance = command.Total - cobrado;
                if (balance < 0)
                {
                    return Result<string>.Failure(NominaErrors.Validacion($"El total no puede ser menor que lo ya cobrado ({cobrado.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)})."));
                }

                transaccion = actual.Transaccion;
            }

            var detalle = NominaXml.Prestamo(numero, command, empleado.Nombre, balance, transaccion);
            var contabilidad = NominaXml.Contabilidad(null, command.Codusu);
            var resultado = await NominaProcedimientos.EjecutarAsync(connection, "dbo.pa_nom_prestamos_empleados",
                [("cDetalle_xml", detalle), ("Contabilidad_xml", contabilidad)], cancellationToken);
            var retorno = resultado?.RetornoTexto ?? string.Empty;
            return retorno.Length > 0 && string.IsNullOrWhiteSpace(resultado?.CErrorMessage)
                ? Result<string>.Success(retorno)
                : Result<string>.Failure(NominaErrors.ProcedimientoFallo("pa_nom_prestamos_empleados", resultado?.CErrorMessage));
        }
        catch (SqlException ex)
        {
            return Result<string>.Failure(NominaErrors.ProcedimientoFallo("pa_nom_prestamos_empleados", ex.Message));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, Recurso, CancellationToken.None);
        }
    }

    public async Task<IReadOnlyList<BalancePrestamoEmpleado>> BalancesAsync(DateTime? aLaFecha, int? codigoEmpleado, CancellationToken cancellationToken = default)
    {
        // Procedimiento de solo lectura existente (nomrepprestamo_balance_fecha001).
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var filas = await connection.QueryAsync<(int Codemp, string Nomemp, decimal Balance)>(new CommandDefinition(
            "dbo.pa_nom_prestamo_balance_Fecha",
            new { AlaFecha = aLaFecha?.Date, CodigoEmpleado = codigoEmpleado },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));
        return filas.Select(fila => new BalancePrestamoEmpleado(fila.Codemp, (fila.Nomemp ?? string.Empty).Trim(), fila.Balance)).ToList();
    }

    public async Task<IReadOnlyList<CobroPrestamo>> CobrosAsync(int? codigoEmpleado, DateTime? desde, DateTime? hasta, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT c.numcob AS Numero, c.feccob AS Fecha, c.codemp AS CodigoEmpleado, ISNULL(RTRIM(e.nomemp), '') AS NombreEmpleado,
                   RTRIM(c.numref) AS Referencia, c.totcob AS Total, c.nulo AS Nulo, ISNULL(RTRIM(c.codtra), '') AS Transaccion,
                   ISNULL(e.balemp, 0) AS BalanceEmpleado
            FROM dbo.nomdbfcobros c
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = c.codemp
            WHERE (@CodigoEmpleado IS NULL OR c.codemp = @CodigoEmpleado)
              AND (@Desde IS NULL OR c.feccob >= @Desde)
              AND (@Hasta IS NULL OR c.feccob < DATEADD(day, 1, @Hasta))
            ORDER BY c.feccob, c.numcob;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<CobroPrestamo>(new CommandDefinition(sql,
            new { CodigoEmpleado = codigoEmpleado, Desde = desde?.Date, Hasta = hasta?.Date }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlyList<CobroPrestamoDetalle>> CobroDetalleAsync(int numeroCobro, CancellationToken cancellationToken = default)
    {
        // nomdbfdetcobros.numcob es char(10) mientras nomdbfcobros.numcob es int: se compara como texto.
        const string sql = """
            SELECT @Numero AS NumeroCobro, RTRIM(numpre) AS NumeroPrestamo, moncob AS Monto, fecpre AS FechaPrestamo, balpre AS BalancePrestamo
            FROM dbo.nomdbfdetcobros
            WHERE LTRIM(RTRIM(numcob)) = CAST(@Numero AS varchar(10))
            ORDER BY numpre;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<CobroPrestamoDetalle>(new CommandDefinition(sql, new { Numero = numeroCobro }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<EstadoPrestamos?> EstadoAsync(int codigoEmpleado, DateTime desde, DateTime hasta, CancellationToken cancellationToken = default)
    {
        // nomrepestado001: débitos = préstamos activos; créditos = cobros activos (detalle por préstamo).
        const string sql = """
            SELECT RTRIM(nomemp) FROM dbo.nomdbfempleados WHERE CodEmp = @Codigo;

            SELECT ISNULL(SUM(m.Debito - m.Credito), 0)
            FROM (
                SELECT p.totpre AS Debito, CAST(0 AS numeric(18,2)) AS Credito, p.fecpre AS Fecha
                FROM dbo.nomdbfprestamos p WHERE p.codemp = @Codigo AND p.nulo = 0
                UNION ALL
                SELECT 0, d.moncob, c.feccob
                FROM dbo.nomdbfcobros c INNER JOIN dbo.nomdbfdetcobros d ON LTRIM(RTRIM(d.numcob)) = CAST(c.numcob AS varchar(10))
                WHERE c.codemp = @Codigo AND c.nulo = 0
            ) m
            WHERE m.Fecha < @Desde;

            SELECT m.Fecha, m.Documento, m.Nomina, m.Tipo, m.Debito, m.Credito
            FROM (
                SELECT p.fecpre AS Fecha, RTRIM(p.numpre) AS Documento, CAST('' AS varchar(10)) AS Nomina, 'PRESTAMO' AS Tipo,
                       p.totpre AS Debito, CAST(0 AS numeric(18,2)) AS Credito, 0 AS Orden
                FROM dbo.nomdbfprestamos p WHERE p.codemp = @Codigo AND p.nulo = 0
                UNION ALL
                SELECT c.feccob, CAST(c.numcob AS varchar(10)), RTRIM(c.numref), 'COBRO', CAST(0 AS numeric(18,2)), d.moncob, 1
                FROM dbo.nomdbfcobros c INNER JOIN dbo.nomdbfdetcobros d ON LTRIM(RTRIM(d.numcob)) = CAST(c.numcob AS varchar(10))
                WHERE c.codemp = @Codigo AND c.nulo = 0
            ) m
            WHERE m.Fecha >= @Desde AND m.Fecha < DATEADD(day, 1, @Hasta)
            ORDER BY m.Fecha, m.Orden, m.Documento;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql,
            new { Codigo = codigoEmpleado, Desde = desde.Date, Hasta = hasta.Date }, cancellationToken: cancellationToken));
        var nombre = await grid.ReadSingleOrDefaultAsync<string>();
        if (nombre is null) return null;
        var anterior = await grid.ReadSingleAsync<decimal>();
        var movimientos = (await grid.ReadAsync<MovimientoEstadoPrestamo>()).ToList();
        return new EstadoPrestamos(codigoEmpleado, nombre.Trim(), anterior, movimientos);
    }
}
