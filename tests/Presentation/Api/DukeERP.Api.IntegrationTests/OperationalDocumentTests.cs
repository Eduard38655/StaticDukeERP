using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.RegularExpressions;
using DukeERP.Api.Controllers;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.OperationalDocuments;
using DukeERP.Infrastructure.Modules.OperationalDocuments;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class OperationalDocumentTests
{
    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(1000001, 20)]
    public async Task InvalidPaginationNeverOpensSql(int page, int size)
    {
        var factory = new Database();
        var result = await new OperationalDocumentQueries(factory).GetAllAsync(OperationalDocumentKind.PurchaseOrder,
            new() { Page = page, PageSize = size });
        Assert.Equal("OperationalDocuments.InvalidFilter", result.Error.Code);
        Assert.Equal(0, factory.Opened);
    }

    [Fact]
    public async Task InvalidDatesAndSearchNeverOpenSql()
    {
        var factory = new Database();
        var service = new OperationalDocumentQueries(factory);
        foreach (var filter in new OperationalDocumentFilter[]
        {
            new() { Search = new string('x', 101) },
            new() { From = new(2026, 10, 18), To = new(2026, 10, 17) },
            new() { To = DateOnly.MaxValue },
            new() { From = DateOnly.MinValue }
        }) Assert.True((await service.GetAllAsync(OperationalDocumentKind.PurchaseOrder, filter)).IsFailure);
        Assert.Equal(0, factory.Opened);
    }

    [Theory]
    [InlineData(OperationalDocumentKind.PurchaseOrder, "")]
    [InlineData(OperationalDocumentKind.PurchaseReturn, "12345678901")]
    [InlineData(OperationalDocumentKind.CashReconciliation, "bad")]
    public async Task InvalidIdentityNeverOpensSql(OperationalDocumentKind kind, string number)
    {
        var factory = new Database();
        Assert.Equal("OperationalDocuments.InvalidNumber", (await new OperationalDocumentQueries(factory).GetByIdAsync(kind, number)).Error.Code);
        Assert.Equal(0, factory.Opened);
    }

    [Theory]
    [InlineData(0, "OperationalDocuments.NotFound")]
    [InlineData(2, "OperationalDocuments.AmbiguousNumber")]
    public async Task MissingOrDuplicateHeadersNeverLoadLines(int count, string expected)
    {
        var database = new Database();
        database.Results.Enqueue(Headers(count));
        var result = await new OperationalDocumentQueries(database).GetByIdAsync(OperationalDocumentKind.PurchaseReceipt, "D000000001");
        Assert.Equal(expected, result.Error.Code);
        Assert.Single(database.Commands);
        Assert.DoesNotContain("invdbfdetcompras", database.Commands[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task OpeningPreservesFourAndSixDecimalsAndNullTotalsWithMissingMaster()
    {
        var database = new Database();
        database.Results.Enqueue(Headers(1, opening: true));
        database.Results.Enqueue(Lines());
        database.Results.Enqueue(Headers(1, opening: true));
        var result = await new OperationalDocumentQueries(database).GetByIdAsync(OperationalDocumentKind.OpeningInventory, "0000000001");
        Assert.True(result.IsSuccess);
        var document = result.Value!;
        Assert.Null(document.Header.Total);
        Assert.Null(document.Header.CurrencyId);
        var line = Assert.Single(document.Lines);
        Assert.Equal(0.1234m, line.Quantity);
        Assert.Equal(1.123456m, line.UnitPrice);
        Assert.Equal(0.4321m, line.PreviousQuantity);
        Assert.Equal(1.2345m, line.ConversionFactor);
        Assert.Null(line.Amount);
        Assert.Equal("", line.Description);
        Assert.Null(line.UnitName);
        Assert.Contains(database.Commands, sql => sql.Contains("Duke_comun.dbo.Invdbfinventarioinicial", StringComparison.Ordinal));
        Assert.Contains(database.Commands, sql => sql.Contains("LEFT JOIN Duke_comun.dbo.InvdbfProductos", StringComparison.Ordinal));
        Assert.All(database.Commands, AssertReadOnly);
    }

    [Fact]
    public async Task ChangedHeaderIsRejectedAfterReadingLines()
    {
        var database = new Database();
        database.Results.Enqueue(Headers(1, opening: true));
        database.Results.Enqueue(Lines());
        database.Results.Enqueue(Headers(2, opening: true));
        var result = await new OperationalDocumentQueries(database).GetByIdAsync(OperationalDocumentKind.OpeningInventory, "0000000001");
        Assert.Equal("OperationalDocuments.ChangedDuringRead", result.Error.Code);
    }

    [Fact]
    public async Task EmptyPageKeepsCountAndParameterizesExactStatusAndLiteralSearch()
    {
        var database = new Database();
        var table = Headers(0);
        table.Columns.Add("TotalItems", typeof(int));
        var row = table.NewRow();
        row["TotalItems"] = 32;
        table.Rows.Add(row);
        database.Results.Enqueue(table);
        var result = await new OperationalDocumentQueries(database).GetAllAsync(OperationalDocumentKind.PurchaseReceipt,
            new() { Search = "[%_'", From = new(2026, 10, 1), To = new(2026, 10, 17), RawStatus = 37, Page = 9, PageSize = 4 });
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value!.Items);
        Assert.Equal(32, result.Value.TotalItems);
        Assert.Equal(8, result.Value.TotalPages);
        Assert.Equal(37, database.Parameters["RawStatus"]);
        Assert.Equal("%^[^%^_'%", database.Parameters["Search"]);
        Assert.Equal(new DateTime(2026, 10, 18), database.Parameters["ToExclusive"]);
        Assert.Equal(32, database.Parameters["Offset"]);
        AssertReadOnly(Assert.Single(database.Commands));
    }

    [Fact]
    public async Task HistoryPreservesSavedMoneyCurrencyAndUnknownStatus()
    {
        var database = new Database();
        var table = Headers(1);
        table.Columns.Add("TotalItems", typeof(int));
        table.Rows[0]["TotalItems"] = 1;
        database.Results.Enqueue(table);
        var result = await new OperationalDocumentQueries(database).GetAllAsync(OperationalDocumentKind.PurchaseReceipt, new());
        Assert.True(result.IsSuccess);
        var summary = Assert.Single(result.Value!.Items);
        Assert.Equal(123.45m, summary.Total);
        Assert.Equal(2, summary.CurrencyId);
        Assert.Equal(7, summary.RawStatus);
        Assert.Null(summary.PartyName);
    }

    [Fact]
    public async Task CashPreservesSavedDifferenceAndVoidedAssociatedDocument()
    {
        var table = Headers(1);
        foreach (var key in new[] { "shift", "openingCash", "declaredCash", "declaredChecks", "declaredCards", "deposits", "declaredOther", "dollars", "dollarRate", "dollarTotal", "systemCash", "systemChecks", "systemCards", "systemTransfers", "systemCredits", "systemOther", "sales", "difference", "count2000", "count1000", "count500", "count200", "count100", "count50", "count25", "count20", "count10", "count5", "count1" })
            table.Columns.Add(key, typeof(decimal));
        table.Rows[0]["Number"] = "1";
        table.Rows[0]["difference"] = -0.03m;
        table.Rows[0]["count2000"] = 3m;
        var lines = Lines();
        lines.Rows[0]["Date"] = new DateTime(2026, 10, 16);
        lines.Rows[0]["RawStatus"] = 1;
        lines.Rows[0]["Reference"] = "A000000001";
        lines.Rows[0]["Amount"] = 17.91m;
        var database = new Database();
        database.Results.Enqueue(table);
        database.Results.Enqueue(lines);
        database.Results.Enqueue(table.Copy());
        var result = await new OperationalDocumentQueries(database).GetByIdAsync(OperationalDocumentKind.CashReconciliation, "1");
        Assert.True(result.IsSuccess);
        Assert.Equal("-0.03", Assert.Single(result.Value!.Fields, field => field.Key == "difference").Value);
        Assert.Equal("3", Assert.Single(result.Value.Fields, field => field.Key == "count2000").Value);
        Assert.Equal(123.45m, result.Value.Header.Total);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(17.91m, line.Amount);
        Assert.Equal(1, line.RawStatus);
        Assert.Equal(new DateTime(2026, 10, 16), line.Date);
        Assert.All(database.Commands, AssertReadOnly);
    }

    [Theory]
    [InlineData(typeof(PurchasingController), "GetOrders", 12)]
    [InlineData(typeof(PurchasingController), "GetOrder", 12)]
    [InlineData(typeof(PurchasingController), "GetReceipts", 13)]
    [InlineData(typeof(PurchasingController), "GetReceipt", 13)]
    [InlineData(typeof(PurchasingController), "GetReturns", 14)]
    [InlineData(typeof(PurchasingController), "GetReturn", 14)]
    [InlineData(typeof(OpeningInventoryController), "GetAll", 15)]
    [InlineData(typeof(OpeningInventoryController), "GetById", 15)]
    [InlineData(typeof(CashReconciliationsController), "GetAll", 101)]
    [InlineData(typeof(CashReconciliationsController), "GetById", 101)]
    public void EachReadActionHasIndependentPermission(Type controller, string method, int permission)
    {
        var action = controller.GetMethod(method)!;
        Assert.Equal(permission, Assert.Single(action.GetCustomAttributes(typeof(RequireAccessAttribute), false).Cast<RequireAccessAttribute>()).Code);
        Assert.Single(action.GetCustomAttributes(typeof(HttpGetAttribute), false));
        Assert.Empty(action.GetCustomAttributes(typeof(HttpPostAttribute), false));
    }

    [OperationalSqlReadOnlyFact]
    public async Task VerifiedHeaderAndLineQueriesCompileWithoutReadingBusinessRows()
    {
        await using var connection = new SqlConnection(Environment.GetEnvironmentVariable("DUKEERP_OPERATIONAL_READONLY_CONNECTION"));
        await connection.OpenAsync();
        var sources = typeof(OperationalDocumentQueries).GetFields(BindingFlags.Static | BindingFlags.NonPublic)
            .Where(field => field.FieldType.Name == "Source").Select(field => field.GetValue(null)!);
        foreach (var source in sources)
        {
            var headerSql = (string)source.GetType().GetProperty("HeaderSql")!.GetValue(source)!;
            var linesSql = (string)source.GetType().GetProperty("LinesSql")!.GetValue(source)!;
            foreach (var sql in new[] { $"SELECT TOP (0) * FROM ({headerSql}) verified;",
                Regex.Replace(linesSql, @"\bWHERE\b", "WHERE 1 = 0 AND", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)) })
            {
                await using var command = new SqlCommand(sql, connection) { CommandTimeout = 15 };
                command.Parameters.AddWithValue("@Number", "0");
                await using var reader = await command.ExecuteReaderAsync();
                Assert.False(await reader.ReadAsync());
                Assert.True(reader.FieldCount > 0);
            }
        }
    }

    private sealed class OperationalSqlReadOnlyFactAttribute : FactAttribute
    {
        public OperationalSqlReadOnlyFactAttribute()
        {
            Skip = DevelopmentSqlReadOnlyTestSettings.GetSkipReason("DUKEERP_OPERATIONAL_READONLY_CONNECTION");
        }
    }

    private static void AssertReadOnly(string sql)
    {
        foreach (var word in new[] { "INSERT ", "UPDATE ", "DELETE ", "EXEC ", "CREATE ", "ALTER ", "DROP ", "INTO " })
            Assert.DoesNotContain(word, sql, StringComparison.OrdinalIgnoreCase);
    }

    private static DataTable Headers(int count, bool opening = false)
    {
        var table = new DataTable();
        foreach (var (name, type) in new (string, Type)[]
        {
            ("Number", typeof(string)), ("Date", typeof(DateTime)), ("Reference", typeof(string)), ("PartyName", typeof(string)),
            ("Total", typeof(decimal)), ("RawStatus", typeof(int)), ("BranchId", typeof(int)), ("WarehouseId", typeof(int)),
            ("CurrencyId", typeof(int)), ("processedAt", typeof(DateTime)), ("recordedTime", typeof(string)),
            ("accountingReference", typeof(string)), ("userId", typeof(int))
        }) table.Columns.Add(name, type);
        for (var i = 0; i < count; i++)
        {
            var row = table.NewRow();
            row["Number"] = opening ? "0000000001" : "D000000001";
            row["Date"] = new DateTime(2026, 10, 17);
            row["RawStatus"] = 7;
            row["BranchId"] = 1;
            if (!opening) { row["Total"] = 123.45m; row["CurrencyId"] = 2; }
            table.Rows.Add(row);
        }
        return table;
    }

    private static DataTable Lines()
    {
        var table = new DataTable();
        var columns = new (string, Type)[]
        {
            ("Position", typeof(int)), ("ProductId", typeof(int)), ("Description", typeof(string)), ("UnitName", typeof(string)),
            ("Quantity", typeof(decimal)), ("UnitPrice", typeof(decimal)), ("Discount", typeof(decimal)), ("Tax", typeof(decimal)),
            ("Amount", typeof(decimal)), ("PreviousQuantity", typeof(decimal)), ("Reference", typeof(string)),
            ("ConversionFactor", typeof(decimal)), ("PreviousConversionFactor", typeof(decimal)), ("Date", typeof(DateTime)), ("RawStatus", typeof(int))
        };
        foreach (var (name, type) in columns) table.Columns.Add(name, type);
        table.Rows.Add(1, 99, "", DBNull.Value, 0.1234m, 1.123456m, DBNull.Value, DBNull.Value,
            DBNull.Value, 0.4321m, DBNull.Value, 1.2345m, 2.3456m, DBNull.Value, DBNull.Value);
        return table;
    }

    private sealed class Database : ISqlConnectionFactory
    {
        public int Opened { get; private set; }
        public Queue<DataTable> Results { get; } = new();
        public List<string> Commands { get; } = [];
        public Dictionary<string, object?> Parameters { get; } = [];
        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            Opened++;
            return Task.FromResult<DbConnection>(new Connection(this));
        }
    }

    private sealed class Connection(Database database) : DbConnection
    {
        [AllowNull] public override string ConnectionString { get; set; } = "";
        public override string Database => "Memory";
        public override string DataSource => "Memory";
        public override string ServerVersion => "1";
        public override ConnectionState State => ConnectionState.Open;
        public override void Open() { }
        public override void Close() { }
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => new Command(this, database);
    }

    private sealed class Command(Connection connection, Database database) : DbCommand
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
        public override int ExecuteNonQuery() => throw new InvalidOperationException("Writes are prohibited.");
        public override object ExecuteScalar() => throw new NotSupportedException();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            database.Commands.Add(CommandText);
            foreach (DbParameter parameter in _parameters.Parameters) database.Parameters[parameter.ParameterName.TrimStart('@')] = parameter.Value;
            Assert.Equal(CommandType.Text, CommandType);
            return database.Results.Dequeue().CreateDataReader();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) _parameters.Dispose();
            base.Dispose(disposing);
        }
    }
}
