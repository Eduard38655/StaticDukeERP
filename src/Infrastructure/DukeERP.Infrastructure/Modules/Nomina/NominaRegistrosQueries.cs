using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Nomina;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;

namespace DukeERP.Infrastructure.Modules.Nomina;

/// <summary>
/// 527 Ingresos/deducciones variables vía dbo.pa_nom_registros (nomdbfregistros/nomdbfdetregistros), que
/// alimentan el cálculo por view_nom_debcre_Variables. 575 consulta los mismos registros.
/// </summary>
public sealed class NominaRegistrosQueries(ISqlConnectionFactory connectionFactory) : INominaRegistros
{
    private const string Recurso = "DukeERP:nomdbfregistros:write";

    private const string SelectRegistro = """
        SELECT r.numreg AS Numero, r.fecreg AS Fecha, r.codtip AS CodigoTipo, ISNULL(RTRIM(t.destip), '') AS DescripcionTipo,
               ISNULL(t.funtip, 0) AS Funcion, r.totreg AS Total, ISNULL(r.canemp, 0) AS CantidadEmpleados, r.nulo AS Nulo,
               ISNULL(RTRIM(r.horreg), '') AS Hora
        FROM dbo.nomdbfregistros r
        LEFT JOIN dbo.nomdbftipodebcre t ON t.codtip = r.codtip
        """;

    public async Task<IReadOnlyList<RegistroVariable>> ListarAsync(DateTime? desde, DateTime? hasta, int? codigoTipo, bool incluirAnulados, CancellationToken cancellationToken = default)
    {
        var sql = SelectRegistro + """

            WHERE (@Desde IS NULL OR r.fecreg >= @Desde)
              AND (@Hasta IS NULL OR r.fecreg < DATEADD(day, 1, @Hasta))
              AND (@CodigoTipo IS NULL OR r.codtip = @CodigoTipo)
              AND (@IncluirAnulados = 1 OR r.nulo = 0)
            ORDER BY r.fecreg DESC, r.numreg DESC;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<RegistroVariable>(new CommandDefinition(sql, new
        {
            Desde = desde?.Date,
            Hasta = hasta?.Date,
            CodigoTipo = codigoTipo,
            IncluirAnulados = incluirAnulados ? 1 : 0,
        }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<RegistroVariableDetalle?> ObtenerAsync(int numero, CancellationToken cancellationToken = default)
    {
        var sql = SelectRegistro + """
             WHERE r.numreg = @Numero;

            SELECT d.codemp AS CodigoEmpleado, ISNULL(RTRIM(e.nomemp), '') AS NombreEmpleado, ISNULL(RTRIM(e.caremp), '') AS Cargo,
                   d.canreg AS Cantidad, d.monreg AS Monto, CAST(d.ordreg AS int) AS Orden
            FROM dbo.nomdbfdetregistros d
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = d.codemp
            WHERE d.numreg = @Numero
            ORDER BY d.ordreg;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { Numero = numero }, cancellationToken: cancellationToken));
        var encabezado = await grid.ReadSingleOrDefaultAsync<RegistroVariable>();
        if (encabezado is null) return null;
        var lineas = (await grid.ReadAsync<RegistroVariableLinea>()).ToList();
        return new RegistroVariableDetalle(encabezado, lineas);
    }

    public Task<Result<int>> CrearAsync(RegistroVariableCommand command, CancellationToken cancellationToken = default) =>
        GuardarAsync(null, command, cancellationToken);

    public Task<Result<int>> ActualizarAsync(int numero, RegistroVariableCommand command, CancellationToken cancellationToken = default) =>
        GuardarAsync(numero, command, cancellationToken);

    private async Task<Result<int>> GuardarAsync(int? numero, RegistroVariableCommand command, CancellationToken cancellationToken)
    {
        var error = NominaValidaciones.Registro(command);
        if (error is not null) return Result<int>.Failure(error);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireSessionAsync(connection, Recurso, cancellationToken);
        }
        catch (TimeoutException)
        {
            return Result<int>.Failure(Error.Conflict("Nomina.Ocupado", "Otro usuario está guardando registros; intente de nuevo."));
        }

        try
        {
            var validacion = await connection.QuerySingleAsync<ValidacionRegistro>(new CommandDefinition("""
                SELECT
                    (SELECT COUNT(1) FROM dbo.nomdbftipodebcre WHERE codtip = @CodigoTipo AND nulo = 0) AS TipoValido,
                    (SELECT COUNT(1) FROM dbo.nomdbfregistros WHERE numreg = @Numero AND nulo = 0) AS RegistroActivo,
                    (SELECT COUNT(1) FROM dbo.nomdbfnomina WHERE nulo = 0 AND estnom > 0
                        AND ISNULL((SELECT fecreg FROM dbo.nomdbfregistros WHERE numreg = @Numero), @Fecha) BETWEEN fecini AND fecfin) AS NominaCerradaAnterior,
                    (SELECT COUNT(1) FROM dbo.nomdbfnomina WHERE nulo = 0 AND estnom > 0 AND @Fecha BETWEEN fecini AND fecfin) AS NominaCerradaNueva;
                """, new { command.CodigoTipo, Numero = numero, Fecha = command.Fecha.Date }, cancellationToken: cancellationToken));
            if (validacion.TipoValido == 0) return Result<int>.Failure(NominaErrors.AjusteTipoInvalido(command.CodigoTipo));
            if (numero is not null && validacion.RegistroActivo == 0)
            {
                return Result<int>.Failure(NominaErrors.RegistroNoEncontrado("el registro activo", numero.Value.ToString(CultureInfo.InvariantCulture)));
            }

            if (validacion.NominaCerradaNueva > 0 || (numero is not null && validacion.NominaCerradaAnterior > 0))
            {
                return Result<int>.Failure(NominaErrors.Validacion("La fecha del registro pertenece al período de una nómina ya cerrada."));
            }

            var codigos = command.Lineas.Select(linea => linea.CodigoEmpleado).Distinct().ToArray();
            var existentes = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.nomdbfempleados WHERE CodEmp IN @Codigos;", new { Codigos = codigos }, cancellationToken: cancellationToken));
            if (existentes != codigos.Length) return Result<int>.Failure(NominaErrors.Validacion("Uno o más empleados del registro no existen."));

            var xml = NominaXml.Registro(numero, command, NominaValidaciones.TotalRegistro(command));
            var resultado = await NominaProcedimientos.EjecutarAsync(connection, "dbo.pa_nom_registros", [("cDetalle_xml", xml)], cancellationToken);
            return NominaProcedimientos.NumeroEntero(resultado, "pa_nom_registros");
        }
        catch (SqlException ex)
        {
            return Result<int>.Failure(NominaErrors.ProcedimientoFallo("pa_nom_registros", ex.Message));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, Recurso, CancellationToken.None);
        }
    }

    private sealed record ValidacionRegistro(int TipoValido, int RegistroActivo, int NominaCerradaAnterior, int NominaCerradaNueva);
}
