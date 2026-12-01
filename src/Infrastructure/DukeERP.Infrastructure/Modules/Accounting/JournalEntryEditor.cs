using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Accounting;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Accounting;

/// <summary>
/// 626 Modificar/Anular entrada de diario.
/// Modificar llama a pa_con_registros con 'MODIFICAR' tal cual (decisión del usuario). Defecto heredado documentado:
/// el SP borra y reinserta el detalle, restablece nulo/cancelación y toma Codtip/Estreg/Notpag del XML; por eso el
/// XML reenvía los valores guardados y la guarda de Application rechaza documentos anulados.
/// Anular no tiene SP: se actualizan nulo/feccan/notcan/usucan como hacen los registros anulados existentes.
/// </summary>
public sealed class JournalEntryEditor(ISqlConnectionFactory connectionFactory) : IJournalEntryEditor
{
    internal const string LockResource = "DukeERP:condbfregistros:write";

    private const string StateSql = """
        SELECT RTRIM(r.numreg) AS Numero, r.fecreg AS Fecha, RTRIM(r.codtip) AS Tipo, r.nulo AS Nulo, r.estreg AS Estreg,
            ISNULL(r.notpag, '') AS Notpag,
            COUNT(*) OVER () AS IdentityCount,
            (SELECT CASE WHEN COUNT(*) = 1 THEN MAX(t.ver) END FROM dbo.condbftipos t WHERE t.codtip = r.codtip) AS TipoPermiteModificar,
            dbo.fun_gen_obtener_estatus_periodo_contable(CAST(r.fecreg AS date)) AS PeriodoOriginal,
            dbo.fun_gen_obtener_estatus_periodo_contable(@FechaDestino) AS PeriodoDestino
        FROM dbo.condbfregistros r
        WHERE r.numreg = @Numero;
        """;

