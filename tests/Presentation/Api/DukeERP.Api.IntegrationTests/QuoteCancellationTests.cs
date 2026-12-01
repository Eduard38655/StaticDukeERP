using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.Quotes;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.Quotes;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class QuoteCancellationTests
{
    private const string Number = "E000000001";

    [Theory]
    [InlineData(false, 0, "", "Quote.NotFound")]
    [InlineData(true, 1, "", "Quote.NotEditable")]
    [InlineData(true, 0, "A000000001", "Quote.NotEditable")]
    public async Task MissingAndTerminalStatesAreCheckedUnderLockWithoutCallingProcedure(bool exists, int canceled, string invoice, string error)
    {
        using var database = new MemoryDatabase { Exists = exists, Canceled = canceled, Invoice = invoice };
        var result = await Service(database).CancelAsync(Number, new() { Reason = "Test" });
        Assert.Equal(error, result.Error.Code);
        Assert.Equal(["acquire", "state", "release"], database.Events);
        Assert.Equal(0, database.ProcedureCalls);
        Assert.Equal(1, database.Gate.CurrentCount);
    }

    [Fact]
    public async Task SuccessReleasesLockBeforeReloadAndKeepsExistingProcedureContract()
    {
        using var database = new MemoryDatabase();
        var result = await Service(database).CancelAsync(" e000000001 ", new() { Reason = " Test " });
        Assert.True(result.IsSuccess);
        Assert.Equal(Number, result.Value!.Number);
        Assert.Equal(["acquire", "state", "procedure", "release", "header", "lines"], database.Events);
        Assert.Equal(1, database.ProcedureCalls);
        Assert.Equal(1, database.Gate.CurrentCount);
    }

    [Fact]
    public async Task ProcedureRejectionReleasesLockAndPreservesLegacyError()
    {
        using var database = new MemoryDatabase { RejectProcedure = true };
        var result = await Service(database).CancelAsync(Number, new() { Reason = "Test" });
        Assert.Equal("Quote.ProcedureFailed", result.Error.Code);
        Assert.Contains("Closed period", result.Error.Description, StringComparison.Ordinal);
        Assert.Equal(["acquire", "state", "procedure", "release"], database.Events);
        Assert.Equal(1, database.Gate.CurrentCount);
    }

    [Theory]
    [InlineData("state")]
    [InlineData("procedure")]
    public async Task ReadAndProcedureExceptionsStillReleaseLock(string failingStep)
    {
        using var database = new MemoryDatabase { FailingStep = failingStep };
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(database).CancelAsync(Number, new() { Reason = "Test" }));
        Assert.Equal("release", database.Events[^1]);
        Assert.Equal(1, database.Gate.CurrentCount);
    }

    [Fact]
    public async Task RequestCancellationDoesNotCancelLockRelease()
    {
        using var cancellation = new CancellationTokenSource();
        using var database = new MemoryDatabase { CancelRequest = cancellation };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service(database).CancelAsync(Number, new() { Reason = "Test" }, cancellation.Token));
        Assert.Equal("release", database.Events[^1]);
        Assert.False(database.ReleaseTokenCanBeCanceled);
        Assert.Equal(1, database.Gate.CurrentCount);
    }

    [Fact]
    public async Task ConcurrentUpdateWaitsForCancellationAndCannotReopenCanceledDocument()
    {
        using var database = new MemoryDatabase { PauseProcedure = true };
        var cancel = Service(database).CancelAsync(Number, new() { Reason = "Test" });
        await database.ProcedureEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var update = Service(database).UpdateAsync(Number, new()
        {
            CustomerId = 1, ConditionId = 1, Lines = [new() { ProductId = 1, Quantity = 1, UnitPrice = 1 }]
        });
        Assert.False(update.IsCompleted);
        Assert.Equal(1, database.StateReads);
        database.ContinueProcedure.SetResult();
        Assert.True((await cancel).IsSuccess);
        Assert.Equal("Quote.NotEditable", (await update).Error.Code);
        Assert.Equal(1, database.ProcedureCalls);
        Assert.Equal(2, database.StateReads);
        Assert.Equal(1, database.Canceled);
        Assert.Equal(1, database.Gate.CurrentCount);
    }

    private static QuoteService Service(MemoryDatabase database) => new(database, new Context());

    private sealed class Context : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("7", "1", "TEST", null, true));
    }

    // The real service and Dapper execute only against this in-memory ADO.NET boundary.
    private sealed class MemoryDatabase : ISqlConnectionFactory, IDisposable
    {
        internal readonly SemaphoreSlim Gate = new(1);
        public List<string> Events { get; } = [];
        public TaskCompletionSource ProcedureEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ContinueProcedure { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Exists { get; init; } = true;
        public int Canceled { get; set; }
        public string Invoice { get; init; } = "";
        public bool RejectProcedure { get; init; }
        public string FailingStep { get; init; } = "";
        public bool PauseProcedure { get; init; }
        public CancellationTokenSource? CancelRequest { get; init; }
        public int ProcedureCalls { get; private set; }
        public int StateReads { get; private set; }
        public bool ReleaseTokenCanBeCanceled { get; set; }

        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<DbConnection>(new Connection(this));
        public void Dispose() => Gate.Dispose();

        public async Task<DbDataReader> ReadAsync(Command command, CancellationToken cancellationToken)
        {
            var sql = command.CommandText;
            if (sql.Contains("AS Cancelled", StringComparison.Ordinal))
            {
                Assert.True(command.ConnectionValue.HoldsLock);
                Events.Add("state");
                StateReads++;
                if (FailingStep == "state") throw new InvalidOperationException("State read failed");
                return Table(new { Cancelled = Canceled, InvoiceNumber = Invoice }, Exists ? 1 : 0);
            }
            if (sql == "dbo.pa_inv_cotizaciones_cancelacion")
            {
                Assert.True(command.ConnectionValue.HoldsLock);
                Assert.Equal(CommandType.StoredProcedure, command.CommandType);
                Assert.Equal(Number, command.Parameters["Numcot"].Value);
                Assert.Equal("Test", command.Parameters["Notcan"].Value);
                Assert.Equal(7, command.Parameters["Usucan"].Value);
                Assert.Equal((byte)1, command.Parameters["Sucursal"].Value);
                Assert.Equal(DateTime.Today, command.Parameters["Feccan"].Value);
                Events.Add("procedure");
                ProcedureCalls++;
                ProcedureEntered.TrySetResult();
                if (PauseProcedure) await ContinueProcedure.Task.WaitAsync(cancellationToken);
                if (FailingStep == "procedure") throw new InvalidOperationException("Procedure failed");
                CancelRequest?.Cancel();
                cancellationToken.ThrowIfCancellationRequested();
                if (RejectProcedure) return Table(new { Retorno = "", CErrorMessage = "Closed period" });
                Canceled = 1;
                return Table(new { Retorno = Number });
            }
            if (sql.Contains("FROM dbo.invdbfcotizaciones AS q", StringComparison.Ordinal))
            {
                Assert.False(command.ConnectionValue.HoldsLock);
                Events.Add("header");
                return Table(new { Number, Status = "Anulada", IsEditable = false });
            }
            if (sql.Contains("FROM dbo.invdbfdetcotizaciones AS d", StringComparison.Ordinal))
            {
                Events.Add("lines");
                return Table(new { Order = 1 }, 0);
            }
            throw new InvalidOperationException($"Unexpected query: {sql}");
        }

        private static DataTableReader Table<T>(T row, int count = 1) where T : notnull
        {
            var table = new DataTable();
            var properties = typeof(T).GetProperties();
            foreach (var property in properties) table.Columns.Add(property.Name, property.PropertyType);
            for (var index = 0; index < count; index++) table.Rows.Add(properties.Select(property => property.GetValue(row)).ToArray());
            return table.CreateDataReader();
        }
    }

    private sealed class Connection(MemoryDatabase database) : DbConnection
    {
        internal bool HoldsLock { get; private set; }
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

        internal async Task<int> AcquireAsync(Command command, CancellationToken cancellationToken)
        {
            Assert.Equal("DukeERP:invdbfcotizaciones:write", command.Parameters["Resource"].Value);
            Assert.Contains("N'Session'", command.CommandText, StringComparison.Ordinal);
            await database.Gate.WaitAsync(cancellationToken);
            HoldsLock = true;
            database.Events.Add("acquire");
            return 0;
        }

        internal void Release(Command command, CancellationToken cancellationToken)
        {
            Assert.Equal("DukeERP:invdbfcotizaciones:write", command.Parameters["Resource"].Value);
            Assert.Contains("N'Session'", command.CommandText, StringComparison.Ordinal);
            Assert.True(HoldsLock);
            database.ReleaseTokenCanBeCanceled = cancellationToken.CanBeCanceled;
            HoldsLock = false;
            database.Events.Add("release");
            database.Gate.Release();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && HoldsLock) { HoldsLock = false; database.Gate.Release(); }
            base.Dispose(disposing);
        }
    }

    private sealed class Command(Connection connection, MemoryDatabase database) : DbCommand
    {
        private readonly SqlCommand parameters = new();
        internal Connection ConnectionValue => connection;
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
        public override object ExecuteScalar() => throw new NotSupportedException();
        public override async Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken) =>
            CommandText.Contains("sp_getapplock", StringComparison.Ordinal)
                ? await connection.AcquireAsync(this, cancellationToken) : throw new NotSupportedException();
        public override int ExecuteNonQuery() => throw new NotSupportedException();
        public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
        {
            Assert.Contains("sp_releaseapplock", CommandText, StringComparison.Ordinal);
            connection.Release(this, cancellationToken);
            return Task.FromResult(0);
        }
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
        protected override Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken) =>
            database.ReadAsync(this, cancellationToken);
        protected override void Dispose(bool disposing) { if (disposing) parameters.Dispose(); base.Dispose(disposing); }
    }
}
