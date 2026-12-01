using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.BancosProcesos;
using DukeERP.Application.Modules.CxpProcesos;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Modules.CxpProcesos;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.BancosProcesos;

/// <summary>
/// Movimientos bancarios (425), cheques (427) y conciliación (428) sobre pa_ban_registros y pa_ban_conciliacion.
/// La cancelación de movimientos no tiene procedimiento legacy: se hace en transacción con sp_getapplock.
/// </summary>
public sealed class BankProcesses(ISqlConnectionFactory connectionFactory, TimeProvider? timeProvider = null) : IBankProcesses
{
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;

    private DateTime Ahora => _time.GetLocalNow().DateTime;

    public Task<Result<DocumentoGuardado>> CreateMovementAsync(MovimientoBancarioInput input, int user, CancellationToken cancellationToken = default) =>
        SaveMovementAsync(0, input, user, cancellationToken);

    public Task<Result<DocumentoGuardado>> UpdateMovementAsync(int number, MovimientoBancarioInput input, int user, CancellationToken cancellationToken = default) =>
        number <= 0
            ? Task.FromResult(Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("El número de registro a modificar no es válido.")))
            : SaveMovementAsync(number, input, user, cancellationToken);

    private async Task<Result<DocumentoGuardado>> SaveMovementAsync(int number, MovimientoBancarioInput input, int user, CancellationToken cancellationToken)
    {
        if (user <= 0) return Result<DocumentoGuardado>.Failure(Error.Unauthorized("Bancos.Usuario", "No se pudo identificar al usuario."));
        var error = BancosProcesosRules.ValidarMovimiento(input, Ahora);
        if (error is not null) return Result<DocumentoGuardado>.Failure(error);
        var proceso = number == 0 ? "INSERTAR" : "MODIFICAR";

        return await CxpProcesses.Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var tipo = await connection.QuerySingleOrDefaultAsync<TipoRow>(new CommandDefinition(
                "SELECT funtip AS Funcion, RTRIM(ISNULL(tipent, '')) AS TipoEntrada, nulo AS Nulo FROM dbo.bandbftipos WHERE codtip = @Tipo;",
                new { input.Tipo }, cancellationToken: cancellationToken));
            if (tipo is null || tipo.Nulo != 0) return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("El tipo de movimiento no existe o está inactivo."));
            var cuenta = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
                "SELECT nulo FROM dbo.bandbfcuentas WHERE codcue = @Cuenta;", new { input.Cuenta }, cancellationToken: cancellationToken));
            if (cuenta is null or not 0) return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("La cuenta bancaria no existe o está inactiva."));

            decimal numeroCheque = 0;
            var numeroEntrada = string.Empty;
            if (proceso == "MODIFICAR")
            {
                var actual = await connection.QuerySingleOrDefaultAsync<MovimientoRow>(new CommandDefinition(
                    """
                    SELECT nulo AS Nulo, RTRIM(ISNULL(estreg, '')) AS Estado, CAST(ISNULL(numche, 0) AS decimal(18, 0)) AS Cheque, codtip AS Tipo,
                           RTRIM(ISNULL(codtra, '')) AS Entrada, dbo.fun_ban_verificar_es_conciliado(numreg) AS Conciliado,
                           dbo.fun_gen_obtener_estatus_periodo_contable(fecreg) AS Periodo
                      FROM dbo.bandbfregistros WHERE numreg = @Numero;
                    """, new { Numero = number }, cancellationToken: cancellationToken));
                var bloqueo = ValidarEditable(actual);
                if (bloqueo is not null) return Result<DocumentoGuardado>.Failure(bloqueo);
                if (actual!.Tipo != input.Tipo && (actual.Tipo == BancosProcesosRules.TipoCheque || input.Tipo == BancosProcesosRules.TipoCheque))
                    return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("No se puede cambiar un cheque a otro tipo de movimiento (ni viceversa)."));
                numeroCheque = actual.Cheque;
                numeroEntrada = actual.Entrada;
            }

            if (!string.IsNullOrWhiteSpace(input.NumeroSolicitud))
            {
                var solicitud = await connection.QuerySingleOrDefaultAsync<SolicitudRow>(new CommandDefinition(
                    "SELECT nulo AS Nulo, codcue AS Cuenta, CAST(ISNULL(numche, 0) AS decimal(18, 0)) AS Cheque, CAST(totsol AS decimal(18, 2)) AS Total FROM dbo.bandbfsolicitud WHERE numsol = @Numero;",
                    new { Numero = input.NumeroSolicitud.Trim() }, cancellationToken: cancellationToken));
                if (solicitud is null || solicitud.Nulo != 0) return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("La solicitud de cheque no existe o está cancelada."));
                if (proceso == "INSERTAR" && solicitud.Cheque > 0) return Result<DocumentoGuardado>.Failure(Error.Conflict("Bancos.SolicitudProcesada", "La solicitud ya tiene cheque emitido."));
                if (solicitud.Cuenta > 0 && solicitud.Cuenta != input.Cuenta) return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("La cuenta del cheque no coincide con la de la solicitud."));
                if (CxpProcesosRules.Redondear(solicitud.Total) != CxpProcesosRules.Redondear(input.Monto)) return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("El monto del cheque debe coincidir con el total de la solicitud."));
            }

            var detalle = BancosXml.Movimiento(input, proceso, tipo.Funcion, user, input.Asiento?.TipoEntrada ?? string.Empty);
            var contabilidad = CxpProcesosXml.Contabilidad(input.Asiento, user, proceso, numeroEntrada);
            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", CxpProcesses.Xml(detalle), DbType.Xml);
            parameters.Add("Contabilidad_xml", CxpProcesses.Xml(contabilidad), DbType.Xml);
            parameters.Add("Numreg", number, DbType.Int32, ParameterDirection.InputOutput);
            parameters.Add("Numche", numeroCheque, DbType.Decimal, ParameterDirection.InputOutput, precision: 18, scale: 0);
            parameters.Add("Numero_entrada", numeroEntrada, DbType.String, ParameterDirection.InputOutput, size: 10);
            var outcome = await LegacyProcedure.ExecuteAsync(connection, "dbo.pa_ban_registros", parameters, cancellationToken);
            if (!outcome.Success) return CxpProcesses.ToResult(outcome);

            var registro = number > 0 ? number : int.Parse(outcome.Retorno, System.Globalization.CultureInfo.InvariantCulture);
            var cheque = parameters.Get<decimal?>("Numche") ?? 0;
            string? advertencia = null;
            if (input.Tipo == BancosProcesosRules.TipoCheque)
            {
                var conceptos = input.ConceptosCheque.Count > 0 ? input.ConceptosCheque : [input.Nota1];
                advertencia = await CxpProcesses.GuardarConceptosChequeAsync(
                    connection, registro, string.Join("\n", conceptos), input.NumeroSolicitud, input.Fecha, cancellationToken);
            }

            return Result<DocumentoGuardado>.Success(new DocumentoGuardado(
                registro.ToString(System.Globalization.CultureInfo.InvariantCulture),
                string.IsNullOrWhiteSpace(LegacyProcedure.Text(outcome.LastRow, "Numero_entrada")) ? null : LegacyProcedure.Text(outcome.LastRow, "Numero_entrada"),
                registro,
                advertencia ?? (cheque > 0 ? $"Cheque No. {cheque:0}" : null)));
        });
    }

    public async Task<Result<DocumentoGuardado>> CancelMovementAsync(int number, CancelacionInput input, int user, CancellationToken cancellationToken = default)
    {
        var error = CxpProcesosRules.ValidarCancelacion(input, user);
        if (error is not null) return Result<DocumentoGuardado>.Failure(error);

        return await CxpProcesses.Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            await SqlApplicationLock.AcquireAsync(connection, transaction, $"DukeERP:ban:registro:{number}", cancellationToken);
            var actual = await connection.QuerySingleOrDefaultAsync<MovimientoRow>(new CommandDefinition(
                """
                SELECT nulo AS Nulo, RTRIM(ISNULL(estreg, '')) AS Estado, CAST(ISNULL(numche, 0) AS decimal(18, 0)) AS Cheque, codtip AS Tipo,
                       RTRIM(ISNULL(codtra, '')) AS Entrada, dbo.fun_ban_verificar_es_conciliado(numreg) AS Conciliado,
                       dbo.fun_gen_obtener_estatus_periodo_contable(fecreg) AS Periodo
                  FROM dbo.bandbfregistros WITH (UPDLOCK, ROWLOCK) WHERE numreg = @Numero;
                """, new { Numero = number }, transaction, cancellationToken: cancellationToken));
            var bloqueo = ValidarEditable(actual);
            if (bloqueo is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<DocumentoGuardado>.Failure(bloqueo);
            }

            // Regla inferida (registros con nulo = 1 en bandbfregistros y patrón de pa_cxc_*_cancelacion):
            // nulo = 1 con fecha/motivo/usuario, se anula su entrada contable y la solicitud vuelve a quedar disponible.
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.bandbfregistros SET nulo = 1, feccan = @Fecha, notcan = @Motivo, usucan = @Usuario WHERE numreg = @Numero;
                IF @Entrada <> ''
                    UPDATE dbo.condbfregistros SET nulo = 1, feccan = @Fecha, notcan = @Motivo, usucan = @Usuario WHERE numreg = @Entrada;
                UPDATE dbo.bandbfsolicitud SET numche = 0, numreg = 0 WHERE numreg = @Numero AND nulo = 0;
                """,
                new { Numero = number, Fecha = (input.Fecha ?? Ahora).Date, Motivo = CxpProcesosXml.Cut(input.Motivo, 140), Usuario = user, actual!.Entrada },
                transaction, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            return Result<DocumentoGuardado>.Success(new DocumentoGuardado(number.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        });
    }

    public async Task<Result<ConciliacionPreparada>> PrepareReconciliationAsync(int account, DateTime date, CancellationToken cancellationToken = default)
    {
        if (account <= 0) return Result<ConciliacionPreparada>.Failure(CxpProcesosRules.Invalido("Seleccione la cuenta bancaria."));
        if (date == default) return Result<ConciliacionPreparada>.Failure(CxpProcesosRules.Invalido("Indique la fecha de corte."));
        return await CxpProcesses.Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            return await PrepareAsync(connection, account, date, cancellationToken);
        });
    }

    private static async Task<Result<ConciliacionPreparada>> PrepareAsync(System.Data.Common.DbConnection connection, int account, DateTime date, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT c.codcue AS Cuenta, RTRIM(c.numcue) AS NumeroCuenta, RTRIM(ISNULL(b.desban, '')) AS Banco, c.nulo AS Nulo,
                   CASE WHEN c.fecini IS NULL OR c.fecini <= '19000101' THEN NULL ELSE c.fecini END AS FechaAnterior,
                   CAST(ISNULL(c.balini, 0) AS decimal(18, 2)) AS BalanceAnterior
              FROM dbo.bandbfcuentas AS c LEFT JOIN dbo.bandbfbancos AS b ON b.codban = c.codban
             WHERE c.codcue = @Cuenta;

            SELECT r.numreg AS Registro, r.fecreg AS Fecha, CAST(ISNULL(r.numche, 0) AS decimal(18, 0)) AS NumeroCheque, r.codtip AS Tipo,
                   RTRIM(ISNULL(t.abrtip, '')) AS Abreviatura, RTRIM(ISNULL(r.desreg, '')) AS Descripcion,
                   CAST(r.totdeb AS decimal(18, 2)) AS Debito, CAST(r.totcre AS decimal(18, 2)) AS Credito, RTRIM(ISNULL(r.estreg, 'T')) AS Estado
              FROM dbo.bandbfregistros AS r
              LEFT JOIN dbo.bandbftipos AS t ON t.codtip = r.codtip
             WHERE r.codcue = @Cuenta AND r.nulo = 0 AND ISNULL(r.estreg, 'T') <> 'C' AND r.fecreg < DATEADD(day, 1, @Fecha)
             ORDER BY r.fecreg, r.numreg;
            """;
        using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { Cuenta = account, Fecha = date.Date }, cancellationToken: cancellationToken));
        var cuenta = (await grid.ReadAsync<CuentaRow>()).FirstOrDefault();
        var movimientos = (await grid.ReadAsync<ConciliacionMovimiento>()).AsList();
        if (cuenta is null || cuenta.Nulo != 0) return Result<ConciliacionPreparada>.Failure(Error.NotFound("Bancos.CuentaNoExiste", "La cuenta bancaria no existe o está inactiva."));
        var balanceLibro = CxpProcesosRules.Redondear(cuenta.BalanceAnterior + movimientos.Sum(m => m.Debito - m.Credito));
        return Result<ConciliacionPreparada>.Success(new ConciliacionPreparada(
            cuenta.Cuenta, cuenta.NumeroCuenta, cuenta.Banco, cuenta.FechaAnterior, cuenta.BalanceAnterior, balanceLibro, movimientos));
    }

    public async Task<Result<DocumentoGuardado>> CreateReconciliationAsync(ConciliacionInput input, int user, CancellationToken cancellationToken = default)
    {
        if (user <= 0) return Result<DocumentoGuardado>.Failure(Error.Unauthorized("Bancos.Usuario", "No se pudo identificar al usuario."));
        if (input.Cuenta <= 0 || input.Fecha == default) return Result<DocumentoGuardado>.Failure(CxpProcesosRules.Invalido("Seleccione la cuenta y la fecha de la conciliación."));

        return await CxpProcesses.Guard(async () =>
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var lockResource = $"DukeERP:ban:conciliacion:{input.Cuenta}";
            await SqlApplicationLock.AcquireSessionAsync(connection, lockResource, cancellationToken);
            try
            {
                var preparada = await PrepareAsync(connection, input.Cuenta, input.Fecha, cancellationToken);
                if (!preparada.IsSuccess) return Result<DocumentoGuardado>.Failure(preparada.Error);
                var error = BancosProcesosRules.ValidarConciliacion(input, preparada.Value!);
                if (error is not null) return Result<DocumentoGuardado>.Failure(error);

                var marcados = input.Lineas.Where(l => l.Conciliado).Select(l => l.Registro).ToHashSet();
                var conciliados = preparada.Value!.Movimientos.Where(m => marcados.Contains(m.Registro));
                var transito = CxpProcesosRules.Redondear(preparada.Value.Movimientos.Where(m => !marcados.Contains(m.Registro)).Sum(m => m.Debito - m.Credito));
                var balance = BancosProcesosRules.BalanceConciliado(preparada.Value.BalanceAnterior, conciliados);
                var xml = BancosXml.Conciliacion(input, preparada.Value, balance, transito, user, Ahora);
                var parameters = new DynamicParameters();
                parameters.Add("cDetalle_xml", CxpProcesses.Xml(xml), DbType.Xml);
                var outcome = await LegacyProcedure.ExecuteAsync(connection, "dbo.pa_ban_conciliacion", parameters, cancellationToken);
                return CxpProcesses.ToResult(outcome);
            }
            finally
            {
                await SqlApplicationLock.ReleaseSessionAsync(connection, lockResource, CancellationToken.None);
            }
        });
    }

    private static Error? ValidarEditable(MovimientoRow? actual)
    {
        if (actual is null) return Error.NotFound("Bancos.MovimientoNoExiste", "El movimiento bancario no existe.");
        if (actual.Nulo != 0) return Error.Conflict("Bancos.MovimientoCancelado", "El movimiento bancario está cancelado.");
        if (actual.Conciliado || actual.Estado == "C") return Error.Conflict("Bancos.MovimientoConciliado", "El movimiento está conciliado; no puede modificarse ni cancelarse.");
        if (actual.Periodo == 1) return Error.Conflict("Bancos.PeriodoCerrado", "El periodo contable está cerrado.");
        return null;
    }

    private sealed class TipoRow
    {
        public int Funcion { get; init; }
        public string TipoEntrada { get; init; } = string.Empty;
        public int Nulo { get; init; }
    }

    private sealed class MovimientoRow
    {
        public int Nulo { get; init; }
        public string Estado { get; init; } = string.Empty;
        public decimal Cheque { get; init; }
        public int Tipo { get; init; }
        public string Entrada { get; init; } = string.Empty;
        public bool Conciliado { get; init; }
        public short Periodo { get; init; }
    }

    private sealed class SolicitudRow
    {
        public int Nulo { get; init; }
        public int Cuenta { get; init; }
        public decimal Cheque { get; init; }
        public decimal Total { get; init; }
    }

    private sealed class CuentaRow
    {
        public int Cuenta { get; init; }
        public string NumeroCuenta { get; init; } = string.Empty;
        public string Banco { get; init; } = string.Empty;
        public int Nulo { get; init; }
        public DateTime? FechaAnterior { get; init; }
        public decimal BalanceAnterior { get; init; }
    }
}
