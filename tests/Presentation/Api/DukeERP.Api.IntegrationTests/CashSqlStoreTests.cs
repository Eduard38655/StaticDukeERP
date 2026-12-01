using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.CashReconciliations;
using DukeERP.Infrastructure.Modules.CashReconciliations;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class CashSqlStoreTests
{
    private static readonly string[] Sources = ["duke.dbo.invdbfventas", "duke2.dbo.invdbfventas", "duke.dbo.cxcdbfingresos", "duke2.dbo.cxcdbfingresos"];
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SnapshotReadsEachSourceUnderTheCorrectTransactionAndLockMode(bool update)
    {
        var database = new Database();
        database.Results.Enqueue(Set(Header()));
        for (var i = 0; i < 4; i++) database.Results.Enqueue(Set(Member()));
        await using (var session = await new SqlCashCancellationStore(database).OpenAsync(update, default))
        {
            var snapshot = await session.ReadAsync(5, default);
            Assert.Single(snapshot.Headers);
            Assert.Equal(4, snapshot.Members.Count);
            await session.CommitAsync(default);
        }
        Assert.Equal(IsolationLevel.Serializable, database.Isolation);
        Assert.Equal(5, database.Commands.Count);
        Assert.All(database.Commands, command =>
        {
            Assert.Equal(CommandType.Text, command.Type);
            Assert.Contains("HOLDLOCK", command.Text, StringComparison.Ordinal);
            Assert.Equal(update, command.Text.Contains("UPDLOCK", StringComparison.Ordinal));
            Assert.Equal(5, command.Parameters["Number"].Value);
        });
        Assert.Equal(Sources,
            database.Commands.Skip(1).Select(command => command.Parameters["Source"].Value));
        Assert.Equal(1, database.Commits);
        Assert.Equal(0, database.Rollbacks);
        Assert.True(database.Closed);
    }

    [Fact]
    public async Task ReviewSessionCannotInvokeTheProcedureAndDisposalRollsBack()
    {
        var database = new Database();
        await using (var session = await new SqlCashCancellationStore(database).OpenAsync(false, default))
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.ExecuteAsync(5, Input(), 7, default));
        Assert.Empty(database.Commands);
        Assert.Equal(1, database.Rollbacks);
        Assert.True(database.Closed);
    }

    [Fact]
    public async Task ProcedureUsesExactTypedParametersWithoutSqlInterpolation()
    {
        var database = new Database();
        database.Results.Enqueue(Set(Return(5)));
        await using (var session = await new SqlCashCancellationStore(database).OpenAsync(true, default))
            Assert.True(await session.ExecuteAsync(5, Input(), 7, default));
        var command = Assert.Single(database.Commands);
        Assert.Equal(CommandType.StoredProcedure, command.Type);
        Assert.Equal("dbo.pa_inv_cuadre_caja_cancelacion", command.Text);
        Assert.Equal(4, command.Parameters.Count);
        Assert.Equal(5, command.Parameters["Numero_cuadre"].Value);
        Assert.Equal(7, command.Parameters["Codigo_usuario"].Value);
        Assert.Equal(new DateTime(2026, 10, 18), command.Parameters["Fecha_cancelacion"].Value);
        Assert.Equal("Motivo ' literal", command.Parameters["Nota_cancelacion"].Value);
        Assert.Equal(DbType.AnsiString, command.Parameters["Nota_cancelacion"].Type);
        Assert.Equal(100, command.Parameters["Nota_cancelacion"].Size);
        Assert.Equal(1, database.Rollbacks);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(6)]
    public async Task RejectedOrWrongReturnNeverConfirms(int returned)
    {
        var database = new Database();
        database.Results.Enqueue(Set(Return(returned)));
        await using var session = await new SqlCashCancellationStore(database).OpenAsync(true, default);
        Assert.False(await session.ExecuteAsync(5, Input(), 7, default));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LaterErrorOrDuplicateSuccessIsNotIgnored(bool error)
    {
        var database = new Database();
        database.Results.Enqueue(Set(Return(5), Return(error ? 0 : 5)));
        await using var session = await new SqlCashCancellationStore(database).OpenAsync(true, default);
        Assert.False(await session.ExecuteAsync(5, Input(), 7, default));
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(2, 2, false)]
    [InlineData(1, 0, false)]
    public async Task VerificationRequiresEveryOriginalIdentityToBeUniqueAndReopened(int count, int cleared, bool expected)
    {
        var database = new Database();
        var table = new DataTable();
        table.Columns.Add("Number", typeof(string)); table.Columns.Add("Matches", typeof(long)); table.Columns.Add("Cleared", typeof(long));
        table.Rows.Add("A000000001", (long)count, (long)cleared);
        database.Results.Enqueue(Set(table));
        await using var session = await new SqlCashCancellationStore(database).OpenAsync(true, default);
        var header = new CashCancellationHeader(5, new(2026, 10, 17), 1, 0, new(1900, 1, 1), 0, "", "{}");
        Assert.Equal(expected, await session.VerifyClearedAsync(new([header], [new("duke.dbo.invdbfventas", "A000000001", 1, 0)]), default));
        var captured = Assert.Single(database.Commands);
        Assert.Contains("faccer = 0", captured.Text, StringComparison.Ordinal);
        Assert.Equal(1, captured.Parameters["BranchId"].Value);
        Assert.Equal("A000000001", captured.Parameters["Numbers1"].Value);
    }

    private static CashCancelCommand Input() => new(new(2026, 10, 18), "Motivo ' literal", new string('0', 64), 1);
    private static DataSet Set(params DataTable[] tables) { var result = new DataSet(); foreach (var table in tables) result.Tables.Add(table); return result; }
    private static DataTable Return(int number) { var table = new DataTable(); table.Columns.Add("Retorno", typeof(int)); table.Rows.Add(number); return table; }
    private static DataTable Header()
    {
        var table = new DataTable();
        foreach (var (name, type) in new (string, Type)[] { ("Number", typeof(int)), ("Date", typeof(DateTime)), ("BranchId", typeof(int)),
            ("RawStatus", typeof(int)), ("CancellationDate", typeof(DateTime)), ("CanceledBy", typeof(int)),
            ("CancellationReason", typeof(string)), ("Snapshot", typeof(string)) }) table.Columns.Add(name, type);
        table.Rows.Add(5, new DateTime(2026, 10, 17), 1, 0, new DateTime(1900, 1, 1), 0, "", "{\"numcua\":5}");
        return table;
    }
    private static DataTable Member()
    {
        var table = new DataTable();
        table.Columns.Add("Source", typeof(string)); table.Columns.Add("Number", typeof(string));
        table.Columns.Add("BranchId", typeof(int)); table.Columns.Add("RawStatus", typeof(int));
        table.Columns.Add("IdentityCount", typeof(long));
        table.Rows.Add("Synthetic", "A000000001", 1, 0, 1L);
        return table;
    }

    private sealed record CapturedParameter(object? Value, DbType Type, int Size);
    private sealed record CapturedCommand(string Text, CommandType Type, IReadOnlyDictionary<string, CapturedParameter> Parameters);
    private sealed class Database : ISqlConnectionFactory
    {
        public Queue<DataSet> Results { get; } = new();
        public List<CapturedCommand> Commands { get; } = [];
        public IsolationLevel Isolation { get; set; }
        public int Commits { get; set; }
        public int Rollbacks { get; set; }
        public bool Closed { get; set; }
        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) => Task.FromResult<DbConnection>(new Connection(this));
    }
    private sealed class Connection(Database database) : DbConnection
    {
        [AllowNull] public override string ConnectionString { get; set; } = "";
        public override string Database => "Memory";
        public override string DataSource => "Memory";
        public override string ServerVersion => "1";
        public override ConnectionState State => database.Closed ? ConnectionState.Closed : ConnectionState.Open;
        public override void Open() { }
        public override void Close() { database.Closed = true; }
        protected override void Dispose(bool disposing) { Close(); base.Dispose(disposing); }
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) { database.Isolation = isolationLevel; return new Transaction(this, database); }
        protected override DbCommand CreateDbCommand() => new Command(this, database);
    }
    private sealed class Transaction(Connection connection, Database database) : DbTransaction
    {
        private bool completed;
        public override IsolationLevel IsolationLevel => IsolationLevel.Serializable;
        protected override DbConnection? DbConnection => completed ? null : connection;
        public override void Commit() { completed = true; database.Commits++; }
        public override void Rollback() { completed = true; database.Rollbacks++; }
    }
    private sealed class Command(Connection connection, Database database) : DbCommand
    {
        private readonly SqlCommand parameters = new();
        [AllowNull] public override string CommandText { get; set; } = "";
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; } = connection;
        protected override DbTransaction? DbTransaction { get; set; }
        protected override DbParameterCollection DbParameterCollection => parameters.Parameters;
        protected override DbParameter CreateDbParameter() => new SqlParameter();
        public override void Cancel() { }
        public override void Prepare() { }
        public override int ExecuteNonQuery() => throw new InvalidOperationException("Unexpected memory command");
        public override object ExecuteScalar() => throw new InvalidOperationException("Unexpected memory command");
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            Assert.NotNull(DbTransaction);
            database.Commands.Add(new(CommandText, CommandType, parameters.Parameters.Cast<DbParameter>().ToDictionary(
                item => item.ParameterName.TrimStart('@'), item => new CapturedParameter(item.Value, item.DbType, item.Size))));
            return database.Results.Dequeue().CreateDataReader();
        }
        protected override void Dispose(bool disposing) { if (disposing) parameters.Dispose(); base.Dispose(disposing); }
    }
}
