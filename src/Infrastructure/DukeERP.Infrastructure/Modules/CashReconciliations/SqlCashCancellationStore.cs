using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.CashReconciliations;

namespace DukeERP.Infrastructure.Modules.CashReconciliations;

public sealed class SqlCashCancellationStore(ISqlConnectionFactory connectionFactory) : ICashCancellationStore
{
    public async Task<ICashCancellationSession> OpenAsync(bool forUpdate, CancellationToken cancellationToken)
    {
        var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        try
        {
            var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            return new Session(connection, transaction, forUpdate);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private sealed class Session(DbConnection connection, DbTransaction transaction, bool forUpdate) : ICashCancellationSession
    {
        private bool committed;

        public async Task<CashCancellationSnapshot> ReadAsync(int number, CancellationToken cancellationToken)
        {
            // SQL fragments depend only on the server-selected lock mode, never request input.
            var hints = forUpdate ? "WITH (UPDLOCK, HOLDLOCK)" : "WITH (HOLDLOCK)";
            var headers = (await connection.QueryAsync<CashCancellationHeader>(new CommandDefinition($"""
                SELECT TOP (2) h.numcua AS Number, h.feccua AS Date, CAST(h.Sucursal AS int) AS BranchId,
                    h.nulo AS RawStatus, h.feccan AS CancellationDate, h.usucan AS CanceledBy,
                    COALESCE(h.notcan, '') AS CancellationReason,
                    (SELECT h.* FOR JSON PATH, INCLUDE_NULL_VALUES, WITHOUT_ARRAY_WRAPPER) AS Snapshot
                FROM dbo.invdbfcuadrecaja h {hints} WHERE h.numcua = @Number;
                """, new { Number = number }, transaction, commandTimeout: 15, cancellationToken: cancellationToken))).AsList();
            if (headers.Count != 1) return new(headers, []);

            var members = new List<CashCancellationMember>();
            foreach (var source in new[]
            {
                (Table: "duke.dbo.invdbfventas", Column: "numfac"),
                (Table: "duke2.dbo.invdbfventas", Column: "numfac"),
                (Table: "duke.dbo.cxcdbfingresos", Column: "numreg"),
                (Table: "duke2.dbo.cxcdbfingresos", Column: "numreg")
            })
            {
                var rows = await connection.QueryAsync<CashCancellationMember>(new CommandDefinition($"""
                    WITH identities AS (
                        SELECT {source.Column} AS DocumentNumber, COUNT_BIG(*) AS IdentityCount
                        FROM {source.Table} {hints} GROUP BY {source.Column}
                    )
                    SELECT @Source AS Source, RTRIM(CONVERT(nvarchar(30), m.{source.Column})) AS Number,
                        CAST(m.sucursal AS int) AS BranchId, CAST(m.nulo AS int) AS RawStatus, i.IdentityCount
                    FROM {source.Table} m {hints}
                    INNER JOIN identities i ON i.DocumentNumber = m.{source.Column}
                    WHERE m.faccer = @Number;
                    """, new { Number = number, Source = source.Table }, transaction, commandTimeout: 15, cancellationToken: cancellationToken));
                members.AddRange(rows);
            }
            return new(headers, members);
        }

        public async Task<bool> ExecuteAsync(int number, CashCancelCommand command, int actorId, CancellationToken cancellationToken)
        {
            if (!forUpdate) throw new InvalidOperationException("A review session cannot execute a cancellation.");
            var parameters = new DynamicParameters();
            parameters.Add("Numero_cuadre", number, DbType.Int32);
            parameters.Add("Fecha_cancelacion", command.Date.ToDateTime(TimeOnly.MinValue), DbType.Date);
            parameters.Add("Codigo_usuario", actorId, DbType.Int32);
            parameters.Add("Nota_cancelacion", command.Reason, DbType.AnsiString, size: 100);
            using var results = await connection.QueryMultipleAsync(new CommandDefinition(
                "dbo.pa_inv_cuadre_caja_cancelacion", parameters, transaction, commandTimeout: 15,
                commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken));
            var confirmations = 0;
            var accepted = true;
            while (!results.IsConsumed)
            {
                var rows = await results.ReadAsync();
                foreach (IDictionary<string, object> row in rows)
                {
                    if (!row.TryGetValue("Retorno", out var value) || value is null
                        || !int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var returned)
                        || returned != number) accepted = false;
                    else confirmations++;
                    if (row.TryGetValue("cErrorNumber", out var error) && error is not null && error is not DBNull) accepted = false;
                    if (row.TryGetValue("cErrorMessage", out var message) && !string.IsNullOrWhiteSpace(Convert.ToString(message, CultureInfo.InvariantCulture))) accepted = false;
                }
            }
            return accepted && confirmations == 1;
        }

        public async Task<bool> VerifyClearedAsync(CashCancellationSnapshot before, CancellationToken cancellationToken)
        {
            if (!forUpdate) throw new InvalidOperationException("Only a cancellation session can verify changes.");
            foreach (var group in before.Members.GroupBy(member => member.Source))
            {
                var column = group.Key switch
                {
                    "duke.dbo.invdbfventas" or "duke2.dbo.invdbfventas" => "numfac",
                    "duke.dbo.cxcdbfingresos" or "duke2.dbo.cxcdbfingresos" => "numreg",
                    _ => throw new InvalidOperationException("Unknown cash document source.")
                };
                foreach (var batch in group.Select(member => member.Number).Chunk(1000))
                {
                    var rows = (await connection.QueryAsync<ClearedIdentity>(new CommandDefinition($"""
                        SELECT RTRIM(CONVERT(nvarchar(30), {column})) AS Number, COUNT_BIG(*) AS Matches,
                            SUM(CONVERT(bigint, CASE WHEN faccer = 0 AND sucursal = @BranchId THEN 1 ELSE 0 END)) AS Cleared
                        FROM {group.Key} WITH (UPDLOCK, HOLDLOCK)
                        WHERE {column} IN @Numbers GROUP BY {column};
                        """, new { Numbers = batch, before.Headers[0].BranchId }, transaction,
                        commandTimeout: 15, cancellationToken: cancellationToken))).AsList();
                    if (rows.Count != batch.Length || rows.Any(row => row.Matches != 1 || row.Cleared != 1)
                        || !rows.Select(row => row.Number).Order(StringComparer.Ordinal).SequenceEqual(batch.Order(StringComparer.Ordinal))) return false;
                }
            }
            return true;
        }

        public async Task CommitAsync(CancellationToken cancellationToken)
        {
            if (transaction.Connection is null) throw new InvalidOperationException("The legacy procedure ended the transaction unexpectedly.");
            await transaction.CommitAsync(cancellationToken);
            committed = true;
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (!committed && transaction.Connection is not null) await transaction.RollbackAsync(CancellationToken.None);
            }
            finally
            {
                try { await transaction.DisposeAsync(); }
                finally { await connection.DisposeAsync(); }
            }
        }
        private sealed record ClearedIdentity(string Number, long Matches, long Cleared);
    }
}
