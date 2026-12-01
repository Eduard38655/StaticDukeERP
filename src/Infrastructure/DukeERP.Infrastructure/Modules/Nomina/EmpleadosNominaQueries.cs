using System.Data;
using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Nomina;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Nomina;

/// <summary>
/// 500 Empleados: no existe SP de alta/modificación (pa_nom_empleados_* cubre vacaciones, permisos,
/// cambio de sueldo contra una tabla inexistente). Escritura directa con bloqueo; no toca cuopre/balemp
/// (los mantiene pa_nom_prestamos_empleados) ni datos de autenticación/almacén.
/// </summary>
public sealed class EmpleadosNominaQueries(ISqlConnectionFactory connectionFactory) : IEmpleadosNomina
{
    private const string Recurso = "DukeERP:nomdbfempleados:write";

    public async Task<IReadOnlyList<EmpleadoNominaResumen>> ListarResumenAsync(string? search, bool incluirInactivos, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT TOP (500) CodEmp AS Codigo, RTRIM(nomemp) AS Nombre, RTRIM(cedemp) AS Cedula, RTRIM(caremp) AS Cargo,
                   tipnom AS TipoNomina, tippag AS TipoPago, nulo AS Nulo
            FROM dbo.nomdbfempleados
            WHERE (@IncluirInactivos = 1 OR nulo = 0)
              AND (@Search IS NULL OR nomemp LIKE N'%' + @Search + N'%' OR cedemp LIKE N'%' + @Search + N'%'
                   OR CAST(CodEmp AS varchar(20)) = @Search)
            ORDER BY nomemp, CodEmp;
            """;
        var filtro = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<EmpleadoNominaResumen>(new CommandDefinition(sql,
            new { Search = filtro, IncluirInactivos = incluirInactivos ? 1 : 0 }, cancellationToken: cancellationToken))).AsList();
    }

    public Task<Result<int>> CrearAsync(EmpleadoNominaCommand command, CancellationToken cancellationToken = default) =>
        GuardarAsync(null, command, cancellationToken);

    public Task<Result<int>> ActualizarAsync(int codigo, EmpleadoNominaCommand command, CancellationToken cancellationToken = default) =>
        GuardarAsync(codigo, command, cancellationToken);

    private async Task<Result<int>> GuardarAsync(int? codigo, EmpleadoNominaCommand command, CancellationToken cancellationToken)
    {
        var error = NominaValidaciones.Empleado(command);
        if (error is not null) return Result<int>.Failure(error);

        var datos = new DynamicParameters();
        datos.Add("Codigo", codigo);
        datos.Add("Nombre", command.Nombre.Trim().ToUpperInvariant());
        datos.Add("Direccion", (command.Direccion ?? string.Empty).Trim());
        datos.Add("Telefono", (command.Telefono ?? string.Empty).Trim());
        datos.Add("Celular", (command.Celular ?? string.Empty).Trim());
        datos.Add("Cedula", (command.Cedula ?? string.Empty).Trim());
        datos.Add("Correo", (command.Correo ?? string.Empty).Trim());
        datos.Add("Departamento", command.CodigoDepartamento);
        datos.Add("Horario", command.CodigoHorario);
        datos.Add("Cargo", (command.Cargo ?? string.Empty).Trim().ToUpperInvariant());
        datos.Add("Sueldo", NominaCalculator.Redondear(command.Sueldo));
        datos.Add("Vendedor", command.Vendedor);
        datos.Add("Mecanico", command.Mecanico);
        datos.Add("TipoNomina", command.TipoNomina);
        datos.Add("TipoPago", command.TipoPago);
        datos.Add("Referencia", (command.Referencia ?? string.Empty).Trim());
        datos.Add("CuentaBanco", (command.CuentaBanco ?? string.Empty).Trim());
        datos.Add("FechaIngreso", command.FechaIngreso.Date, DbType.DateTime);
        // El legacy usa 1900-01-01 como fecha de nacimiento vacía (nomrepempleados003: iif(fecnac=date(1900,01,01),{},fecnac)).
        datos.Add("FechaNacimiento", (command.FechaNacimiento ?? new DateTime(1900, 1, 1)).Date, DbType.DateTime);
        datos.Add("FechaSalida", command.FechaSalida?.Date, DbType.DateTime);
        datos.Add("MotivoSalida", (command.MotivoSalida ?? string.Empty).Trim());
        datos.Add("SinAfp", command.SinAfp);
        datos.Add("SinArs", command.SinArs);
        datos.Add("SinIsr", command.SinIsr);
        datos.Add("ExcluirNomina", command.ExcluirNomina);
        datos.Add("Nulo", command.Nulo);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, Recurso, cancellationToken);
            var referencias = await connection.QuerySingleAsync<(int Departamento, int Horario, int Tipo, int Cedula, int Existe)>(new CommandDefinition("""
                SELECT
                    (SELECT COUNT(1) FROM dbo.nomdbfdepartamentos WHERE Coddep = @Departamento),
                    (SELECT COUNT(1) FROM dbo.nomdbfhorarios WHERE CodHor = @Horario),
                    (SELECT COUNT(1) FROM dbo.nomdbftipos WHERE CodTip = @TipoNomina),
                    -- Solo cédulas reales (con dígitos 1-9) y solo si cambian: el legacy usa marcadores de ceros repetidos.
                    (SELECT COUNT(1) FROM dbo.nomdbfempleados WHERE @Cedula LIKE '%[1-9]%' AND LTRIM(RTRIM(cedemp)) = @Cedula
                        AND (@Codigo IS NULL OR CodEmp <> @Codigo)
                        AND NOT EXISTS (SELECT 1 FROM dbo.nomdbfempleados x WHERE x.CodEmp = @Codigo AND LTRIM(RTRIM(x.cedemp)) = @Cedula)),
                    (SELECT COUNT(1) FROM dbo.nomdbfempleados WHERE CodEmp = @Codigo);
                """, datos, transaction, cancellationToken: cancellationToken));

            Error? problema = referencias switch
            {
                { Departamento: 0 } => NominaErrors.Validacion("El departamento de nómina no existe."),
                { Horario: 0 } => NominaErrors.Validacion("El horario no existe."),
                { Tipo: 0 } => NominaErrors.Validacion("El tipo de nómina no existe."),
                { Cedula: > 0 } => Error.Conflict("Nomina.CedulaDuplicada", "Ya existe otro empleado con esa cédula."),
                { Existe: 0 } when codigo is not null => NominaErrors.RegistroNoEncontrado("el empleado", codigo.Value.ToString(CultureInfo.InvariantCulture)),
                _ => null,
            };
            if (problema is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<int>.Failure(problema);
            }

            int numero;
            if (codigo is null)
            {
                numero = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                    DECLARE @Nuevo int = (SELECT ISNULL(MAX(CodEmp), 0) + 1 FROM dbo.nomdbfempleados);
                    INSERT INTO dbo.nomdbfempleados
                        (CodEmp, nomemp, diremp, telemp, cedemp, celemp, coddep, codhor, claemp, caremp, sueemp, venemp, tipnom, tippag,
                         refemp, cueban, cuopre, fecing, fecnac, sinafp, sinars, sinisr, nulo, balemp, empmec, VacEmp, codalm, disemp,
                         pantalla, no_nomina, motsal, EmaEmp, fecsal, Carnet, tipemp, codnac, codcar)
                    VALUES
                        (@Nuevo, @Nombre, @Direccion, @Telefono, @Cedula, @Celular, @Departamento, @Horario, '', @Cargo, @Sueldo, @Vendedor, @TipoNomina, @TipoPago,
                         @Referencia, @CuentaBanco, 0, @FechaIngreso, @FechaNacimiento, @SinAfp, @SinArs, @SinIsr, @Nulo, 0, @Mecanico, 0, NULL, '',
                         0, @ExcluirNomina, @MotivoSalida, @Correo, @FechaSalida, '', 0, '', '');
                    SELECT @Nuevo;
                    """, datos, transaction, cancellationToken: cancellationToken));
            }
            else
            {
                await connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE dbo.nomdbfempleados SET
                        nomemp = @Nombre, diremp = @Direccion, telemp = @Telefono, cedemp = @Cedula, celemp = @Celular,
                        coddep = @Departamento, codhor = @Horario, caremp = @Cargo, sueemp = @Sueldo, venemp = @Vendedor,
                        tipnom = @TipoNomina, tippag = @TipoPago, refemp = @Referencia, cueban = @CuentaBanco,
                        fecing = @FechaIngreso, fecnac = @FechaNacimiento, sinafp = @SinAfp, sinars = @SinArs, sinisr = @SinIsr,
                        nulo = @Nulo, empmec = @Mecanico, no_nomina = @ExcluirNomina, motsal = @MotivoSalida, EmaEmp = @Correo,
                        fecsal = @FechaSalida
                    WHERE CodEmp = @Codigo;
                    """, datos, transaction, cancellationToken: cancellationToken));
                numero = codigo.Value;
            }

            await transaction.CommitAsync(cancellationToken);
            return Result<int>.Success(numero);
        }
        catch (TimeoutException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return Result<int>.Failure(Error.Conflict("Nomina.Ocupado", "Otro usuario está guardando empleados; intente de nuevo."));
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<IReadOnlyList<EmpleadoReporte>> ReporteAsync(int? nulo, int? departamento, int? tipoNomina, int? mesNacimiento, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT e.CodEmp AS Codigo, RTRIM(e.nomemp) AS Nombre, RTRIM(e.cedemp) AS Cedula, RTRIM(e.diremp) AS Direccion,
                   RTRIM(e.telemp) AS Telefono, RTRIM(e.celemp) AS Celular, ISNULL(RTRIM(d.desdep), '') AS Departamento,
                   RTRIM(e.caremp) AS Cargo, ISNULL(RTRIM(t.destip), '') AS TipoNomina, e.sueemp AS Sueldo, e.cuopre AS CuotaPrestamo,
                   e.balemp AS Balance, RTRIM(e.cueban) AS CuentaBanco,
                   CASE WHEN e.fecnac <= '19000101' THEN NULL ELSE e.fecnac END AS FechaNacimiento,
                   CASE WHEN e.fecing <= '19000101' THEN NULL ELSE e.fecing END AS FechaIngreso, e.nulo AS Nulo
            FROM dbo.nomdbfempleados e
            LEFT JOIN dbo.nomdbfdepartamentos d ON d.Coddep = e.coddep
            LEFT JOIN dbo.nomdbftipos t ON t.CodTip = e.tipnom
            WHERE (@Nulo IS NULL OR e.nulo = @Nulo)
              AND (@Departamento IS NULL OR e.coddep = @Departamento)
              AND (@TipoNomina IS NULL OR e.tipnom = @TipoNomina)
              AND (@Mes IS NULL OR (MONTH(e.fecnac) = @Mes AND e.fecnac > '19000101'))
            ORDER BY CASE WHEN @Mes IS NULL THEN 0 ELSE DAY(e.fecnac) END, e.CodEmp;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<EmpleadoReporte>(new CommandDefinition(sql,
            new { Nulo = nulo, Departamento = departamento, TipoNomina = tipoNomina, Mes = mesNacimiento },
            cancellationToken: cancellationToken))).AsList();
    }
}