    public async Task<Result<string>> UpdateAsync(UpdateJournalEntryCommand command, Func<JournalEntryEditState, Result> guard,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(guard);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        // pa_con_registros maneja su propia transacción: el bloqueo se toma a nivel de sesión.
        await SqlApplicationLock.AcquireSessionAsync(connection, LockResource, cancellationToken);
        try
        {
            var state = await ReadStateAsync(connection, null, command.Numero, command.Fecha.Date, cancellationToken);
            var allowed = guard(state);
            if (allowed.IsFailure) return Result<string>.Failure(allowed.Error);

            var xml = BuildXml(command, state);
            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", xml.ToString(SaveOptions.DisableFormatting), DbType.Xml);
            parameters.Add("cproceso", "MODIFICAR", DbType.AnsiString, size: 15);
            parameters.Add("Numero_entrada", state.Numero, DbType.AnsiString, ParameterDirection.InputOutput, size: 10);
            parameters.Add("Fecha", command.Fecha.Date, DbType.DateTime);
            parameters.Add("Referencia", command.Referencia?.Trim() ?? "", DbType.AnsiString, size: 20);
            parameters.Add("Tipo_entrada", state.Tipo, DbType.AnsiString, size: 2);
            parameters.Add("Concepto", command.Concepto.Trim(), DbType.AnsiString, size: 100);
            parameters.Add("numero_ncf", command.NumeroNcf?.Trim() ?? "", DbType.AnsiString, size: 19);
            parameters.Add("Concepto2", command.Concepto2?.Trim() ?? "", DbType.AnsiString, size: 100);
            parameters.Add("Concepto3", command.Concepto3?.Trim() ?? "", DbType.AnsiString, size: 100);

            var rows = (await connection.QueryAsync(new CommandDefinition("dbo.pa_con_registros", parameters,
                commandType: CommandType.StoredProcedure, commandTimeout: 60, cancellationToken: cancellationToken)))
                .Cast<IDictionary<string, object>>().ToArray();
            var outcome = LegacyResult(rows, state.Numero);
            if (outcome.IsFailure) return Result<string>.Failure(outcome.Error);

            // Postcondición: el SP no compara totales con líneas; se verifica lo guardado.
            const string checkSql = """
                SELECT COUNT(*) FROM dbo.condbfregistros r
                WHERE r.numreg = @Numero AND r.nulo = 0 AND r.totdeb = @Total AND r.totcre = @Total
                  AND (SELECT COUNT(*) FROM dbo.condbfdetregistros d WHERE d.numreg = r.numreg) = @Lineas;
                """;
            var total = command.Lineas.Sum(line => line.Debito);
            var ok = await connection.ExecuteScalarAsync<int>(new CommandDefinition(checkSql,
                new { Numero = state.Numero, Total = total, Lineas = command.Lineas.Count }, cancellationToken: cancellationToken));
            return ok == 1
                ? Result<string>.Success(state.Numero)
                : Result<string>.Failure(Error.Failure("Accounting.JournalEntryVerifyFailed",
                    "El procedimiento respondió, pero el asiento guardado no coincide con lo enviado. Revíselo antes de reintentar."));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, LockResource, CancellationToken.None);
        }
    }

    public async Task<Result> CancelAsync(CancelJournalEntryCommand command, Func<JournalEntryEditState, Result> guard,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(guard);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await SqlApplicationLock.AcquireAsync(connection, transaction, LockResource, cancellationToken);
        var state = await ReadStateAsync(connection, transaction, command.Numero, null, cancellationToken);
        var allowed = guard(state);
        if (allowed.IsFailure)
        {
            await transaction.RollbackAsync(cancellationToken);
            return allowed;
        }

        const string sql = """
            UPDATE dbo.condbfregistros
            SET nulo = 1, feccan = CAST(GETDATE() AS date), notcan = @Motivo, usucan = @Usuario
            WHERE numreg = @Numero AND nulo = 0;
            """;
        var affected = await connection.ExecuteAsync(new CommandDefinition(sql,
            new { command.Numero, command.Motivo, Usuario = command.CodigoUsuario }, transaction, cancellationToken: cancellationToken));
        if (affected != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Result.Failure(Error.Conflict("Accounting.ChangedDuringWrite", "El asiento cambió mientras se anulaba. Vuelva a consultarlo."));
        }

        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }

    internal static XElement BuildXml(UpdateJournalEntryCommand command, JournalEntryEditState state)
    {
        var total = command.Lineas.Sum(line => line.Debito).ToString("0.00", CultureInfo.InvariantCulture);
        var header = new XElement("Encabezado",
            new XElement("Codusu", command.CodigoUsuario),
            new XElement("Retorno", 1),
            new XElement("Totdeb", total),
            new XElement("Totcre", total),
            new XElement("Codtip", state.Tipo),
            new XElement("Estreg", state.Estreg),
            new XElement("Notpag", state.Notpag));
        foreach (var line in command.Lineas.OrderBy(line => line.Orden))
        {
            header.Add(new XElement("Detalle",
                new XElement("Codcue", line.Cuenta.Trim()),
                new XElement("Mondeb", line.Debito.ToString("0.00", CultureInfo.InvariantCulture)),
                new XElement("Moncre", line.Credito.ToString("0.00", CultureInfo.InvariantCulture)),
                new XElement("Orden", line.Orden)));
        }

        return header;
    }

    internal static Result LegacyResult(IReadOnlyList<IDictionary<string, object>> rows, string expected)
    {
        if (rows.Count == 1 && rows[0].TryGetValue("Retorno", out var value)
            && string.Equals(Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim(), expected, StringComparison.Ordinal)
            && !rows[0].ContainsKey("cErrorMessage"))
        {
            return Result.Success();
        }

        var message = rows.Select(row => row.TryGetValue("cErrorMessage", out var error) ? Convert.ToString(error, CultureInfo.InvariantCulture) : null)
            .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
        return Result.Failure(Error.Failure("Accounting.JournalEntryWriteFailed",
            string.IsNullOrWhiteSpace(message) ? "Contabilidad no confirmó la operación." : Sanitize(message)));
    }

    private static string Sanitize(string message) => message.Length > 300 ? message[..300] : message;

    private static async Task<JournalEntryEditState> ReadStateAsync(DbConnection connection, DbTransaction? transaction,
        string numero, DateTime? fechaDestino, CancellationToken cancellationToken)
    {
        var rows = (await connection.QueryAsync(new CommandDefinition(StateSql,
            new { Numero = numero, FechaDestino = fechaDestino }, transaction, cancellationToken: cancellationToken)))
            .Cast<IDictionary<string, object>>().ToArray();
        if (rows.Length == 0)
        {
            return new JournalEntryEditState(numero, default, "", 0, 0, "", 0, null, PeriodLookupStatus.NoExiste, PeriodLookupStatus.NoExiste);
        }

        var row = rows[0];
        var original = (PeriodLookupStatus)Convert.ToInt32(row["PeriodoOriginal"], CultureInfo.InvariantCulture);
        return new JournalEntryEditState(
            Convert.ToString(row["Numero"], CultureInfo.InvariantCulture)!,
            Convert.ToDateTime(row["Fecha"], CultureInfo.InvariantCulture),
            Convert.ToString(row["Tipo"], CultureInfo.InvariantCulture)!,
            Convert.ToInt32(row["Nulo"], CultureInfo.InvariantCulture),
            Convert.ToInt32(row["Estreg"], CultureInfo.InvariantCulture),
            Convert.ToString(row["Notpag"], CultureInfo.InvariantCulture)!.TrimEnd(),
            rows.Length,
            row["TipoPermiteModificar"] is null or DBNull ? null : Convert.ToInt32(row["TipoPermiteModificar"], CultureInfo.InvariantCulture),
            original,
            fechaDestino is null ? original : (PeriodLookupStatus)Convert.ToInt32(row["PeriodoDestino"], CultureInfo.InvariantCulture));
    }
}
