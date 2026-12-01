using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.PurchaseOrders;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Infrastructure.Modules.PurchaseOrders;

public sealed class PurchaseOrderActions(ISqlConnectionFactory connectionFactory) : IPurchaseOrderActions
{
    private static readonly string[] CancellationColumns = ["nulo", "feccan", "notcan", "usucan"];
    private const int TimeoutSeconds = 15;

    public async Task<Result<PurchaseOrderReviewState>> GetReviewStateAsync(string number, CancellationToken cancellationToken = default)
    {
        if (!ValidNumber(number)) return Result<PurchaseOrderReviewState>.Failure(Invalid());
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var snapshot = await ReadAsync(connection, null, number.Trim(), false, cancellationToken);
        if (IdentityError(snapshot) is { } error) return Result<PurchaseOrderReviewState>.Failure(error);
        return Result<PurchaseOrderReviewState>.Success(Review(snapshot));
    }

    public async Task<Result<PurchaseOrderCanceled>> CancelAsync(string number, CancelPurchaseOrderCommand command,
        int authenticatedActor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (authenticatedActor <= 0) return Result<PurchaseOrderCanceled>.Failure(
            Error.Unauthorized("PurchaseOrders.ActorRequired", "Se requiere un usuario autenticado válido."));
        if (!ValidNumber(number) || command.Date < new DateOnly(1753, 1, 1)
            || string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length > 100
            || command.ExpectedBranchId is < 1 or > 255 || command.ExpectedFingerprint is null
            || command.ExpectedFingerprint.Length != 64 || !command.ExpectedFingerprint.All(Uri.IsHexDigit))
            return Result<PurchaseOrderCanceled>.Failure(Invalid());

        number = number.Trim();
        var reason = command.Reason.Trim();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var committed = false;
        try
        {
            var before = await ReadAsync(connection, transaction, number, true, cancellationToken);
            if (IdentityError(before) is { } identity) return Result<PurchaseOrderCanceled>.Failure(identity);
            var review = Review(before);
            if (review.BranchId != command.ExpectedBranchId) return Result<PurchaseOrderCanceled>.Failure(
                Error.Conflict("PurchaseOrders.BranchChanged", "La sucursal del documento cambió. Vuelva a revisarlo."));
            if (!review.CanCancel) return Result<PurchaseOrderCanceled>.Failure(
                Error.Conflict("PurchaseOrders.NotCancelable", review.Reason!));
            if (!string.Equals(review.Fingerprint, command.ExpectedFingerprint, StringComparison.OrdinalIgnoreCase))
                return Result<PurchaseOrderCanceled>.Failure(Error.Conflict("PurchaseOrders.StaleReview", "La orden cambió. Vuelva a revisarla antes de anular."));

            var parameters = new DynamicParameters();
            parameters.Add("Numord", number, DbType.AnsiString, size: 10);
            parameters.Add("Notcan", reason, DbType.AnsiString, size: 100);
            parameters.Add("Feccan", command.Date.ToDateTime(TimeOnly.MinValue), DbType.Date);
            parameters.Add("Usucan", authenticatedActor, DbType.Int32);
            parameters.Add("Sucursal", (byte)review.BranchId!.Value, DbType.Byte);
            var outcomes = new List<ProcedureOutcome>();
            using (var results = await connection.QueryMultipleAsync(new CommandDefinition(
                "dbo.pa_inv_ordenes_compras_cancelacion", parameters, transaction,
                commandTimeout: TimeoutSeconds, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken)))
            {
                while (!results.IsConsumed) outcomes.AddRange(await results.ReadAsync<ProcedureOutcome>());
            }
            if (outcomes.Count != 1 || outcomes.Any(row => row.CErrorNumber.HasValue || !string.IsNullOrWhiteSpace(row.CErrorProcedure)))
                return Result<PurchaseOrderCanceled>.Failure(Error.Failure("PurchaseOrders.ProcedureFailed", "No se pudo completar la anulación de la orden."));
            if (outcomes.Any(row => !string.Equals(row.Retorno?.Trim(), number, StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrWhiteSpace(row.CErrorMessage)))
                return Result<PurchaseOrderCanceled>.Failure(Error.Conflict("PurchaseOrders.CancellationRejected", "No se autorizó la anulación. Revise el período contable y los permisos para fechas anteriores."));
            if (transaction.Connection is null) return Result<PurchaseOrderCanceled>.Failure(
                Error.Failure("PurchaseOrders.ProcedureFailed", "La anulación no fue confirmada."));

            var after = await ReadAsync(connection, transaction, number, true, cancellationToken);
            if (IdentityError(after) is not null || !ValidResult(before, after, command.Date, reason, authenticatedActor))
                return Result<PurchaseOrderCanceled>.Failure(Error.Failure("PurchaseOrders.InconsistentCancellation", "El resultado de la anulación no pudo verificarse."));
            await transaction.CommitAsync(cancellationToken);
            committed = true;
            return Result<PurchaseOrderCanceled>.Success(new(number, command.Date, reason, 1, Review(after)));
        }
        finally
        {
            if (!committed && transaction.Connection is not null)
            {
                try { await transaction.RollbackAsync(CancellationToken.None); }
                catch (InvalidOperationException) { /* A legacy ROLLBACK may already have ended the transaction. */ }
                catch (DbException) { /* Disposal closes the failed session; never report a successful command. */ }
            }
        }
    }

    private static bool ValidNumber(string? number) => !string.IsNullOrWhiteSpace(number) && number.Trim().Length <= 10;
    private static Error Invalid() => Error.Validation("PurchaseOrders.InvalidCancellation", "Revise el número, fecha, motivo (máximo 100 caracteres), sucursal y revisión de la orden.");

    private static Error? IdentityError(Snapshot snapshot) => snapshot.Headers.Count switch
    {
        0 => Error.NotFound("PurchaseOrders.NotFound", "No se encontró la orden de compra."),
        > 1 => Error.Conflict("PurchaseOrders.AmbiguousNumber", "El número identifica más de una orden de compra."),
        _ => null
    };

    private static async Task<Snapshot> ReadAsync(DbConnection connection, DbTransaction? transaction, string number,
        bool forCancellation, CancellationToken cancellationToken)
    {
        // Complete verified rows are fingerprinted so a change to a commercial field invalidates review.
        var headerLock = forCancellation ? "WITH (UPDLOCK, HOLDLOCK)" : "";
        var detailLock = forCancellation ? "WITH (HOLDLOCK)" : "";
        var sql = $"""
            SELECT TOP (2) h.* FROM dbo.invdbfordenes h {headerLock} WHERE h.numord = @Number;
            SELECT d.* FROM dbo.invdbfdetordenes d {detailLock} WHERE d.numord = @Number;
            """;
        using var results = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { Number = number }, transaction,
            commandTimeout: TimeoutSeconds, cancellationToken: cancellationToken));
        var headers = (await results.ReadAsync()).Select(row => (IDictionary<string, object>)(object)row).ToArray();
        var lines = (await results.ReadAsync()).Select(row => (IDictionary<string, object>)(object)row).ToArray();
        return new(headers, lines);
    }

    private static PurchaseOrderReviewState Review(Snapshot snapshot)
    {
        var header = snapshot.Headers[0];
        var branch = Integer(header, "sucursal");
        var status = Integer(header, "nulo") ?? -1;
        var orderStatus = Integer(header, "estord");
        var linked = Text(header, "numcom");
        var processed = Text(header, "procesado");
        var received = snapshot.Lines.Any(line => Decimal(line, "canrec") != 0m);
        var reason = branch is null or < 1 or > 255 ? "La sucursal de la orden no es válida."
            : status != 0 ? "El estado de la orden no permite anularla."
            : orderStatus != 0 || linked is null || processed is null ? "La orden no tiene un estado abierto verificable."
            : linked.Length != 0 || processed.Length != 0 ? "La orden está vinculada a una compra o ya fue procesada."
            : received ? "La orden contiene recepción o cantidades recibidas sin verificar."
            : null;
        return new(Text(header, "numord")!, branch, status, orderStatus, linked, processed, received,
            Fingerprint(snapshot, false), reason is null, reason);
    }

    private static bool ValidResult(Snapshot before, Snapshot after, DateOnly date, string reason, int actor)
    {
        var header = after.Headers[0];
        var cancellationDate = Get(header, "feccan");
        return Integer(header, "nulo") == 1 && Integer(header, "usucan") == actor
            && cancellationDate is DateTime recorded && DateOnly.FromDateTime(recorded) == date
            && string.Equals(Text(header, "notcan"), reason, StringComparison.Ordinal)
            && Fingerprint(before, true) == Fingerprint(after, true);
    }

    private static string Fingerprint(Snapshot snapshot, bool excludeCancellation)
    {
        var headers = snapshot.Headers.Select(row => CanonicalRow(row, excludeCancellation)).Order(StringComparer.Ordinal).ToArray();
        var lines = snapshot.Lines.Select(row => CanonicalRow(row, false)).Order(StringComparer.Ordinal).ToArray();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { headers, lines }))));
    }

    private static string CanonicalRow(IDictionary<string, object> row, bool excludeCancellation) =>
        JsonSerializer.Serialize(row.Where(pair => !excludeCancellation || !CancellationColumns.Contains(pair.Key, StringComparer.OrdinalIgnoreCase))
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => new[] { pair.Key.ToLowerInvariant(), CanonicalValue(pair.Value) }));
    private static string? CanonicalValue(object? value) => value switch
    {
        null or DBNull => null,
        DateTime date => "date:" + date.ToString("O", CultureInfo.InvariantCulture),
        decimal number => "decimal:" + number.ToString("G29", CultureInfo.InvariantCulture),
        byte[] bytes => "bytes:" + Convert.ToBase64String(bytes),
        _ => value.GetType().Name + ":" + Convert.ToString(value, CultureInfo.InvariantCulture)
    };
    private static object? Get(IDictionary<string, object> row, string key) =>
        row.FirstOrDefault(pair => string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)).Value;
    private static string? Text(IDictionary<string, object> row, string key) => Get(row, key) is null or DBNull ? null : Convert.ToString(Get(row, key), CultureInfo.InvariantCulture)?.Trim();
    private static int? Integer(IDictionary<string, object> row, string key) => Get(row, key) is null or DBNull ? null : Convert.ToInt32(Get(row, key), CultureInfo.InvariantCulture);
    private static decimal? Decimal(IDictionary<string, object> row, string key) => Get(row, key) is null or DBNull ? null : Convert.ToDecimal(Get(row, key), CultureInfo.InvariantCulture);
    private sealed record Snapshot(IReadOnlyList<IDictionary<string, object>> Headers, IReadOnlyList<IDictionary<string, object>> Lines);
    private sealed class ProcedureOutcome
    {
        public string? Retorno { get; init; }
        public string? CErrorMessage { get; init; }
        public string? CErrorProcedure { get; init; }
        public int? CErrorNumber { get; init; }
    }
}
