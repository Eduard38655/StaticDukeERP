using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Infrastructure.Modules.Accounting;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

// Opt-in SELECT-only checks of the actually verified L instance; no auth/API/SP/fixtures.
public sealed class AccountingReadSqlTests
{
    [AccountingReadOnlyFact]
    public async Task VerifiedLReadersCompileAndPreserveStoredDocumentCounts()
    {
        foreach (var database in new[] { "duke", "duke2" })
        {
            var factory = new Factory(database);
            var queries = new AccountingReadQueries(factory);
            var catalog = await queries.GetCatalogAsync(null, true);
            Assert.True(catalog.IsSuccess, "Catalog read failed; no business rows exported.");
            var types = await queries.GetEntryTypesAsync(true);
            Assert.True(types.IsSuccess || types.Error.Code == "Accounting.AmbiguousIdentity", "Unexpected type result.");
            await using var connection = await factory.OpenConnectionAsync();
            var latest = await connection.QuerySingleAsync<DateTime?>("SELECT MAX(fecreg) FROM dbo.condbfregistros;");
            var end = DateOnly.FromDateTime(latest ?? new DateTime(2026, 10, 31));
            var start = new DateOnly(end.Year, end.Month, 1);
            var history = await queries.GetHistoryAsync(new() { From = start, To = end, PageSize = 10 });
            Assert.True(history.IsSuccess, "History read failed; no business rows exported.");
            var expected = await connection.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM dbo.condbfregistros WHERE fecreg>=@From AND fecreg<@ToExclusive;",
                new { From = start.ToDateTime(TimeOnly.MinValue), ToExclusive = end.AddDays(1).ToDateTime(TimeOnly.MinValue) });
            Assert.True(history.Value!.TotalItems == expected, "History count differs from verified table count.");
            foreach (var header in history.Value.Items.Take(2))
            {
                var detail = await queries.GetDetailAsync(header.Number);
                Assert.True(detail.IsSuccess, "Saved detail could not be reconstructed.");
                var expectedLines = await connection.QuerySingleAsync<int>(
                    "SELECT COUNT(*) FROM dbo.condbfdetregistros WHERE numreg=@Number;", new { header.Number });
                Assert.True(detail.Value!.Lines.Count == expectedLines, "The reader lost or multiplied saved lines.");
            }
            var closes = await queries.GetClosesAsync(new());
            Assert.True(closes.IsSuccess, "Stored close read failed.");
            var expectedCloses = await connection.QuerySingleAsync<int>("SELECT COUNT(*) FROM dbo.condbfcierre_fiscal;");
            Assert.True(closes.Value!.TotalItems == expectedCloses, "Close count differs from stored rows.");
        }
    }

    private sealed class AccountingReadOnlyFactAttribute : FactAttribute
    {
        public AccountingReadOnlyFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("DUKEERP_ENABLE_ACCOUNTING_READONLY_TESTS") != "1")
                Skip = "Explicit opt-in required; default tests never open SQL.";
        }
    }

    private sealed class Factory(string database) : ISqlConnectionFactory
    {
        public async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "DukeERP.slnx"))) root = root.Parent;
            if (root is null) throw new InvalidOperationException("Repository root not found.");
            using var settings = JsonDocument.Parse(await File.ReadAllTextAsync(
                Path.Combine(root.FullName, "src/Presentation/Api/DukeERP.Api/appsettings.Development.json"), cancellationToken));
            var builder = new SqlConnectionStringBuilder(settings.RootElement.GetProperty("ConnectionStrings").GetProperty("Duke").GetString())
            {
                DataSource = ".", InitialCatalog = database, ConnectTimeout = 15,
                ApplicationName = "DukeERP Accounting SELECT Verification"
            };
            var connection = new SqlConnection(builder.ConnectionString);
            try
            {
                await connection.OpenAsync(cancellationToken);
                var identity = await connection.QuerySingleAsync<Identity>(
                    "SELECT CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) AS ServerName,DB_NAME() AS DatabaseName;");
                if (identity.ServerName != "L" || identity.DatabaseName != database) throw new InvalidOperationException("Verified target mismatch.");
                return new GuardedConnection(connection);
            }
            catch { await connection.DisposeAsync(); throw; }
        }
        private sealed record Identity(string ServerName, string DatabaseName);
    }

    internal sealed class GuardedConnection(SqlConnection inner) : DbConnection
    {
        internal SqlConnection Inner => inner;
        [AllowNull] public override string ConnectionString { get => ""; set => throw new NotSupportedException(); }
        public override string Database => inner.Database;
        public override string DataSource => inner.DataSource;
        public override string ServerVersion => inner.ServerVersion;
        public override ConnectionState State => inner.State;
        public override void Open() => throw new NotSupportedException();
        public override void Close() => inner.Close();
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
            new GuardedTransaction(this, inner.BeginTransaction(isolationLevel));
        protected override DbCommand CreateDbCommand() => new GuardedCommand(this, inner.CreateCommand());
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }

    private sealed class GuardedTransaction(GuardedConnection connection, SqlTransaction inner) : DbTransaction
    {
        internal SqlTransaction Inner => inner;
        public override IsolationLevel IsolationLevel => inner.IsolationLevel;
        protected override DbConnection DbConnection => connection;
        public override void Commit() => inner.Commit(); // releases a SELECT-only transaction
        public override void Rollback() => inner.Rollback();
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }

    private sealed class GuardedCommand(GuardedConnection connection, SqlCommand inner) : DbCommand
    {
        [AllowNull] public override string CommandText { get => inner.CommandText; set => inner.CommandText = value; }
        public override int CommandTimeout { get => inner.CommandTimeout; set => inner.CommandTimeout = value; }
        public override CommandType CommandType { get => inner.CommandType; set => inner.CommandType = value; }
        public override bool DesignTimeVisible { get => inner.DesignTimeVisible; set => inner.DesignTimeVisible = value; }
        public override UpdateRowSource UpdatedRowSource { get => inner.UpdatedRowSource; set => inner.UpdatedRowSource = value; }
        protected override DbConnection? DbConnection { get => connection; set { if (value != connection) throw new NotSupportedException(); } }
        protected override DbTransaction? DbTransaction
        {
            get;
            set
            {
                field = value;
                inner.Transaction = (value as GuardedTransaction)?.Inner;
            }
        }
        protected override DbParameterCollection DbParameterCollection => inner.Parameters;
        public override void Cancel() => inner.Cancel();
        public override void Prepare() => throw new NotSupportedException();
        protected override DbParameter CreateDbParameter() => inner.CreateParameter();
        public override int ExecuteNonQuery() => throw new InvalidOperationException("Mutation is prohibited.");
        public override object ExecuteScalar() => throw new InvalidOperationException("Use the guarded SELECT reader.");
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            if (CommandType != CommandType.Text || !Regex.IsMatch(CommandText, @"^\s*(SELECT|WITH)\b", RegexOptions.IgnoreCase)
                || Regex.IsMatch(CommandText, @"\b(INSERT|UPDATE|DELETE|MERGE|EXEC|EXECUTE|CREATE|ALTER|DROP|TRUNCATE|INTO|GRANT|REVOKE|DENY)\b", RegexOptions.IgnoreCase))
                throw new InvalidOperationException("Only audited SELECT statements are allowed.");
            return inner.ExecuteReader(behavior);
        }
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }
}
