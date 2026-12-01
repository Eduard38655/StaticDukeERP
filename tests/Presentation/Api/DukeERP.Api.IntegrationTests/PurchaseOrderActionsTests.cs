using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.PurchaseOrders;
using DukeERP.Infrastructure.Modules.PurchaseOrders;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class PurchaseOrderActionsTests
{
    private const string Number = "F000000001";

    [Fact]
    public async Task InvalidInputsNeverOpenSql()
    {
        var database = new MemoryDatabase();
        var actions = new PurchaseOrderActions(database);
        Assert.True((await actions.GetReviewStateAsync(" ")).IsFailure);
        Assert.True((await actions.CancelAsync(Number, new(), 17)).IsFailure);
        Assert.True((await actions.CancelAsync(Number, Input(new string('A', 64)), 0)).IsFailure);
        Assert.True((await actions.CancelAsync(Number, Input(new string('A', 64)) with { Reason = new string('x', 101) }, 17)).IsFailure);
        Assert.Equal(0, database.Opened);
    }

    [Theory]
    [InlineData(0, "PurchaseOrders.NotFound")]
    [InlineData(2, "PurchaseOrders.AmbiguousNumber")]
    public async Task MissingAndDuplicateHeadersNeverInvokeProcedure(int count, string expected)
    {
        var database = new MemoryDatabase { HeaderCount = count };
        var result = await new PurchaseOrderActions(database).CancelAsync(Number, Input(new string('A', 64)), 17);
        Assert.Equal(expected, result.Error.Code);
        Assert.Equal(0, database.ProcedureCalls);
        Assert.True(database.RolledBack);
        Assert.False(database.Committed);
    }

    [Theory]
    [InlineData("nulo", 1)]
    [InlineData("nulo", 5)]
    [InlineData("estord", 1)]
    [InlineData("numcom", "D000000001")]
    [InlineData("procesado", "D000000001")]
    [InlineData("canrec", 1)]
    public async Task ClosedLinkedAndReceivedOrdersAreRejectedBeforeProcedure(string field, object value)
    {
        var database = new MemoryDatabase(); database.Change(field, value);
        var actions = new PurchaseOrderActions(database);
        var review = (await actions.GetReviewStateAsync(Number)).Value!;
        Assert.False(review.CanCancel);
        Assert.Equal("PurchaseOrders.NotCancelable", (await actions.CancelAsync(Number, Input(review.Fingerprint), 17)).Error.Code);
        Assert.Equal(0, database.ProcedureCalls);
    }

    [Fact]
    public async Task UnknownReceivedQuantityDoesNotMeanZero()
    {
        var database = new MemoryDatabase(); database.Change("canrec", DBNull.Value);
        var state = (await new PurchaseOrderActions(database).GetReviewStateAsync(Number)).Value!;
        Assert.True(state.HasReceivedLines);
        Assert.False(state.CanCancel);
    }

    [Fact]
    public async Task CommercialChangesDetailChangesAndDifferentBranchRejectBeforeProcedure()
    {
        var database = new MemoryDatabase(); var actions = new PurchaseOrderActions(database);
        var review = (await actions.GetReviewStateAsync(Number)).Value!;
        Assert.Equal(64, review.Fingerprint.Length);
        Assert.Equal("PurchaseOrders.BranchChanged", (await actions.CancelAsync(Number, Input(review.Fingerprint) with { ExpectedBranchId = 2 }, 17)).Error.Code);
        database.Change("totord", 38.22m);
        Assert.Equal("PurchaseOrders.StaleReview", (await actions.CancelAsync(Number, Input(review.Fingerprint), 17)).Error.Code);
        database.Change("totord", 37.91m); database.Change("canord", 1.123456m);
        Assert.Equal("PurchaseOrders.StaleReview", (await actions.CancelAsync(Number, Input(review.Fingerprint), 17)).Error.Code);
        Assert.Equal(0, database.ProcedureCalls);
    }

    [Fact]
    public async Task SuccessUsesFiveVerifiedParametersAndTrustedActorAndCannotRepeat()
    {
        var database = new MemoryDatabase(); var actions = new PurchaseOrderActions(database);
        var review = (await actions.GetReviewStateAsync(Number)).Value!;
        var result = await actions.CancelAsync(Number, Input(review.Fingerprint), 17);
        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value!.RawStatus);
        Assert.False(result.Value.ReviewState.CanCancel);
        Assert.NotEqual(review.Fingerprint, result.Value.ReviewState.Fingerprint);
        Assert.True(database.Committed); Assert.False(database.RolledBack);
        Assert.Equal("dbo.pa_inv_ordenes_compras_cancelacion", database.ProcedureName);
        Assert.Equal(5, database.Parameters.Count);
        Assert.Equal(Number, database.Parameters["Numord"]);
        Assert.Equal("Prueba sintética", database.Parameters["Notcan"]);
        Assert.Equal(new DateTime(2026, 10, 18), database.Parameters["Feccan"]);
        Assert.Equal(17, database.Parameters["Usucan"]);
        Assert.Equal((byte)1, database.Parameters["Sucursal"]);
        Assert.Contains(database.TextCommands, sql => sql.Contains("UPDLOCK, HOLDLOCK", StringComparison.Ordinal));
        Assert.Contains(database.TextCommands, sql => sql.Contains("d WITH (HOLDLOCK)", StringComparison.Ordinal));
        Assert.Equal("PurchaseOrders.NotCancelable", (await actions.CancelAsync(Number, Input(review.Fingerprint), 17)).Error.Code);
        Assert.Equal(1, database.ProcedureCalls);
    }

    [Theory]
    [InlineData("reject", "PurchaseOrders.CancellationRejected")]
    [InlineData("technical", "PurchaseOrders.ProcedureFailed")]
    [InlineData("contradictory", "PurchaseOrders.ProcedureFailed")]
    [InlineData("twosuccess", "PurchaseOrders.ProcedureFailed")]
    [InlineData("nochange", "PurchaseOrders.InconsistentCancellation")]
    [InlineData("changedline", "PurchaseOrders.InconsistentCancellation")]
    [InlineData("wrongactor", "PurchaseOrders.InconsistentCancellation")]
    [InlineData("innerrollback", "PurchaseOrders.ProcedureFailed")]
    public async Task FailuresInconsistentPersistenceAndMultipleResultsNeverCommit(string behavior, string expected)
    {
        var database = new MemoryDatabase { Behavior = behavior }; var actions = new PurchaseOrderActions(database);
        var review = (await actions.GetReviewStateAsync(Number)).Value!;
        var result = await actions.CancelAsync(Number, Input(review.Fingerprint), 17);
        Assert.Equal(expected, result.Error.Code);
        Assert.DoesNotContain("SECRET", result.Error.Description, StringComparison.Ordinal);
        Assert.False(database.Committed);
        if (behavior != "innerrollback") Assert.True(database.RolledBack);
    }

    [Fact]
    public async Task UnexpectedProcedureExceptionRollsBack()
    {
        var database = new MemoryDatabase { Behavior = "throw" }; var actions = new PurchaseOrderActions(database);
        var review = (await actions.GetReviewStateAsync(Number)).Value!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => actions.CancelAsync(Number, Input(review.Fingerprint), 17));
        Assert.True(database.RolledBack); Assert.False(database.Committed);
    }

    private static CancelPurchaseOrderCommand Input(string fingerprint) => new()
    { Date = new(2026, 10, 18), Reason = "Prueba sintética", ExpectedFingerprint = fingerprint, ExpectedBranchId = 1 };

    private sealed class MemoryDatabase : ISqlConnectionFactory
    {
        public int HeaderCount { get; init; } = 1;
        public string Behavior { get; init; } = "success";
        public int Opened { get; private set; }
        public int ProcedureCalls { get; set; }
        public bool Committed { get; set; }
        public bool RolledBack { get; set; }
        public string? ProcedureName { get; set; }
        public Dictionary<string, object?> Parameters { get; } = [];
        public List<string> TextCommands { get; } = [];
        public DataTable Header { get; } = Table(["numord", "sucursal", "nulo", "estord", "numcom", "procesado", "totord", "feccan", "notcan", "usucan"],
            [Number, 1, 0, 0, "", "", 37.91m, new DateTime(1900, 1, 1), "", 0]);
        public DataTable Lines { get; } = Table(["numord", "codpro", "orden", "canrec", "canord"], [Number, 2, 1, 0m, 1m]);
        public void Change(string field, object value) => (Header.Columns.Contains(field) ? Header : Lines).Rows[0][field] = value;
        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        { Opened++; return Task.FromResult<DbConnection>(new MemoryConnection(this)); }
        public static DataTable Table(string[] names, object[] values)
        {
            var table = new DataTable();
            for (var i = 0; i < names.Length; i++) table.Columns.Add(names[i], values[i].GetType());
            table.Rows.Add(values); return table;
        }
    }
    private sealed class MemoryConnection(MemoryDatabase database) : DbConnection
    {
        public MemoryTransaction? Current { get; private set; }
        [AllowNull] public override string ConnectionString { get; set; } = "";
        public override string Database => "Memory";
        public override string DataSource => "Memory";
        public override string ServerVersion => "1";
        public override ConnectionState State => ConnectionState.Open;
        public override void Open() { }
        public override void Close() { }
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => Current = new MemoryTransaction(this, database);
        protected override DbCommand CreateDbCommand() => new MemoryCommand(this, database);
    }
    private sealed class MemoryTransaction(MemoryConnection connection, MemoryDatabase database) : DbTransaction
    {
        public bool Finished { get; set; }
        public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
        protected override DbConnection? DbConnection => Finished ? null : connection;
        public override void Commit() { database.Committed = true; Finished = true; }
        public override void Rollback() { database.RolledBack = true; Finished = true; }
    }
    private sealed class MemoryCommand(MemoryConnection connection, MemoryDatabase database) : DbCommand
    {
        private readonly SqlCommand holder = new();
        [AllowNull] public override string CommandText { get; set; } = "";
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; } = connection;
        protected override DbTransaction? DbTransaction { get; set; }
        protected override DbParameterCollection DbParameterCollection => holder.Parameters;
        public override void Cancel() { }
        public override void Prepare() { }
        protected override DbParameter CreateDbParameter() => new SqlParameter();
        public override int ExecuteNonQuery() => throw new NotSupportedException();
        public override object ExecuteScalar() => throw new NotSupportedException();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            if (CommandType == CommandType.Text)
            {
                database.TextCommands.Add(CommandText);
                var header = database.Header.Clone();
                for (var i = 0; i < database.HeaderCount; i++) header.ImportRow(database.Header.Rows[0]);
                return new DataTableReader([header, database.Lines.Copy()]);
            }
            database.ProcedureCalls++; database.ProcedureName = CommandText;
            Assert.Same(connection.Current, DbTransaction);
            foreach (DbParameter parameter in holder.Parameters) database.Parameters[parameter.ParameterName.TrimStart('@')] = parameter.Value;
            if (database.Behavior == "throw") throw new InvalidOperationException("Synthetic procedure failure");
            var outcome = MemoryDatabase.Table(["Retorno", "cErrorMessage"], [Number, ""]);
            if (database.Behavior == "reject")
            { outcome.Rows[0]["Retorno"] = ""; outcome.Rows[0]["cErrorMessage"] = "SECRET period details"; return outcome.CreateDataReader(); }
            if (database.Behavior == "technical")
            { outcome.Columns.Add("cErrorNumber", typeof(int)); outcome.Rows[0]["cErrorNumber"] = 50000; return outcome.CreateDataReader(); }
            if (database.Behavior == "innerrollback") { connection.Current!.Finished = true; return outcome.CreateDataReader(); }
            if (database.Behavior != "nochange")
            {
                database.Change("nulo", 1); database.Change("feccan", database.Parameters["Feccan"]!); database.Change("notcan", database.Parameters["Notcan"]!);
                database.Change("usucan", database.Behavior == "wrongactor" ? 999 : database.Parameters["Usucan"]!);
            }
            if (database.Behavior == "changedline") database.Change("canord", 99m);
            return database.Behavior switch
            {
                "contradictory" => new DataTableReader([outcome, MemoryDatabase.Table(["Retorno", "cErrorMessage"], ["", "SECRET rejection"])]),
                "twosuccess" => new DataTableReader([outcome, outcome.Copy()]),
                _ => outcome.CreateDataReader()
            };
        }
        protected override void Dispose(bool disposing) { if (disposing) holder.Dispose(); base.Dispose(disposing); }
    }
}
