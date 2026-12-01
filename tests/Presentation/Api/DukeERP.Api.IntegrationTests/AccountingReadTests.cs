using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Infrastructure.Modules.Accounting;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class AccountingReadTests
{
    [Theory]
    [InlineData(0, 25)]
    [InlineData(1, 101)]
    [InlineData(1_000_001, 10)]
    public async Task InvalidHistoryPaginationNeverOpensSql(int page, int pageSize)
    {
        var db = new Database();
        var result = await new AccountingReadQueries(db).GetHistoryAsync(Filter() with { Page = page, PageSize = pageSize });
        Assert.Equal("Accounting.InvalidFilter", result.Error.Code);
        Assert.Equal(0, db.Opened);
    }

    [Theory]
    [InlineData("0001-01-01", "2026-10-31")]
    [InlineData("2026-11-01", "2026-10-31")]
    [InlineData("2025-01-01", "2026-10-31")]
    [InlineData("9999-12-01", "9999-12-31")]
    public async Task InvalidDatesNeverOpenSql(string from, string to)
    {
        var db = new Database();
        var result = await new AccountingReadQueries(db).GetHistoryAsync(Filter() with
        {
            From = DateOnly.ParseExact(from, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            To = DateOnly.ParseExact(to, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
        });
        Assert.Equal("Accounting.InvalidFilter", result.Error.Code);
        Assert.Equal(0, db.Opened);
    }

    [Fact]
    public async Task InvalidSearchStatusAndCloseYearNeverOpenSql()
    {
        var db = new Database(); var queries = new AccountingReadQueries(db);
        Assert.True((await queries.GetCatalogAsync(new string('x', 71), false)).IsFailure);
        Assert.True((await queries.GetHistoryAsync(Filter() with { Status = "anything" })).IsFailure);
        Assert.True((await queries.GetHistoryAsync(Filter() with { Number = new string('x', 11) })).IsFailure);
        Assert.True((await queries.GetClosesAsync(new() { Year = 0 })).IsFailure);
        Assert.True((await queries.GetClosesAsync(new() { PageSize = 101 })).IsFailure);
        Assert.Equal(0, db.Opened);
    }

    [Theory]
    [InlineData(0, "Accounting.NotFound")]
    [InlineData(2, "Accounting.AmbiguousIdentity")]
    public async Task MissingOrAmbiguousHeaderNeverLoadsDetails(int count, string code)
    {
        var db = new Database(); db.Results.Enqueue(HeaderTable(count));
        var result = await new AccountingReadQueries(db).GetDetailAsync("QA00000001");
        Assert.Equal(code, result.Error.Code);
        Assert.Single(db.Commands); Assert.False(db.Committed);
        Assert.Equal(IsolationLevel.Serializable, db.Isolation);
        AssertReadOnly(db);
    }

    [Fact]
    public async Task DetailPreservesAllLinesAndSavedAmountsDespiteMissingMasterAndMismatch()
    {
        var db = new Database(); db.Results.Enqueue(HeaderTable(1));
        var lines = LinesTable();
        lines.Rows.Add(10, 1, "1101", DBNull.Value, 1.25m, 0m, 0);
        lines.Rows.Add(11, 2, "1101", DBNull.Value, 2.50m, 0m, 0);
        db.Results.Enqueue(lines);
        var result = await new AccountingReadQueries(db).GetDetailAsync("QA00000001");
        Assert.True(result.IsSuccess);
        var detail = result.Value!;
        Assert.Equal(2, detail.Lines.Count);
        Assert.All(detail.Lines, line => Assert.Null(line.AccountDescription));
        Assert.Equal(100m, detail.Header.Debits);
        Assert.Equal(3.75m, detail.DetailDebits);
        Assert.Equal(0m, detail.DetailCredits);
        Assert.Equal(3, detail.Warnings.Count); // totals, unknown type, missing accounts
        Assert.True(db.Committed); AssertReadOnly(db);
    }

    [Fact]
    public async Task RepeatedLineIdsOrOrdersArePreservedAndWarned()
    {
        var db = new Database(); db.Results.Enqueue(HeaderTable(1));
        var lines = LinesTable();
        lines.Rows.Add(10, 1, "1101", "Synthetic", 50m, 50m, 1);
        lines.Rows.Add(10, 1, "1101", "Synthetic", 50m, 50m, 1);
        db.Results.Enqueue(lines);
        var detail = (await new AccountingReadQueries(db).GetDetailAsync("QA00000001")).Value!;
        Assert.Equal(2, detail.Lines.Count);
        Assert.Contains(detail.Warnings, warning => warning.Contains("repetidos", StringComparison.Ordinal));
        Assert.Equal(100m, detail.DetailCredits);
    }

    [Fact]
    public async Task EmptyPageKeepsTotalAndEscapesSearchAndIncludesWholeFinalDay()
    {
        var db = new Database(); db.Results.Enqueue(HistoryTable(false, 51, 0));
        var result = await new AccountingReadQueries(db).GetHistoryAsync(Filter() with
        {
            Number = "%_[", Reference = "^", Page = 9, PageSize = 25
        });
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value!.Items);
        Assert.Equal(51, result.Value.TotalItems);
        Assert.Equal(3, result.Value.TotalPages);
        Assert.Equal("%^%^_^[%", db.Parameters["Number"]);
        Assert.Equal("%^^%", db.Parameters["Reference"]);
        Assert.Equal(new DateTime(2026, 11, 1), db.Parameters["ToExclusive"]);
        AssertReadOnly(db);
    }

    [Fact]
    public async Task DuplicateHistoryIdentityIsRejectedWithoutCombiningDocuments()
    {
        var db = new Database(); db.Results.Enqueue(HistoryTable(true, 2, 2));
        var result = await new AccountingReadQueries(db).GetHistoryAsync(Filter());
        Assert.Equal("Accounting.AmbiguousIdentity", result.Error.Code);
    }

    [Fact]
    public async Task CatalogRetainsStoredInitialAmountsUnknownClassificationAndParent()
    {
        var db = new Database();
        var table = CatalogTable();
        table.Rows.Add("1101", "Synthetic", "11", 7m, 9m, 3m, 2, 1.25m, 0.99m, 5m, new DateTime(2026, 1, 1), 1);
        db.Results.Enqueue(table);
        var result = await new AccountingReadQueries(db).GetCatalogAsync("QA", true);
        var account = Assert.Single(result.Value!);
        Assert.Equal("11", account.ParentCode); Assert.Equal(7m, account.Type); Assert.Equal(9m, account.Nature);
        Assert.Equal(1.25m, account.InitialDebits); Assert.Equal(5m, account.RawStatus);
        AssertReadOnly(db);
    }

    [Fact]
    public async Task DuplicateCatalogOrTypeCodeIsRejected()
    {
        var db = new Database(); var catalog = CatalogTable();
        catalog.Rows.Add("1101", "Synthetic", "", 2m, 1m, 1m, 1, 0m, 0m, 0m, new DateTime(2026, 1, 1), 2);
        db.Results.Enqueue(catalog);
        Assert.Equal("Accounting.AmbiguousIdentity", (await new AccountingReadQueries(db).GetCatalogAsync(null, false)).Error.Code);
        var types = TypeTable(); types.Rows.Add("DG", "Synthetic", 0m, 1, DBNull.Value, DBNull.Value, 2);
        db.Results.Enqueue(types);
        Assert.Equal("Accounting.AmbiguousIdentity", (await new AccountingReadQueries(db).GetEntryTypesAsync(false)).Error.Code);
    }

    [Fact]
    public async Task TypesKeepNullableMetadataAndCurrentSequenceWithoutGeneratingOne()
    {
        var db = new Database(); var table = TypeTable();
        table.Rows.Add("DG", "Synthetic", 0m, 123, DBNull.Value, DBNull.Value, 1); db.Results.Enqueue(table);
        var type = Assert.Single((await new AccountingReadQueries(db).GetEntryTypesAsync(false)).Value!);
        Assert.Equal(123, type.LastSequence); Assert.Null(type.Version); Assert.Null(type.DisplayOrder);
        AssertReadOnly(db);
    }

    [Fact]
    public async Task EmptyFiscalPageKeepsCountAndValidatesYearParameter()
    {
        var db = new Database(); var table = Table(("Id", typeof(int)), ("TotalItems", typeof(int)));
        table.Rows.Add(DBNull.Value, 26); db.Results.Enqueue(table);
        var result = await new AccountingReadQueries(db).GetClosesAsync(new() { Year = 2026, Page = 3, PageSize = 10 });
        Assert.Empty(result.Value!.Items); Assert.Equal(26, result.Value.TotalItems); Assert.Equal(3, result.Value.TotalPages);
        Assert.Equal(2026, db.Parameters["Year"]); AssertReadOnly(db);
    }

    [Theory]
    [InlineData("")]
    [InlineData("           ")]
    [InlineData("ABCDEFGHIJK")]
    public async Task InvalidNumberNeverOpensSql(string number)
    {
        var db = new Database();
        Assert.Equal("Accounting.InvalidNumber", (await new AccountingReadQueries(db).GetDetailAsync(number)).Error.Code);
        Assert.Equal(0, db.Opened);
    }

    private static AccountingHistoryFilter Filter() => new() { From = new(2026, 10, 1), To = new(2026, 10, 31) };
    private static DataTable Table(params (string Name, Type Type)[] columns)
    {
        var table = new DataTable(); foreach (var (name, type) in columns) table.Columns.Add(name, type); return table;
    }
    private static DataTable HeaderTable(int count)
    {
        var table = Table(("Number", typeof(string)), ("Date", typeof(DateTime)), ("Reference", typeof(string)),
            ("Type", typeof(string)), ("Concept", typeof(string)), ("Debits", typeof(decimal)), ("Credits", typeof(decimal)),
            ("RawCancellationStatus", typeof(int)), ("RawPostingStatus", typeof(int)), ("Concept2", typeof(string)),
            ("Concept3", typeof(string)), ("Ncf", typeof(string)), ("UserId", typeof(int)), ("CreatedAt", typeof(DateTime)),
            ("CancelledAt", typeof(DateTime)), ("CancelledBy", typeof(int)), ("CancellationReason", typeof(string)),
            ("TypeDescription", typeof(string)), ("TypeMatches", typeof(int)));
        for (var i = 0; i < count; i++) table.Rows.Add("QA00000001", new DateTime(2026, 10, 1), "QA", "DG", "Synthetic",
            100m, 100m, 0, 0, DBNull.Value, DBNull.Value, "", 7, DBNull.Value, new DateTime(1900, 1, 1), 0, "", DBNull.Value, 0);
        return table;
    }
    private static DataTable LinesTable() => Table(("Id", typeof(int)), ("Order", typeof(int)),
        ("AccountCode", typeof(string)), ("AccountDescription", typeof(string)), ("Debit", typeof(decimal)),
        ("Credit", typeof(decimal)), ("AccountMatches", typeof(int)));
    private static DataTable HistoryTable(bool document, int total, int matches)
    {
        var table = Table(("Number", typeof(string)), ("Date", typeof(DateTime)), ("Reference", typeof(string)),
            ("Type", typeof(string)), ("Concept", typeof(string)), ("Debits", typeof(decimal)), ("Credits", typeof(decimal)),
            ("RawCancellationStatus", typeof(int)), ("RawPostingStatus", typeof(int)), ("IdentityCount", typeof(int)), ("TotalItems", typeof(int)));
        if (document) table.Rows.Add("QA00000001", new DateTime(2026, 10, 1), "", "DG", "Synthetic", 1m, 1m, 0, 0, matches, total);
        else { var row = table.NewRow(); row["TotalItems"] = total; table.Rows.Add(row); }
        return table;
    }
    private static DataTable CatalogTable() => Table(("Code", typeof(string)), ("Description", typeof(string)),
        ("ParentCode", typeof(string)), ("Type", typeof(decimal)), ("Nature", typeof(decimal)), ("Group", typeof(decimal)),
        ("Level", typeof(int)), ("InitialDebits", typeof(decimal)), ("InitialCredits", typeof(decimal)),
        ("RawStatus", typeof(decimal)), ("CreatedAt", typeof(DateTime)), ("IdentityCount", typeof(int)));
    private static DataTable TypeTable() => Table(("Code", typeof(string)), ("Description", typeof(string)),
        ("RawStatus", typeof(decimal)), ("LastSequence", typeof(int)), ("Version", typeof(int)), ("DisplayOrder", typeof(int)), ("IdentityCount", typeof(int)));

    private static void AssertReadOnly(Database db)
    {
        foreach (var sql in db.Commands)
        foreach (var word in new[] { "INSERT ", "UPDATE ", "DELETE ", "EXEC ", "CREATE ", "ALTER ", "DROP ", "INTO " })
            Assert.DoesNotContain(word, sql, StringComparison.OrdinalIgnoreCase);
    }
    internal sealed class Database : ISqlConnectionFactory
    {
        public int Opened { get; private set; }
        public bool Committed { get; set; }
        public IsolationLevel Isolation { get; set; }
        public Queue<DataTable> Results { get; } = new();
        public List<string> Commands { get; } = [];
        public Dictionary<string, object?> Parameters { get; } = [];
        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        { Opened++; return Task.FromResult<DbConnection>(new Connection(this)); }
    }
    private sealed class Connection(Database db) : DbConnection
    {
        [AllowNull] public override string ConnectionString { get; set; } = "";
        public override string Database => "Memory";
        public override string DataSource => "Memory";
        public override string ServerVersion => "1";
        public override ConnectionState State => ConnectionState.Open;
        public override void Open() { }
        public override void Close() { }
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
        { db.Isolation = isolationLevel; return new Transaction(this, db, isolationLevel); }
        protected override DbCommand CreateDbCommand() => new Command(this, db);
    }
    private sealed class Transaction(Connection connection, Database db, IsolationLevel isolation) : DbTransaction
    {
        public override IsolationLevel IsolationLevel => isolation;
        protected override DbConnection DbConnection => connection;
        public override void Commit() => db.Committed = true;
        public override void Rollback() { }
    }
    private sealed class Command(Connection connection, Database db) : DbCommand
    {
        private readonly SqlCommand _parameters = new();
        [AllowNull] public override string CommandText { get; set; } = "";
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; } = connection;
        protected override DbTransaction? DbTransaction { get; set; }
        protected override DbParameterCollection DbParameterCollection => _parameters.Parameters;
        public override void Cancel() { }
        public override void Prepare() { }
        protected override DbParameter CreateDbParameter() => new SqlParameter();
        public override int ExecuteNonQuery() => throw new InvalidOperationException("Writes forbidden.");
        public override object ExecuteScalar() => throw new NotSupportedException();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            Assert.Equal(CommandType.Text, CommandType); db.Commands.Add(CommandText);
            foreach (DbParameter parameter in _parameters.Parameters) db.Parameters[parameter.ParameterName.TrimStart('@')] = parameter.Value;
            return db.Results.Dequeue().CreateDataReader();
        }
        protected override void Dispose(bool disposing)
        { if (disposing) _parameters.Dispose(); base.Dispose(disposing); }
    }
}
