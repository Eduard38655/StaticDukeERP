using System.Data;
using System.Data.Common;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Nomina;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Nomina;

/// <summary>
/// Catálogos de nómina. No existen procedimientos pa_nom_* para estas tablas: escritura Dapper directa
/// en transacción con SqlApplicationLock (patrón TipoAnulacionQueries). Código = MAX + 1 como el legacy.
/// </summary>
public sealed class NominaCatalogosQueries(ISqlConnectionFactory connectionFactory) : INominaCatalogos
{
    private sealed record TablaCatalogo(string Tabla, string Codigo, string Descripcion, string Nulo, int Longitud);

    private static TablaCatalogo Tabla(CatalogoNominaTipo tipo) => tipo switch
    {
        CatalogoNominaTipo.Departamentos => new("dbo.nomdbfdepartamentos", "Coddep", "desdep", "nulo", 50),
        CatalogoNominaTipo.TiposPrestamo => new("dbo.NomdbfTiposPrestamos", "Codtip", "Destip", "Nulo", 50),
        CatalogoNominaTipo.TiposNomina => new("dbo.nomdbftipos", "CodTip", "destip", "nulo", 50),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo)),
    };

    private const string SelectTipo = """
        SELECT codtip AS Codigo, RTRIM(destip) AS Descripcion, funtip AS Funcion, poremp AS PorcentajeEmpleado,
               porcia AS PorcentajeCompania, toptip AS Tope, RTRIM(codcue) AS CuentaContable,
               RTRIM(nomrep) AS Representante, RTRIM(telrep) AS TelefonoRepresentante, RTRIM(celrep) AS CelularRepresentante,
               CAST(ISNULL(CotizableIsr, ISNULL(Cotizable_isr, 0)) AS int) AS CotizableIsr, ISNULL(AplDed, 0) AS AplicaDeduccion, nulo AS Nulo
        FROM dbo.nomdbftipodebcre
        """;

    public async Task<IReadOnlyList<CatalogoNomina>> ListarCatalogoAsync(CatalogoNominaTipo tipo, CancellationToken cancellationToken = default)
    {
        var tabla = Tabla(tipo);
        var sql = $"SELECT {tabla.Codigo} AS Codigo, RTRIM({tabla.Descripcion}) AS Descripcion, {tabla.Nulo} AS Nulo FROM {tabla.Tabla} ORDER BY {tabla.Codigo};";
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<CatalogoNomina>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
    }

    public Task<Result<CatalogoNomina>> CrearCatalogoAsync(CatalogoNominaTipo tipo, CatalogoNominaCommand command, CancellationToken cancellationToken = default) =>
        GuardarCatalogoAsync(tipo, null, command, cancellationToken);

    public Task<Result<CatalogoNomina>> ActualizarCatalogoAsync(CatalogoNominaTipo tipo, int codigo, CatalogoNominaCommand command, CancellationToken cancellationToken = default) =>
        GuardarCatalogoAsync(tipo, codigo, command, cancellationToken);

    private async Task<Result<CatalogoNomina>> GuardarCatalogoAsync(CatalogoNominaTipo tipo, int? codigo, CatalogoNominaCommand command, CancellationToken cancellationToken)
    {
        var tabla = Tabla(tipo);
        var error = NominaValidaciones.Catalogo(command, tabla.Longitud);
        if (error is not null) return Result<CatalogoNomina>.Failure(error);
        var descripcion = command.Descripcion.Trim().ToUpperInvariant();

        return await EnTransaccionAsync($"DukeERP:{tabla.Tabla}:write", async (connection, transaction) =>
        {
            var duplicado = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                $"SELECT COUNT(1) FROM {tabla.Tabla} WHERE UPPER(LTRIM(RTRIM({tabla.Descripcion}))) = @Descripcion AND (@Codigo IS NULL OR {tabla.Codigo} <> @Codigo);",
                new { Descripcion = descripcion, Codigo = codigo }, transaction, cancellationToken: cancellationToken));
            if (duplicado > 0) return Result<CatalogoNomina>.Failure(NominaErrors.Duplicado);

            int numero;
            if (codigo is null)
            {
                numero = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                    $"""
                    DECLARE @Nuevo int = (SELECT ISNULL(MAX({tabla.Codigo}), 0) + 1 FROM {tabla.Tabla});
                    INSERT INTO {tabla.Tabla} ({tabla.Codigo}, {tabla.Descripcion}, {tabla.Nulo}) VALUES (@Nuevo, @Descripcion, @Nulo);
                    SELECT @Nuevo;
                    """,
                    new { Descripcion = descripcion, command.Nulo }, transaction, cancellationToken: cancellationToken));
            }
            else
            {
                var filas = await connection.ExecuteAsync(new CommandDefinition(
                    $"UPDATE {tabla.Tabla} SET {tabla.Descripcion} = @Descripcion, {tabla.Nulo} = @Nulo WHERE {tabla.Codigo} = @Codigo;",
                    new { Descripcion = descripcion, command.Nulo, Codigo = codigo }, transaction, cancellationToken: cancellationToken));
                if (filas == 0) return Result<CatalogoNomina>.Failure(NominaErrors.RegistroNoEncontrado("el código", codigo.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                numero = codigo.Value;
            }

            return Result<CatalogoNomina>.Success(new CatalogoNomina(numero, descripcion, command.Nulo));
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<HorarioNomina>> ListarHorariosAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CodHor AS Codigo, RTRIM(DesHor) AS Descripcion, RTRIM(entman) AS EntradaManana, RTRIM(salman) AS SalidaManana,
                   RTRIM(enttar) AS EntradaTarde, RTRIM(saltar) AS SalidaTarde, nulo AS Nulo
            FROM dbo.nomdbfhorarios ORDER BY CodHor;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<HorarioNomina>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
    }

    public Task<Result<HorarioNomina>> CrearHorarioAsync(HorarioNominaCommand command, CancellationToken cancellationToken = default) =>
        GuardarHorarioAsync(null, command, cancellationToken);

    public Task<Result<HorarioNomina>> ActualizarHorarioAsync(int codigo, HorarioNominaCommand command, CancellationToken cancellationToken = default) =>
        GuardarHorarioAsync(codigo, command, cancellationToken);

    private async Task<Result<HorarioNomina>> GuardarHorarioAsync(int? codigo, HorarioNominaCommand command, CancellationToken cancellationToken)
    {
        var error = NominaValidaciones.Horario(command);
        if (error is not null) return Result<HorarioNomina>.Failure(error);
        var datos = new
        {
            Codigo = codigo,
            Descripcion = command.Descripcion.Trim().ToUpperInvariant(),
            EntradaManana = (command.EntradaManana ?? string.Empty).Trim(),
            SalidaManana = (command.SalidaManana ?? string.Empty).Trim(),
            EntradaTarde = (command.EntradaTarde ?? string.Empty).Trim(),
            SalidaTarde = (command.SalidaTarde ?? string.Empty).Trim(),
            command.Nulo,
        };

        return await EnTransaccionAsync("DukeERP:nomdbfhorarios:write", async (connection, transaction) =>
        {
            int numero;
            if (codigo is null)
            {
                numero = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                    DECLARE @Nuevo int = (SELECT ISNULL(MAX(CodHor), 0) + 1 FROM dbo.nomdbfhorarios);
                    INSERT INTO dbo.nomdbfhorarios (CodHor, DesHor, entman, enttar, salman, saltar, nulo)
                    VALUES (@Nuevo, @Descripcion, @EntradaManana, @EntradaTarde, @SalidaManana, @SalidaTarde, @Nulo);
                    SELECT @Nuevo;
                    """, datos, transaction, cancellationToken: cancellationToken));
            }
            else
            {
                var filas = await connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE dbo.nomdbfhorarios SET DesHor = @Descripcion, entman = @EntradaManana, enttar = @EntradaTarde,
                        salman = @SalidaManana, saltar = @SalidaTarde, nulo = @Nulo
                    WHERE CodHor = @Codigo;
                    """, datos, transaction, cancellationToken: cancellationToken));
                if (filas == 0) return Result<HorarioNomina>.Failure(NominaErrors.RegistroNoEncontrado("el horario", codigo.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                numero = codigo.Value;
            }

            return Result<HorarioNomina>.Success(new HorarioNomina(numero, datos.Descripcion, datos.EntradaManana,
                datos.SalidaManana, datos.EntradaTarde, datos.SalidaTarde, datos.Nulo));
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<TipoIngresoDeduccion>> ListarTiposAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<TipoIngresoDeduccion>(new CommandDefinition(
            SelectTipo + " ORDER BY codtip;", cancellationToken: cancellationToken))).AsList();
    }

    public Task<Result<TipoIngresoDeduccion>> CrearTipoAsync(TipoIngresoDeduccionCommand command, CancellationToken cancellationToken = default) =>
        GuardarTipoAsync(null, command, cancellationToken);

    public Task<Result<TipoIngresoDeduccion>> ActualizarTipoAsync(int codigo, TipoIngresoDeduccionCommand command, CancellationToken cancellationToken = default) =>
        GuardarTipoAsync(codigo, command, cancellationToken);

    private async Task<Result<TipoIngresoDeduccion>> GuardarTipoAsync(int? codigo, TipoIngresoDeduccionCommand command, CancellationToken cancellationToken)
    {
        var error = NominaValidaciones.Tipo(command);
        if (error is not null) return Result<TipoIngresoDeduccion>.Failure(error);
        var datos = new
        {
            Codigo = codigo,
            Descripcion = command.Descripcion.Trim().ToUpperInvariant(),
            command.Funcion,
            command.PorcentajeEmpleado,
            command.PorcentajeCompania,
            command.Tope,
            Cuenta = (command.CuentaContable ?? string.Empty).Trim(),
            Representante = (command.Representante ?? string.Empty).Trim(),
            Telefono = (command.TelefonoRepresentante ?? string.Empty).Trim(),
            Celular = (command.CelularRepresentante ?? string.Empty).Trim(),
            command.CotizableIsr,
            command.AplicaDeduccion,
            command.Nulo,
        };

        return await EnTransaccionAsync("DukeERP:nomdbftipodebcre:write", async (connection, transaction) =>
        {
            var duplicado = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.nomdbftipodebcre WHERE UPPER(LTRIM(RTRIM(destip))) = @Descripcion AND (@Codigo IS NULL OR codtip <> @Codigo);",
                datos, transaction, cancellationToken: cancellationToken));
            if (duplicado > 0) return Result<TipoIngresoDeduccion>.Failure(NominaErrors.Duplicado);

            int numero;
            if (codigo is null)
            {
                numero = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                    DECLARE @Nuevo int = (SELECT ISNULL(MAX(codtip), 0) + 1 FROM dbo.nomdbftipodebcre);
                    INSERT INTO dbo.nomdbftipodebcre (codtip, destip, nomrep, telrep, celrep, poremp, porcia, toptip, codcue, nulo, funtip, Cotizable_isr, CotizableIsr, AplDed)
                    VALUES (@Nuevo, @Descripcion, @Representante, @Telefono, @Celular, @PorcentajeEmpleado, @PorcentajeCompania, @Tope, @Cuenta, @Nulo, @Funcion, @CotizableIsr, @CotizableIsr, @AplicaDeduccion);
                    SELECT @Nuevo;
                    """, datos, transaction, cancellationToken: cancellationToken));
            }
            else
            {
                var actual = await connection.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(
                    "SELECT funtip FROM dbo.nomdbftipodebcre WHERE codtip = @Codigo;", datos, transaction, cancellationToken: cancellationToken));
                if (actual is null) return Result<TipoIngresoDeduccion>.Failure(NominaErrors.RegistroNoEncontrado("el tipo", codigo.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                if (codigo <= NominaCalculator.TipoIsr && (actual != command.Funcion || command.Nulo != 0))
                {
                    return Result<TipoIngresoDeduccion>.Failure(NominaErrors.Validacion(
                        "Los tipos 1 a 5 (sueldo, préstamos, AFP, SFS, ISR) los usa el cálculo: no se puede cambiar su función ni anularlos."));
                }

                await connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE dbo.nomdbftipodebcre SET destip = @Descripcion, nomrep = @Representante, telrep = @Telefono, celrep = @Celular,
                        poremp = @PorcentajeEmpleado, porcia = @PorcentajeCompania, toptip = @Tope, codcue = @Cuenta, nulo = @Nulo,
                        funtip = @Funcion, Cotizable_isr = @CotizableIsr, CotizableIsr = @CotizableIsr, AplDed = @AplicaDeduccion
                    WHERE codtip = @Codigo;
                    """, datos, transaction, cancellationToken: cancellationToken));
                numero = codigo.Value;
            }

            return Result<TipoIngresoDeduccion>.Success(new TipoIngresoDeduccion(numero, datos.Descripcion, datos.Funcion,
                datos.PorcentajeEmpleado, datos.PorcentajeCompania, datos.Tope, datos.Cuenta, datos.Representante,
                datos.Telefono, datos.Celular, datos.CotizableIsr, datos.AplicaDeduccion, datos.Nulo));
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<IngresoDeduccionFijo>> ListarFijosAsync(int codigoEmpleado, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT f.codemp AS CodigoEmpleado, f.codtip AS CodigoTipo, RTRIM(t.destip) AS DescripcionTipo, t.funtip AS Funcion, f.valor AS Valor
            FROM dbo.nomdbfdebcrefijos f
            INNER JOIN dbo.nomdbftipodebcre t ON t.codtip = f.codtip
            WHERE f.codemp = @CodigoEmpleado
            ORDER BY f.codtip;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<IngresoDeduccionFijo>(new CommandDefinition(sql, new { CodigoEmpleado = codigoEmpleado }, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<Result<IReadOnlyList<IngresoDeduccionFijo>>> ReemplazarFijosAsync(int codigoEmpleado, IngresosDeduccionesFijosCommand command, CancellationToken cancellationToken = default)
    {
        var error = NominaValidaciones.Fijos(command);
        if (error is not null) return Result<IReadOnlyList<IngresoDeduccionFijo>>.Failure(error);
        var lineas = command.Lineas.Where(linea => linea.Valor > 0).ToList();
        var resultado = await EnTransaccionAsync("DukeERP:nomdbfdebcrefijos:write", async (connection, transaction) =>
        {
            var existe = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.nomdbfempleados WHERE CodEmp = @CodigoEmpleado;",
                new { CodigoEmpleado = codigoEmpleado }, transaction, cancellationToken: cancellationToken));
            if (existe == 0) return Result<bool>.Failure(NominaErrors.RegistroNoEncontrado("el empleado", codigoEmpleado.ToString(System.Globalization.CultureInfo.InvariantCulture)));

            var tipos = (await connection.QueryAsync<int>(new CommandDefinition(
                "SELECT codtip FROM dbo.nomdbftipodebcre WHERE nulo = 0;", transaction: transaction, cancellationToken: cancellationToken))).ToHashSet();
            var invalido = lineas.FirstOrDefault(linea => !tipos.Contains(linea.CodigoTipo) ||
                linea.CodigoTipo is NominaCalculator.TipoAfp or NominaCalculator.TipoSfs or NominaCalculator.TipoPrestamo);
            if (invalido is not null)
            {
                return Result<bool>.Failure(NominaErrors.Validacion(
                    $"El tipo {invalido.CodigoTipo} no existe, está anulado o se calcula automáticamente (AFP, SFS, préstamos)."));
            }

            await connection.ExecuteAsync(new CommandDefinition(
                "DELETE FROM dbo.nomdbfdebcrefijos WHERE codemp = @CodigoEmpleado;",
                new { CodigoEmpleado = codigoEmpleado }, transaction, cancellationToken: cancellationToken));
            foreach (var linea in lineas)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    "INSERT INTO dbo.nomdbfdebcrefijos (codemp, codtip, valor) VALUES (@CodigoEmpleado, @CodigoTipo, @Valor);",
                    new { CodigoEmpleado = codigoEmpleado, linea.CodigoTipo, Valor = NominaCalculator.Redondear(linea.Valor) },
                    transaction, cancellationToken: cancellationToken));
            }

            return Result<bool>.Success(true);
        }, cancellationToken);

        return resultado.IsFailure
            ? Result<IReadOnlyList<IngresoDeduccionFijo>>.Failure(resultado.Error)
            : Result<IReadOnlyList<IngresoDeduccionFijo>>.Success(await ListarFijosAsync(codigoEmpleado, cancellationToken));
    }

    public async Task<IReadOnlyList<TramoIsr>> ListarIsrAsync(CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT numreg AS Registro, monini AS Desde, monfin AS Hasta, tasdes AS Tasa FROM dbo.nomdbfisr ORDER BY monini;";
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<TramoIsr>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
    }

    public async Task<Result<IReadOnlyList<TramoIsr>>> ReemplazarIsrAsync(TablaIsrCommand command, CancellationToken cancellationToken = default)
    {
        var error = NominaValidaciones.Isr(command);
        if (error is not null) return Result<IReadOnlyList<TramoIsr>>.Failure(error);
        var tramos = command.Tramos.OrderBy(tramo => tramo.Desde)
            .Select((tramo, indice) => tramo with { Registro = indice + 1 })
            .ToList();
        var resultado = await EnTransaccionAsync("DukeERP:nomdbfisr:write", async (connection, transaction) =>
        {
            await connection.ExecuteAsync(new CommandDefinition("DELETE FROM dbo.nomdbfisr;", transaction: transaction, cancellationToken: cancellationToken));
            foreach (var tramo in tramos)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    "INSERT INTO dbo.nomdbfisr (numreg, monini, monfin, tasdes) VALUES (@Registro, @Desde, @Hasta, @Tasa);",
                    tramo, transaction, cancellationToken: cancellationToken));
            }

            return Result<bool>.Success(true);
        }, cancellationToken);
        return resultado.IsFailure
            ? Result<IReadOnlyList<TramoIsr>>.Failure(resultado.Error)
            : Result<IReadOnlyList<TramoIsr>>.Success(tramos);
    }

    private async Task<Result<T>> EnTransaccionAsync<T>(
        string recurso,
        Func<DbConnection, DbTransaction, Task<Result<T>>> operacion,
        CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, recurso, cancellationToken);
            var resultado = await operacion(connection, transaction);
            if (resultado.IsSuccess)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            else
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            return resultado;
        }
        catch (TimeoutException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return Result<T>.Failure(Error.Conflict("Nomina.Ocupado", "Otro usuario está guardando este catálogo; intente de nuevo."));
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
