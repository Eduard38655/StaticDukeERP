using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.OpeningInventory;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Infrastructure.Modules.OpeningInventory;

public sealed class OpeningReferenceActions(ISqlConnectionFactory connectionFactory) : IOpeningReferenceActions
{
    private static readonly string[] LineFields = ["Numero", "Codpro", "Coduni", "Canpro", "Canant", "Conpro", "Conant", "Orden", "Costo"];
    private static readonly string[] ChangedFields = ["Refreg", "Codemp"];
    private static readonly string[] QuantityFields = ["Canpro", "Canant", "Conpro", "Conant"];
    private static readonly DateTime EmptyDate = new(1900, 1, 1);

    public async Task<Result<OpeningReferenceReview>> GetReviewAsync(string number, CancellationToken cancellationToken = default)
    {
        if (!ValidNumber(number)) return Result<OpeningReferenceReview>.Failure(Invalid());
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var snapshot = await ReadAsync(connection, null, number, false, cancellationToken);
        return IdentityError(snapshot) is { } error ? Result<OpeningReferenceReview>.Failure(error)
            : Result<OpeningReferenceReview>.Success(Review(snapshot));
    }

    public async Task<Result<OpeningReferenceReview>> UpdateAsync(string number, UpdateOpeningReferenceCommand command,
        int authenticatedActor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (authenticatedActor <= 0) return Result<OpeningReferenceReview>.Failure(
            Error.Unauthorized("OpeningReference.ActorRequired", "Se requiere un usuario autenticado válido."));
        if (!ValidNumber(number) || command.Reference is null || command.Reference.Length > 50
            || !ValidXml(command.Reference) || command.ExpectedFingerprint is null
            || command.ExpectedFingerprint.Length != 64 || !command.ExpectedFingerprint.All(Uri.IsHexDigit))
            return Result<OpeningReferenceReview>.Failure(Invalid());

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var committed = false;
        try
        {
            var before = await ReadAsync(connection, transaction, number, true, cancellationToken);
            if (IdentityError(before) is { } identity) return Result<OpeningReferenceReview>.Failure(identity);
            var review = Review(before);
            if (!review.CanEdit) return Result<OpeningReferenceReview>.Failure(
                Error.Conflict("OpeningReference.NotEditable", review.Reason!));
            if (!string.Equals(review.Fingerprint, command.ExpectedFingerprint, StringComparison.OrdinalIgnoreCase))
                return Result<OpeningReferenceReview>.Failure(Error.Conflict("OpeningReference.StaleReview", "El inventario cambió. Vuelve a revisar su referencia."));
            if (review.Reference == command.Reference) return Result<OpeningReferenceReview>.Success(review);

            // Replacing the original lines must not invoke additional effects from changed schema.
            var dependencies = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT (SELECT COUNT(*) FROM duke_comun.sys.triggers tr
                    JOIN duke_comun.sys.tables t ON t.object_id=tr.parent_id
                    WHERE t.name IN ('Invdbfinventarioinicial','Invdbfdetinventarioinicial'))
                    + (SELECT COUNT(*) FROM duke_comun.sys.foreign_keys fk
                    JOIN duke_comun.sys.tables t ON t.object_id=fk.parent_object_id OR t.object_id=fk.referenced_object_id
                    WHERE t.name IN ('Invdbfinventarioinicial','Invdbfdetinventarioinicial'));
                """, transaction: transaction, commandTimeout: 15, cancellationToken: cancellationToken));
            if (dependencies != 0) return Result<OpeningReferenceReview>.Failure(
                Error.Conflict("OpeningReference.NotEditable", "Las dependencias del inventario requieren una nueva revisión antes de editar."));

            var parameters = new DynamicParameters();
            parameters.Add("cDetalle_xml", BuildXml(before, command.Reference, authenticatedActor), DbType.Xml);
            var outcomes = new List<Outcome>();
            using (var results = await connection.QueryMultipleAsync(new CommandDefinition(
                "dbo.pa_Inv_inventario_inicial", parameters, transaction, commandTimeout: 15,
                commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken)))
                while (!results.IsConsumed) outcomes.AddRange(await results.ReadAsync<Outcome>());
            if (outcomes.Count != 1 || outcomes.Any(row => row.CErrorNumber.HasValue || !string.IsNullOrWhiteSpace(row.CErrorProcedure))
                || transaction.Connection is null)
                return Result<OpeningReferenceReview>.Failure(Failed("ProcedureFailed"));
            if (outcomes[0].Retorno != Text(before.Headers[0], "Numero") || !string.IsNullOrWhiteSpace(outcomes[0].CErrorMessage))
                return Result<OpeningReferenceReview>.Failure(Error.Conflict("OpeningReference.Rejected", "No se pudo guardar la referencia. Vuelve a revisar el documento."));

            var after = await ReadAsync(connection, transaction, number, true, cancellationToken);
            if (IdentityError(after) is not null || Text(after.Headers[0], "Refreg") != command.Reference
                || Integer(after.Headers[0], "Codemp") != authenticatedActor || Fingerprint(before, true) != Fingerprint(after, true))
                return Result<OpeningReferenceReview>.Failure(Failed("InconsistentUpdate"));
            await transaction.CommitAsync(cancellationToken);
            committed = true;
            return Result<OpeningReferenceReview>.Success(Review(after));
        }
        finally
        {
            if (!committed && transaction.Connection is not null)
            {
                try { await transaction.RollbackAsync(CancellationToken.None); }
                catch (InvalidOperationException) { /* The legacy procedure may have already rolled back. */ }
                catch (DbException) { /* Disposal closes the failed connection; no success is returned. */ }
            }
        }
    }

    private static bool ValidNumber(string? number) => !string.IsNullOrWhiteSpace(number) && number.Length <= 10 && ValidXml(number);
    private static bool ValidXml(string text)
    {
        try { XmlConvert.VerifyXmlChars(text); return true; }
        catch (XmlException) { return false; }
    }
    private static Error Invalid() => Error.Validation("OpeningReference.InvalidReference", "Revisa el documento, la referencia (máximo 50 caracteres) y su revisión vigente.");
    private static Error Failed(string code) => Error.Failure($"OpeningReference.{code}", "No se pudo verificar el cambio de referencia del inventario.");
    private static Error? IdentityError(Snapshot snapshot) => snapshot.Headers.Count switch
    {
        0 => Error.NotFound("OpeningReference.NotFound", "No se encontró el inventario inicial."),
        > 1 => Error.Conflict("OpeningReference.AmbiguousNumber", "El número identifica más de un inventario."),
        _ => null
    };

    private static async Task<Snapshot> ReadAsync(DbConnection connection, DbTransaction? transaction, string number,
        bool forUpdate, CancellationToken cancellationToken)
    {
        var headerLock = forUpdate ? "WITH (UPDLOCK, HOLDLOCK)" : "";
        var lineLock = forUpdate ? "WITH (HOLDLOCK)" : "";
        using var results = await connection.QueryMultipleAsync(new CommandDefinition($"""
            SELECT TOP (2) h.* FROM duke_comun.dbo.Invdbfinventarioinicial h {headerLock} WHERE h.Numero=@Number;
            SELECT d.* FROM duke_comun.dbo.Invdbfdetinventarioinicial d {lineLock} WHERE d.Numero=@Number;
            """, new { Number = number }, transaction, commandTimeout: 15, cancellationToken: cancellationToken));
        return new((await results.ReadAsync()).Select(row => (IDictionary<string, object>)(object)row).ToArray(),
            (await results.ReadAsync()).Select(row => (IDictionary<string, object>)(object)row).ToArray());
    }

    private static OpeningReferenceReview Review(Snapshot snapshot)
    {
        var h = snapshot.Headers[0];
        var date = Get(h, "Fecha") as DateTime?;
        var valid = Integer(h, "Nulo") == 0 && Get(h, "Procesado") is DateTime processed && processed == EmptyDate
            && Text(h, "Codtra") == "" && date.HasValue && date.Value.TimeOfDay == TimeSpan.Zero && date.Value.Year >= 1753
            && Integer(h, "Codalm") is >= 1 and <= 255 && Integer(h, "Sucursal") is >= 1 and <= 255
            && snapshot.Lines.Count > 0 && snapshot.Lines.All(ValidLine)
            && snapshot.Lines.All(line => Text(line, "Numero") == Text(h, "Numero"))
            && snapshot.Lines.Select(line => (Integer(line, "Codpro"), Integer(line, "Orden"))).Distinct().Count() == snapshot.Lines.Count;
        return new(Text(h, "Numero")!, Text(h, "Refreg"), Fingerprint(snapshot, false), valid,
            valid ? null : "La referencia solo se puede editar en un inventario pendiente con datos conservables y sin cierre ni contabilidad.");
    }

    private static bool ValidLine(IDictionary<string, object> line) => line.Count == LineFields.Length
        && LineFields.All(field => Get(line, field) is not null and not DBNull)
        && Integer(line, "Codpro") is > 0 && Integer(line, "Coduni") is > 0 && Integer(line, "Orden") is > 0
        && QuantityFields.All(field => Get(line, field) is decimal value && decimal.Round(value, 4) == value)
        && Get(line, "Costo") is decimal cost && decimal.Round(cost, 6) == cost;

    private static string BuildXml(Snapshot snapshot, string reference, int actor)
    {
        var h = snapshot.Headers[0];
        return new XElement("Encabezado", new XElement("Numero", Text(h, "Numero")), new XElement("Proceso", "MODIFICAR"),
            new XElement("Fecha", ((DateTime)Get(h, "Fecha")!).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new XElement("Codemp", actor), new XElement("Codalm", Integer(h, "Codalm")), new XElement("Sucursal", Integer(h, "Sucursal")),
            new XElement("Refreg", reference), snapshot.Lines.Select(line => new XElement("Detalle",
                LineFields.Where(field => field != "Numero").Select(field => new XElement(field, Get(line, field))))))
            .ToString(SaveOptions.DisableFormatting);
    }

    private static string Fingerprint(Snapshot snapshot, bool excludeChanged)
    {
        var headers = snapshot.Headers.Select(row => Canonical(row, excludeChanged)).Order(StringComparer.Ordinal).ToArray();
        var lines = snapshot.Lines.Select(row => Canonical(row, false)).Order(StringComparer.Ordinal).ToArray();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { headers, lines }))));
    }
    private static string Canonical(IDictionary<string, object> row, bool excludeChanged) => JsonSerializer.Serialize(row
        .Where(pair => !excludeChanged || !ChangedFields.Contains(pair.Key, StringComparer.OrdinalIgnoreCase))
        .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase).Select(pair => new[] { pair.Key.ToLowerInvariant(), Value(pair.Value) }));
    private static string? Value(object? value) => value switch
    {
        null or DBNull => null,
        DateTime date => "date:" + date.ToString("O", CultureInfo.InvariantCulture),
        decimal number => "decimal:" + number.ToString("G29", CultureInfo.InvariantCulture),
        byte[] bytes => "bytes:" + Convert.ToBase64String(bytes),
        _ => value.GetType().Name + ":" + Convert.ToString(value, CultureInfo.InvariantCulture)
    };
    private static object? Get(IDictionary<string, object> row, string key) => row.FirstOrDefault(pair => string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)).Value;
    private static string? Text(IDictionary<string, object> row, string key) => Get(row, key) is null or DBNull ? null : Convert.ToString(Get(row, key), CultureInfo.InvariantCulture);
    private static int? Integer(IDictionary<string, object> row, string key) => Get(row, key) is null or DBNull ? null : Convert.ToInt32(Get(row, key), CultureInfo.InvariantCulture);
    private sealed record Snapshot(IReadOnlyList<IDictionary<string, object>> Headers, IReadOnlyList<IDictionary<string, object>> Lines);
    private sealed class Outcome
    {
        public string? Retorno { get; init; }
        public string? CErrorMessage { get; init; }
        public string? CErrorProcedure { get; init; }
        public int? CErrorNumber { get; init; }
    }
}
