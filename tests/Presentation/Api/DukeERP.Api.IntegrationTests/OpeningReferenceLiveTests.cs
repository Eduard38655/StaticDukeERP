using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.OpeningInventory;
using DukeERP.Infrastructure.Modules.OpeningInventory;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

// This opt-in test commits ONE marked document through an existing procedure.
// It never creates or changes SQL objects, configuration, masters or stock.
public sealed class OpeningReferenceLiveTests
{
    private const string EnableVariable = "DUKEERP_ENABLE_OPENING_REFERENCE_LIVE_TESTS";
    private const string Header = "duke_comun.dbo.Invdbfinventarioinicial";
    private const string Detail = "duke_comun.dbo.Invdbfdetinventarioinicial";
    private static readonly JsonSerializerOptions EvidenceJsonOptions = new() { WriteIndented = true };
    private static readonly string[] ExpectedPrimaryKeys = ["Invdbfdetinventarioinicial:Codpro", "Invdbfdetinventarioinicial:Numero", "Invdbfdetinventarioinicial:Orden", "Invdbfinventarioinicial:Numero"];
    private static readonly string[] ModifiedHeaderFields = ["Refreg", "Codemp"];

    [OpeningReferenceLiveFact]
    public async Task ReferenceEditCommitsPreservesDocumentRejectsStaleAndCleansOnlyOwnFixture()
    {
        Require(Environment.GetEnvironmentVariable(EnableVariable) == "1", "OptInRequired");
        var root = RepositoryRoot();
        var marker = "QA-OR-" + Guid.NewGuid().ToString("N");
        var originalReference = marker + "-A";
        var updatedReference = marker + "-B";
        var checks = new List<string>();
        var permittedSnapshots = new HashSet<string>(StringComparer.Ordinal);
        string? number = null;
        string? procedureHash = null;
        string? failure = null;
        var cleanup = "not-created";
        var stage = "configuration";
        string? connectionString = null;
        try
        {
            connectionString = ReadAuthorizedConnection(root);
            var factory = new LiveFactory(connectionString);
            await using var connection = await factory.OpenConnectionAsync();
            stage = "catalog-guards";
            procedureHash = await VerifyCatalogAsync(connection, root);
            checks.Add("identity-L-duke-common-visible-no-FK-triggers-definition-exact");
            stage = "existing-fixture-inputs";
            var seed = await connection.QuerySingleOrDefaultAsync<Seed>("""
                SELECT TOP (1) p.codpro Product, p.coduni Unit,
                    (SELECT MIN(codalm) FROM duke_comun.dbo.invdbfalmacenes WHERE nulo=0 AND codalm BETWEEN 1 AND 255) Warehouse,
                    (SELECT MIN(codsuc) FROM duke_comun.dbo.invdbfsucursal WHERE nulo=0 AND codsuc BETWEEN 1 AND 255) Branch,
                    (SELECT MIN(e.CodEmp) FROM duke.dbo.nomdbfempleados e WHERE e.nulo=0 AND e.CodEmp>0
                        AND LEN(LTRIM(RTRIM(e.nomusu)))>0
                        AND (SELECT COUNT(*) FROM duke.dbo.nomdbfempleados u WHERE u.CodEmp=e.CodEmp)=1) Actor
                FROM duke_comun.dbo.InvdbfProductos p
                WHERE p.nulo=0 AND p.codpro>0 AND p.coduni>0
                    AND (SELECT COUNT(*) FROM duke_comun.dbo.invdbfunidades u WHERE u.coduni=p.coduni AND u.nulo=0)=1
                    AND EXISTS (SELECT 1 FROM duke_comun.dbo.invdbfproductosunidad pu
                        WHERE pu.codpro=p.codpro AND pu.coduni=p.coduni AND pu.nulo=0)
                ORDER BY p.codpro;
                """, commandTimeout: 15);
            Require(seed is { Product: > 0, Unit: > 0, Warehouse: > 0, Branch: > 0, Actor: > 0 }, "ExistingInputsUnavailable");
            var selected = seed!;
            stage = "create-fixture";
            await using (var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable))
            {
                // The legacy MAX+1 must not race another writer while our fixture is allocated.
                var maximum = await connection.ExecuteScalarAsync<string?>($"SELECT MAX(Numero) FROM {Header} WITH (TABLOCKX,HOLDLOCK);", transaction: transaction, commandTimeout: 15);
                Require(maximum is null || int.TryParse(maximum, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value < int.MaxValue, "SequenceNotConservable");
                Require(await connection.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM {Header} WHERE Refreg=@Reference;", new { Reference = originalReference }, transaction) == 0, "MarkerCollision");
                var xml = new XElement("Encabezado", new XElement("Numero", ""), new XElement("Proceso", "INSERTAR"),
                    new XElement("Fecha", "2026-10-18"), new XElement("Codemp", selected.Actor),
                    new XElement("Codalm", selected.Warehouse), new XElement("Sucursal", selected.Branch),
                    new XElement("Refreg", originalReference), new XElement("Detalle",
                        new XElement("Codpro", selected.Product), new XElement("Coduni", selected.Unit),
                        new XElement("Canpro", "12.3456"), new XElement("Canant", "2.1234"),
                        new XElement("Conpro", "1.2345"), new XElement("Conant", "0.9876"),
                        new XElement("Orden", 1), new XElement("Costo", "98.765432"))).ToString(SaveOptions.DisableFormatting);
                var parameters = new DynamicParameters();
                parameters.Add("cDetalle_xml", xml, DbType.Xml);
                using (var results = await connection.QueryMultipleAsync("dbo.pa_Inv_inventario_inicial", parameters, transaction,
                    commandTimeout: 15, commandType: CommandType.StoredProcedure))
                {
                    var outcomes = new List<IDictionary<string, object>>();
                    while (!results.IsConsumed) outcomes.AddRange((await results.ReadAsync()).Select(row => (IDictionary<string, object>)(object)row));
                    Require(outcomes.Count == 1 && outcomes[0].TryGetValue("Retorno", out var returned)
                        && returned is string id && id.Length is > 0 and <= 10
                        && !outcomes[0].ContainsKey("cErrorNumber"), "FixtureProcedureRejected");
                    number = Convert.ToString(outcomes[0]["Retorno"], CultureInfo.InvariantCulture);
                }
                var created = await ReadAsync(connection, transaction, number!);
                Require(created.Headers.Count == 1 && created.Lines.Count == 1
                    && Text(created.Headers[0], "Refreg") == originalReference, "FixtureIdentityMismatch");
                permittedSnapshots.Add(created.Hash());
                permittedSnapshots.Add(created.WithReference(updatedReference, selected.Actor).Hash());
                cleanup = "required";
                await transaction.CommitAsync();
            }
            checks.Add("existing-procedure-create-committed-one-header-one-line");
            var service = new OpeningReferenceActions(factory);
            stage = "review-created";
            var review = await service.GetReviewAsync(number!);
            Require(review.IsSuccess && review.Value is not null && review.Value.CanEdit && review.Value.Reference == originalReference, "CreatedFixtureNotEditable");
            await using var independent = await factory.OpenConnectionAsync();
            var before = await ReadAsync(independent, null, number!);
            Require(permittedSnapshots.Contains(before.Hash()), "CreatedSnapshotChanged");
            stage = "update-reference";
            var update = await service.UpdateAsync(number!, new UpdateOpeningReferenceCommand(updatedReference, review.Value.Fingerprint), selected.Actor);
            Require(update.IsSuccess && update.Value is not null, "ReferenceUpdateRejected");
            await using (var verification = await factory.OpenConnectionAsync())
            {
                var after = await ReadAsync(verification, null, number!);
                Require(after.Hash() == before.WithReference(updatedReference, selected.Actor).Hash(), "CommittedSnapshotMismatch");
                Require(after.Hash(true) == before.Hash(true), "UnrelatedDocumentFieldsChanged");
            }
            checks.Add("service-update-committed-observed-new-connection-exact-preservation-4-6-decimals");
            stage = "stale-review";
            var stale = await service.UpdateAsync(number!, new UpdateOpeningReferenceCommand(originalReference, review.Value.Fingerprint), selected.Actor);
            Require(!stale.IsSuccess && stale.Error.Code == "OpeningReference.StaleReview", "StaleReviewNotRejected");
            Require((await ReadAsync(independent, null, number!)).Hash() == before.WithReference(updatedReference, selected.Actor).Hash(), "StaleReviewChangedData");
            checks.Add("stale-review-rejected-without-change");
            stage = "no-op";
            var noOp = await service.UpdateAsync(number!, new UpdateOpeningReferenceCommand(updatedReference, update.Value.Fingerprint), selected.Actor);
            Require(noOp.IsSuccess && noOp.Value is not null && noOp.Value.Fingerprint == update.Value.Fingerprint, "NoOpChangedReview");
            Require((await ReadAsync(independent, null, number!)).Hash() == before.WithReference(updatedReference, selected.Actor).Hash(), "NoOpChangedData");
            checks.Add("same-reference-no-op-exact-snapshot");
        }
        catch (GuardFailure error) { failure = error.Message; }
        catch (SqlException error) { failure = "SqlFailure-" + error.Number.ToString(CultureInfo.InvariantCulture); }
        catch (Exception) { failure = "UnexpectedFailure"; }
        finally
        {
            if (number is not null && connectionString is not null && permittedSnapshots.Count > 0)
            {
                try
                {
                    await using var connection = await new LiveFactory(connectionString).OpenConnectionAsync();
                    await VerifyCatalogAsync(connection, root);
                    await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable);
                    var current = await ReadAsync(connection, transaction, number);
                    if (current.Headers.Count == 0 && current.Lines.Count == 0)
                    {
                        await transaction.RollbackAsync();
                        cleanup = "absent";
                    }
                    else
                    {
                        Require(current.Headers.Count == 1 && current.Lines.Count == 1
                            && new[] { originalReference, updatedReference }.Contains(Text(current.Headers[0], "Refreg"), StringComparer.Ordinal)
                            && permittedSnapshots.Contains(current.Hash()), "CleanupSnapshotChanged");
                        var row = current.Lines[0];
                        Require(await connection.ExecuteAsync($"""
                            DELETE d FROM {Detail} d WHERE d.Numero=@Number AND d.Codpro=@Product AND d.Orden=@Ordinal
                                AND EXISTS (SELECT 1 FROM {Header} h WHERE h.Numero=d.Numero AND h.Refreg=@Reference);
                            """, new { Number = number, Product = row["Codpro"], Ordinal = row["Orden"], Reference = Text(current.Headers[0], "Refreg") }, transaction) == 1, "CleanupDetailCountMismatch");
                        Require(await connection.ExecuteAsync($"DELETE FROM {Header} WHERE Numero=@Number AND Refreg=@Reference;",
                            new { Number = number, Reference = Text(current.Headers[0], "Refreg") }, transaction) == 1, "CleanupHeaderCountMismatch");
                        await transaction.CommitAsync();
                        cleanup = "deleted-own-exact-snapshot";
                    }
                    await using var verification = await new LiveFactory(connectionString).OpenConnectionAsync();
                    var absent = await ReadAsync(verification, null, number);
                    Require(absent.Headers.Count == 0 && absent.Lines.Count == 0, "CleanupPersistenceMismatch");
                    checks.Add("cleanup-committed-and-absence-observed-new-connection");
                }
                catch (GuardFailure error) { cleanup = "retained-" + error.Message; }
                catch (Exception) { cleanup = "retained-cleanup-failed"; }
            }
            var evidence = new
            {
                checkedUtc = DateTimeOffset.UtcNow, status = failure is null && cleanup is "deleted-own-exact-snapshot" or "absent" ? "passed" : "failed",
                stage, failure, target = new { server = "L", endpoint = ".", database = "duke", sharedDatabase = "duke_comun" },
                procedure = "dbo.pa_Inv_inventario_inicial", procedureSha256 = procedureHash,
                fixture = new { number, marker, cleanup }, checks,
                scope = "Direct service persistence only; no HTTP authentication, stock processing, numeric editing or schema changes."
            };
            await File.WriteAllTextAsync(Path.Combine(root, "specs", "migration", "evidence", "opening-reference-live-2026-10-18.json"),
                JsonSerializer.Serialize(evidence, EvidenceJsonOptions) + Environment.NewLine, new UTF8Encoding(false));
        }
        Assert.True(failure is null, $"Opening reference live test failed at {stage}: {failure}. See sanitized evidence.");
        Assert.True(cleanup is "deleted-own-exact-snapshot" or "absent", "Own fixture cleanup could not be verified; inspect sanitized evidence before any manual action.");
    }

