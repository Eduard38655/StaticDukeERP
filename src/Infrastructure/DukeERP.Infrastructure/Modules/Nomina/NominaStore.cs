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
/// 525/528/551: insumos del cálculo, dbo.pa_nom_nomina (INSERTAR/MODIFICAR) y dbo.pa_nom_nomina_cierre,
/// ambos llamados tal cual. Los procedimientos manejan su transacción: se protege con bloqueo de sesión.
/// </summary>
public sealed class NominaStore(ISqlConnectionFactory connectionFactory, INominaCatalogos catalogos) : INominaStore
{
    private const string Recurso = "DukeERP:nomdbfnomina:write";

    public async Task<DatosCalculoNomina> CargarDatosCalculoAsync(CalcularNominaRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        const string sql = """
            SELECT e.CodEmp AS Codigo, RTRIM(e.nomemp) AS Nombre, RTRIM(e.cedemp) AS Cedula, RTRIM(e.caremp) AS Cargo,
                   ISNULL(RTRIM(d.desdep), '') AS Departamento, RTRIM(e.cueban) AS CuentaBanco, e.sueemp AS Sueldo, e.tippag AS TipoPago,
                   e.sinafp AS SinAfp, e.sinars AS SinArs, e.sinisr AS SinIsr, e.cuopre AS CuotaPrestamo,
                   ISNULL((SELECT SUM(p.balpre) FROM dbo.nomdbfprestamos p WHERE p.codemp = e.CodEmp AND p.nulo = 0 AND p.balpre > 0), 0) AS BalancePrestamos
            FROM dbo.nomdbfempleados e
            LEFT JOIN dbo.nomdbfdepartamentos d ON d.Coddep = e.coddep
            WHERE e.nulo = 0
              AND ISNULL(e.no_nomina, 0) = 0
              AND e.tippag = @TipoPago
              AND (@TipoNomina = 0 OR e.tipnom = @TipoNomina)
              AND e.fecing < DATEADD(day, 1, @FechaFinal)
            ORDER BY e.CodEmp;

            SELECT f.codemp AS CodigoEmpleado, f.codtip AS CodigoTipo, f.valor AS Valor
            FROM dbo.nomdbfdebcrefijos f;

            SELECT v.codemp AS CodigoEmpleado, v.codtip AS CodigoTipo, CAST(SUM(v.ImpReg) AS numeric(18,2)) AS Valor
            FROM dbo.view_nom_debcre_Variables v
            WHERE v.fecreg >= @FechaInicial AND v.fecreg < DATEADD(day, 1, @FechaFinal)
            GROUP BY v.codemp, v.codtip;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            request.TipoPago,
            request.TipoNomina,
            FechaInicial = request.FechaInicial.Date,
            FechaFinal = request.FechaFinal.Date,
        }, cancellationToken: cancellationToken));
        var empleados = (await grid.ReadAsync<EmpleadoParaNomina>()).ToList();
        var fijos = (await grid.ReadAsync<ValorEmpleadoTipo>()).ToList();
        var variables = (await grid.ReadAsync<ValorEmpleadoTipo>()).ToList();
        var tipos = await catalogos.ListarTiposAsync(cancellationToken);
        return new DatosCalculoNomina(empleados, tipos, fijos, variables);
    }

    private const string SelectResumen = """
        SELECT numnom AS Numero, fecini AS FechaInicial, fecfin AS FechaFinal, totnom AS Total, canemp AS CantidadEmpleados,
               estnom AS Estado, nulo AS Nulo, ISNULL(RTRIM(notnom), '') AS Nota, ISNULL(Tipnom, 0) AS TipoNomina,
               ISNULL(RTRIM(codtra), '') AS Transaccion
        FROM dbo.nomdbfnomina
        """;

    public async Task<IReadOnlyList<NominaResumen>> ListarAsync(DateTime? desde, DateTime? hasta, CancellationToken cancellationToken = default)
    {
        var sql = SelectResumen + """

            WHERE (@Desde IS NULL OR fecfin >= @Desde) AND (@Hasta IS NULL OR fecini < DATEADD(day, 1, @Hasta))
            ORDER BY numnom DESC;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<NominaResumen>(new CommandDefinition(sql,
            new { Desde = desde?.Date, Hasta = hasta?.Date }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<NominaDetalle?> ObtenerAsync(int numero, CancellationToken cancellationToken = default)
    {
        var sql = SelectResumen + """
             WHERE numnom = @Numero;

            SELECT d.codemp AS CodigoEmpleado, ISNULL(RTRIM(e.nomemp), '') AS Nombre, ISNULL(RTRIM(e.cedemp), '') AS Cedula,
                   ISNULL(RTRIM(e.caremp), '') AS Cargo, ISNULL(RTRIM(dep.desdep), '') AS Departamento, ISNULL(RTRIM(e.cueban), '') AS CuentaBanco,
                   d.monnom AS Neto
            FROM dbo.nomdbfdetnomina d
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = d.codemp
            LEFT JOIN dbo.nomdbfdepartamentos dep ON dep.Coddep = e.coddep
            WHERE d.numnom = @Numero
            ORDER BY d.codemp;

            SELECT x.codemp AS CodigoEmpleado, x.codtip AS CodigoTipo, ISNULL(RTRIM(t.destip), '') AS Descripcion,
                   ISNULL(t.funtip, 0) AS Funcion, x.valor AS Valor
            FROM dbo.nomdbfdetnomina2 x
            LEFT JOIN dbo.nomdbftipodebcre t ON t.codtip = x.codtip
            WHERE x.numnom = @Numero
            ORDER BY x.codemp, x.codtip;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { Numero = numero }, cancellationToken: cancellationToken));
        var encabezado = await grid.ReadSingleOrDefaultAsync<NominaResumen>();
        if (encabezado is null) return null;
        var lineas = (await grid.ReadAsync<LineaNomina>()).ToList();
        var desglose = (await grid.ReadAsync<DesgloseFila>()).ToLookup(fila => fila.CodigoEmpleado);
        var empleados = lineas.Select(linea =>
        {
            var detalle = desglose[linea.CodigoEmpleado]
                .Select(fila => new NominaDesglose(fila.CodigoTipo, fila.Descripcion, fila.Funcion, fila.Valor))
                .ToList();
            return new NominaEmpleado(linea.CodigoEmpleado, linea.Nombre, linea.Cedula, linea.Cargo, linea.Departamento,
                linea.CuentaBanco,
                detalle.Where(fila => fila.Funcion == NominaCalculator.FuncionIngreso).Sum(fila => fila.Valor),
                detalle.Where(fila => fila.Funcion == NominaCalculator.FuncionDeduccion).Sum(fila => fila.Valor),
                linea.Neto, detalle);
        }).ToList();
        return new NominaDetalle(encabezado, empleados);
    }

    public async Task<Result<int>> GuardarAsync(int? numero, NominaCalculada nomina, string nota, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(nomina);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireSessionAsync(connection, Recurso, cancellationToken);
        }
        catch (TimeoutException)
        {
            return Result<int>.Failure(Ocupado);
        }

        try
        {
            if (numero is not null)
            {
                // Revalida dentro del bloqueo: otro usuario pudo cerrar la nómina después del cálculo.
                var estado = await EstadoAsync(connection, numero.Value, cancellationToken);
                if (estado is null) return Result<int>.Failure(NominaErrors.NoEncontrada(numero.Value));
                if (estado.Estado != 0 || estado.Nulo != 0) return Result<int>.Failure(NominaErrors.NoModificable(numero.Value));
            }

            var resultado = await NominaProcedimientos.EjecutarAsync(connection, "dbo.pa_nom_nomina",
                [("cDetalle_xml", NominaXml.Nomina(numero, nomina, nota))], cancellationToken);
            return NominaProcedimientos.NumeroEntero(resultado, "pa_nom_nomina");
        }
        catch (SqlException ex)
        {
            return Result<int>.Failure(NominaErrors.ProcedimientoFallo("pa_nom_nomina", ex.Message));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, Recurso, CancellationToken.None);
        }
    }

    public async Task<IReadOnlyList<CuentaContableNomina>> ListarCuentasAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<CuentaContableNomina>(new CommandDefinition(
            "SELECT RTRIM(codcue) AS Codigo, RTRIM(descue) AS Descripcion FROM dbo.condbfcatalogo WHERE nulo = 0 ORDER BY codcue;",
            cancellationToken: cancellationToken))).AsList();
    }

    public async Task<IReadOnlySet<string>> CuentasValidasAsync(IEnumerable<string> cuentas, CancellationToken cancellationToken = default)
    {
        var lista = cuentas.Where(cuenta => !string.IsNullOrWhiteSpace(cuenta)).Select(cuenta => cuenta.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (lista.Length == 0) return new HashSet<string>(StringComparer.Ordinal);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var validas = await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT DISTINCT RTRIM(codcue) FROM dbo.condbfcatalogo WHERE nulo = 0 AND RTRIM(codcue) IN @Cuentas;",
            new { Cuentas = lista }, cancellationToken: cancellationToken));
        return validas.Select(cuenta => cuenta.Trim()).ToHashSet(StringComparer.Ordinal);
    }

    public async Task<Result<CierreNominaResultado>> CerrarAsync(
        NominaDetalle nomina,
        CerrarNominaCommand command,
        IReadOnlyList<AsientoNominaLinea>? asiento,
        IReadOnlyList<PrestamoDescontado> prestamos,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(nomina);
        ArgumentNullException.ThrowIfNull(command);
        var numero = nomina.Encabezado.Numero;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireSessionAsync(connection, Recurso, cancellationToken);
        }
        catch (TimeoutException)
        {
            return Result<CierreNominaResultado>.Failure(Ocupado);
        }

        try
        {
            var estado = await EstadoAsync(connection, numero, cancellationToken);
            if (estado is null) return Result<CierreNominaResultado>.Failure(NominaErrors.NoEncontrada(numero));
            if (estado.Estado != 0 || estado.Nulo != 0) return Result<CierreNominaResultado>.Failure(NominaErrors.NoModificable(numero));

            var detalle = NominaXml.Cierre(nomina.Encabezado, command.FormaPago, command.Codusu, prestamos);
            var contabilidad = NominaXml.Contabilidad(asiento, command.Codusu);
            try
            {
                await NominaProcedimientos.EjecutarAsync(connection, "dbo.pa_nom_nomina_cierre",
                    [("cDetalle_xml", detalle), ("Contabilidad_xml", contabilidad)], cancellationToken);
            }
            catch (SqlException ex)
            {
                // pa_nom_nomina_cierre no abre transacción: un error puede dejar la nómina ya marcada.
                var despues = await EstadoAsync(connection, numero, CancellationToken.None);
                return Result<CierreNominaResultado>.Failure(despues is { Estado: > 0 }
                    ? Error.Conflict("Nomina.CierreParcial",
                        $"La nómina {numero.ToString(CultureInfo.InvariantCulture)} quedó marcada como cerrada, pero el procedimiento reportó un error " +
                        $"(revise balances de préstamos y la entrada contable): {ex.Message}")
                    : NominaErrors.ProcedimientoFallo("pa_nom_nomina_cierre", ex.Message));
            }

            var final = await EstadoAsync(connection, numero, cancellationToken);
            return final is { Estado: > 0 }
                ? Result<CierreNominaResultado>.Success(new CierreNominaResultado(numero, final.Transaccion))
                : Result<CierreNominaResultado>.Failure(NominaErrors.ProcedimientoFallo("pa_nom_nomina_cierre", "la nómina no quedó cerrada."));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, Recurso, CancellationToken.None);
        }
    }

    public async Task<IReadOnlyList<NominaHistorialEmpleado>> HistorialAsync(int? codigoEmpleado, DateTime desde, DateTime hasta, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT n.numnom AS Numero, n.fecini AS FechaInicial, n.fecfin AS FechaFinal, d.codemp AS CodigoEmpleado,
                   ISNULL(RTRIM(e.nomemp), '') AS Nombre, d.monnom AS Neto
            FROM dbo.nomdbfnomina n
            INNER JOIN dbo.nomdbfdetnomina d ON d.numnom = n.numnom
            LEFT JOIN dbo.nomdbfempleados e ON e.CodEmp = d.codemp
            WHERE n.nulo = 0 AND n.fecini >= @Desde AND n.fecini < DATEADD(day, 1, @Hasta)
              AND (@Codigo IS NULL OR d.codemp = @Codigo)
            ORDER BY e.nomemp, d.codemp, n.numnom;

            SELECT x.numnom AS Numero, x.codemp AS CodigoEmpleado, x.codtip AS CodigoTipo, ISNULL(RTRIM(t.destip), '') AS Descripcion,
                   ISNULL(t.funtip, 0) AS Funcion, x.valor AS Valor
            FROM dbo.nomdbfnomina n
            INNER JOIN dbo.nomdbfdetnomina2 x ON x.numnom = n.numnom
            LEFT JOIN dbo.nomdbftipodebcre t ON t.codtip = x.codtip
            WHERE n.nulo = 0 AND n.fecini >= @Desde AND n.fecini < DATEADD(day, 1, @Hasta)
              AND (@Codigo IS NULL OR x.codemp = @Codigo);
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql,
            new { Codigo = codigoEmpleado, Desde = desde.Date, Hasta = hasta.Date }, cancellationToken: cancellationToken));
        var filas = (await grid.ReadAsync<HistorialFila>()).ToList();
        var desglose = (await grid.ReadAsync<HistorialDesgloseFila>()).ToLookup(fila => (fila.Numero, fila.CodigoEmpleado));
        return filas.Select(fila => new NominaHistorialEmpleado(fila.Numero, fila.FechaInicial, fila.FechaFinal, fila.CodigoEmpleado,
            fila.Nombre, fila.Neto,
            desglose[(fila.Numero, fila.CodigoEmpleado)]
                .OrderBy(linea => linea.CodigoTipo)
                .Select(linea => new NominaDesglose(linea.CodigoTipo, linea.Descripcion, linea.Funcion, linea.Valor))
                .ToList())).ToList();
    }

    private static Error Ocupado { get; } = Error.Conflict("Nomina.Ocupado", "Otro usuario está procesando nóminas; intente de nuevo.");

    private static Task<EstadoNomina?> EstadoAsync(System.Data.Common.DbConnection connection, int numero, CancellationToken cancellationToken) =>
        connection.QuerySingleOrDefaultAsync<EstadoNomina?>(new CommandDefinition(
            "SELECT estnom AS Estado, nulo AS Nulo, ISNULL(RTRIM(codtra), '') AS Transaccion FROM dbo.nomdbfnomina WHERE numnom = @Numero;",
            new { Numero = numero }, cancellationToken: cancellationToken));

    private sealed record EstadoNomina(int Estado, int Nulo, string Transaccion);

    private sealed record LineaNomina(int CodigoEmpleado, string Nombre, string Cedula, string Cargo, string Departamento, string CuentaBanco, decimal Neto);

    private sealed record DesgloseFila(int CodigoEmpleado, int CodigoTipo, string Descripcion, int Funcion, decimal Valor);

    private sealed record HistorialFila(int Numero, DateTime FechaInicial, DateTime FechaFinal, int CodigoEmpleado, string Nombre, decimal Neto);

    private sealed record HistorialDesgloseFila(int Numero, int CodigoEmpleado, int CodigoTipo, string Descripcion, int Funcion, decimal Valor);
}