    private static async Task<string> VerifyCatalogAsync(DbConnection connection, string root)
    {
        Require(await connection.ExecuteScalarAsync<string>("SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName'));") == "L", "WrongServer");
        Require(await connection.ExecuteScalarAsync<string>("SELECT DB_NAME();") == "duke", "WrongDatabase");
        Require(await connection.ExecuteScalarAsync<int>("SELECT HAS_PERMS_BY_NAME(DB_NAME(),'DATABASE','VIEW DEFINITION');") == 1, "DukeMetadataNotVisible");
        Require(await connection.ExecuteScalarAsync<int>("USE duke_comun; SELECT HAS_PERMS_BY_NAME(DB_NAME(),'DATABASE','VIEW DEFINITION'); USE duke;") == 1, "CommonMetadataNotVisible");
        Require(await connection.ExecuteScalarAsync<string>("SELECT name FROM sys.databases WHERE name='duke_comun' AND state=0;") == "duke_comun", "WrongSharedDatabase");
        Require(await connection.ExecuteScalarAsync<int>("""
            SELECT (SELECT COUNT(*) FROM duke_comun.sys.triggers tr JOIN duke_comun.sys.tables t ON t.object_id=tr.parent_id
                WHERE t.name IN ('Invdbfinventarioinicial','Invdbfdetinventarioinicial'))
                +(SELECT COUNT(*) FROM duke_comun.sys.foreign_keys fk JOIN duke_comun.sys.tables t
                    ON t.object_id=fk.parent_object_id OR t.object_id=fk.referenced_object_id
                    WHERE t.name IN ('Invdbfinventarioinicial','Invdbfdetinventarioinicial'));
            """) == 0, "TableDependenciesChanged");
        Require(await connection.ExecuteScalarAsync<int>("""
            SELECT COUNT(*) FROM duke_comun.sys.tables t JOIN duke_comun.sys.schemas s ON s.schema_id=t.schema_id
            WHERE s.name='dbo' AND t.name IN ('Invdbfinventarioinicial','Invdbfdetinventarioinicial')
                AND t.temporal_type=0 AND t.is_tracked_by_cdc=0 AND t.is_replicated=0;
            """) == 2, "TableEffectsChanged");
        var keys = (await connection.QueryAsync<string>("""
            SELECT t.name+':'+c.name FROM duke_comun.sys.tables t
            JOIN duke_comun.sys.indexes i ON i.object_id=t.object_id AND i.is_primary_key=1
            JOIN duke_comun.sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
            JOIN duke_comun.sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
            WHERE t.name IN ('Invdbfinventarioinicial','Invdbfdetinventarioinicial');
            """)).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        Require(keys.SequenceEqual(ExpectedPrimaryKeys.Order(StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase), "PrimaryKeysChanged");
        var actual = await connection.ExecuteScalarAsync<string>("SELECT definition FROM sys.sql_modules WHERE object_id=OBJECT_ID('dbo.pa_Inv_inventario_inicial');");
        using var evidence = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root, "specs", "migration", "evidence", "opening-dependencies-2026-10-18.json")));
        var expected = evidence.RootElement.GetProperty("databases").EnumerateArray().Single(db => db.GetProperty("database").GetString() == "duke")
            .GetProperty("modules").EnumerateArray().Single(module => module.GetProperty("name").GetString() == "pa_Inv_inventario_inicial").GetProperty("definition").GetString();
        Require(!string.IsNullOrEmpty(actual) && actual == expected, "ProcedureDefinitionChanged");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(actual!)));
    }

    private static async Task<Snapshot> ReadAsync(DbConnection connection, DbTransaction? transaction, string number)
    {
        using var rows = await connection.QueryMultipleAsync($"""
            SELECT * FROM {Header} WITH (UPDLOCK,HOLDLOCK) WHERE Numero=@Number;
            SELECT * FROM {Detail} WITH (UPDLOCK,HOLDLOCK) WHERE Numero=@Number;
            """, new { Number = number }, transaction, commandTimeout: 15);
        return new((await rows.ReadAsync()).Select(row => (IDictionary<string, object>)(object)row).ToArray(),
            (await rows.ReadAsync()).Select(row => (IDictionary<string, object>)(object)row).ToArray());
    }

    private static string ReadAuthorizedConnection(string root)
    {
        var configuration = new ConfigurationBuilder().AddJsonFile(Path.Combine(root, "src", "Presentation", "Api", "DukeERP.Api", "appsettings.Development.json"), false)
            .AddUserSecrets<Program>(optional: true).Build();
        using var lifetime = configuration as IDisposable;
        var source = configuration.GetConnectionString("Duke");
        Require(!string.IsNullOrWhiteSpace(source), "DevelopmentUnavailable");
        var builder = new SqlConnectionStringBuilder(source) { DataSource = ".", InitialCatalog = "duke", Pooling = false, ConnectTimeout = 10, ApplicationName = "DukeERP-QA-OpeningReference" };
        Require(!builder.IntegratedSecurity && !string.IsNullOrEmpty(builder.UserID) && !string.IsNullOrEmpty(builder.Password), "DevelopmentSqlCredentialsRequired");
        return builder.ConnectionString;
    }

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "DukeERP.slnx"))) return directory.FullName;
        throw new GuardFailure("RepositoryUnavailable");
    }
    private static string? Text(IDictionary<string, object> row, string name) => Convert.ToString(row.First(pair => pair.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value, CultureInfo.InvariantCulture);
    private static void Require([DoesNotReturnIf(false)] bool valid, string code) { if (!valid) throw new GuardFailure(code); }
    private sealed class GuardFailure(string code) : Exception(code);
    private sealed class Seed { public int Product { get; init; } public int Unit { get; init; } public int Warehouse { get; init; } public int Branch { get; init; } public int Actor { get; init; } }
    private sealed class LiveFactory(string connectionString) : ISqlConnectionFactory
    {
        public async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            var connection = new SqlConnection(connectionString);
            try { await connection.OpenAsync(cancellationToken); return connection; }
            catch { await connection.DisposeAsync(); throw; }
        }
    }
    private sealed class OpeningReferenceLiveFactAttribute : FactAttribute
    {
        public OpeningReferenceLiveFactAttribute()
        {
            if (Environment.GetEnvironmentVariable(EnableVariable) != "1") Skip = "Real committed opening-reference fixture test requires its separate explicit opt-in; default tests open no SQL connection.";
        }
    }
    private sealed record Snapshot(IReadOnlyList<IDictionary<string, object>> Headers, IReadOnlyList<IDictionary<string, object>> Lines)
    {
        internal Snapshot WithReference(string reference, int actor) => new(Headers.Select(row => (IDictionary<string, object>)row.ToDictionary(pair => pair.Key,
            pair => pair.Key.Equals("Refreg", StringComparison.OrdinalIgnoreCase) ? (object)reference : pair.Key.Equals("Codemp", StringComparison.OrdinalIgnoreCase) ? actor : pair.Value)).ToArray(), Lines);
        internal string Hash(bool ignoreModified = false)
        {
            string Canonical(IDictionary<string, object> row, bool header) => JsonSerializer.Serialize(row.Where(pair => !header || !ignoreModified || !ModifiedHeaderFields.Contains(pair.Key, StringComparer.OrdinalIgnoreCase))
                .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase).Select(pair => new[] { pair.Key.ToLowerInvariant(), Value(pair.Value) }));
            var value = JsonSerializer.Serialize(new { Headers = Headers.Select(row => Canonical(row, true)).Order(StringComparer.Ordinal), Lines = Lines.Select(row => Canonical(row, false)).Order(StringComparer.Ordinal) });
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
        }
        private static string? Value(object? value) => value switch
        {
            null or DBNull => null,
            DateTime date => "date:" + date.ToString("O", CultureInfo.InvariantCulture),
            decimal number => "decimal:" + number.ToString("G29", CultureInfo.InvariantCulture),
            byte[] bytes => "bytes:" + Convert.ToBase64String(bytes),
            _ => value.GetType().Name + ":" + Convert.ToString(value, CultureInfo.InvariantCulture)
        };
    }
}
