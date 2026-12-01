using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.PreInvoices;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.PreInvoices;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class PreInvoiceWebTrackingTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreationCommitsDocumentAndOnlyWebAddsTrackingInTheSameTransaction(bool fromWeb)
    {
        var database = new MemoryDatabase();
        var service = new PreInvoiceService(database, new Context("7"));

        var result = fromWeb ? await service.CreateFromWebAsync(Command()) : await service.CreateAsync(Command());

        Assert.True(result.IsSuccess, result.Error.Description);
        Assert.Equal(42, result.Value!.Number);
        Assert.Equal(100m, result.Value.Total);
        Assert.Equal([41, 42], database.DocumentNumbers);
        Assert.Equal(1, database.DetailCount);
        Assert.Equal(1, database.Commits);
        Assert.Equal(fromWeb ? 1 : 0, database.TrackingChecks);
        if (fromWeb)
        {
            var tracking = Assert.Single(database.Tracking);
            Assert.Equal(42, tracking.Number);
            Assert.Equal(7, tracking.User);
            Assert.Equal("MemoryCompany", tracking.Company);
        }
        else
        {
            Assert.Empty(database.Tracking);
        }
    }

    [Fact]
    public async Task MissingTrackingTableRejectsWebCreationBeforeAnyCommercialWrite()
    {
        var database = new MemoryDatabase { HasTrackingTable = false };
        var result = await new PreInvoiceService(database, new Context("7")).CreateFromWebAsync(Command());

        Assert.Equal(PreInvoiceErrors.WebTrackingUnavailable, result.Error);
        Assert.Equal([41], database.DocumentNumbers);
        Assert.Equal(0, database.DetailCount);
        Assert.Empty(database.Tracking);
        Assert.Equal(0, database.Commits);
        Assert.Equal(1, database.Rollbacks);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DetailOrTrackingFailureRollsBackTheWholeWebCreation(bool failTracking)
    {
        var database = new MemoryDatabase { FailTracking = failTracking, FailDetail = !failTracking };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new PreInvoiceService(database, new Context("7")).CreateFromWebAsync(Command()));

        Assert.Equal([41], database.DocumentNumbers);
        Assert.Equal(0, database.DetailCount);
        Assert.Empty(database.Tracking);
        Assert.Equal(0, database.Commits);
        Assert.Equal(1, database.Rollbacks);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("invalid")]
    public async Task InvalidCreatorDoesNotOpenAConnection(string user)
    {
        var database = new MemoryDatabase();
        var result = await new PreInvoiceService(database, new Context(user)).CreateFromWebAsync(Command());

        Assert.Equal(PreInvoiceErrors.InvalidCreator, result.Error);
        Assert.Equal(0, database.Connections);
    }

    [Fact]
    public async Task OriginalCreationDoesNotRequireTheWebTrackingTable()
    {
        var database = new MemoryDatabase { HasTrackingTable = false, FailTracking = true };
        var result = await new PreInvoiceService(database, new Context("7")).CreateAsync(Command());

        Assert.True(result.IsSuccess);
        Assert.Equal(0, database.TrackingChecks);
        Assert.Empty(database.Tracking);
        Assert.Equal(1, database.Commits);
    }

    [Fact]
    public async Task ValidationFailureWritesNeitherDocumentNorTracking()
    {
        var database = new MemoryDatabase();
        var result = await new PreInvoiceService(database, new Context("7")).CreateFromWebAsync(Command() with { Lines = [] });

        Assert.Equal(PreInvoiceErrors.LinesRequired, result.Error);
        Assert.Equal(0, database.Connections);
        Assert.Empty(database.Tracking);
    }

    [Fact]
    public async Task ReusedCommercialNumberRetainsSeparateCreationEvents()
    {
        var database = new MemoryDatabase();
        var first = await new PreInvoiceService(database, new Context("7")).CreateFromWebAsync(Command());
        Assert.True(first.IsSuccess);
        database.DocumentNumbers.Remove(first.Value!.Number);

        var second = await new PreInvoiceService(database, new Context("19")).CreateFromWebAsync(Command());

        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value.Number, second.Value!.Number);
        Assert.Equal([7, 19], database.Tracking.Select(item => item.User));
        Assert.All(database.Tracking, item => Assert.Equal(42, item.Number));
    }

    private static CreatePreInvoiceCommand Command() => new()
    {
        VehicleId = 1,
        CurrentMileage = 10000,
        ChangeIntervalCode = 3,
        ChangeTimeCode = 3,
        Lines = [new() { ProductId = 1, Quantity = 1, UnitPrice = 100 }]
    };

    private sealed class Context(string user) : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new(user, "1", "TEST", "1", true));
    }

    // Runs the real Dapper/service code against a transactional boundary, without business SQL writes.
    private sealed class MemoryDatabase : ISqlConnectionFactory
    {
        public bool HasTrackingTable { get; init; } = true;
        public bool FailTracking { get; init; }
        public bool FailDetail { get; init; }
        public List<int> DocumentNumbers { get; } = [41];
        public List<TrackingRow> Tracking { get; } = [];
        public int Connections { get; private set; }
        public int TrackingChecks { get; set; }
        public int DetailCount { get; set; }
        public int Commits { get; set; }
        public int Rollbacks { get; set; }

        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            Connections++;
            return Task.FromResult<DbConnection>(new Connection(this));
        }
    }

    private sealed record TrackingRow(string Company, int Number, int User);

    private sealed class Connection(MemoryDatabase database) : DbConnection
    {
        internal MemoryDatabase Store => database;
        internal Transaction? ActiveTransaction { get; private set; }
        [AllowNull] public override string ConnectionString { get; set; } = "";
        public override string Database => "MemoryCompany";
        public override string DataSource => "Memory";
        public override string ServerVersion => "1";
        public override ConnectionState State => ConnectionState.Open;
        public override void Open() { }
        public override void Close() { }
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => ActiveTransaction = new Transaction(this);
        protected override DbCommand CreateDbCommand() => new CommandAdapter(this);
    }

    private sealed class Transaction(Connection connection) : DbTransaction
    {
        public int? PendingNumber { get; set; }
        public int PendingDetails { get; set; }
        public TrackingRow? PendingTracking { get; set; }
        public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
        protected override DbConnection DbConnection => connection;
        public override void Commit()
        {
            if (PendingNumber is int number) connection.Store.DocumentNumbers.Add(number);
            connection.Store.DetailCount += PendingDetails;
            if (PendingTracking is not null) connection.Store.Tracking.Add(PendingTracking);
            connection.Store.Commits++;
        }
        public override void Rollback() => connection.Store.Rollbacks++;
    }

    private sealed class CommandAdapter(Connection connection) : DbCommand
    {
        private readonly SqlCommand parameterStorage = new();
        [AllowNull] public override string CommandText { get; set; } = "";
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; } = connection;
        protected override DbTransaction? DbTransaction { get; set; }
        protected override DbParameterCollection DbParameterCollection => parameterStorage.Parameters;
        protected override DbParameter CreateDbParameter() => new SqlParameter();
        public override void Cancel() { }
        public override void Prepare() { }

        public override object ExecuteScalar()
        {
            EnsureTransaction();
            if (CommandText.Contains("OBJECT_ID", StringComparison.Ordinal))
            {
                connection.Store.TrackingChecks++;
                return connection.Store.HasTrackingTable ? 1 : 0;
            }
            if (CommandText.Contains("sp_getapplock", StringComparison.Ordinal)) return 0;
            if (CommandText.Contains("MAX(numfac)", StringComparison.Ordinal)) return connection.Store.DocumentNumbers.Max() + 1;
            throw new InvalidOperationException($"Unexpected scalar: {CommandText}");
        }

        public override int ExecuteNonQuery()
        {
            var transaction = EnsureTransaction();
            if (CommandText.Contains("INSERT INTO dbo.invdbfprefactura", StringComparison.Ordinal))
                transaction.PendingNumber = (int)Parameters["Number"].Value!;
            else if (CommandText.Contains("INSERT INTO dbo.invdbfdetprefactura", StringComparison.Ordinal))
            {
                if (connection.Store.FailDetail) throw new InvalidOperationException("Detail insert failed");
                transaction.PendingDetails++;
            }
            else if (CommandText.Contains("INSERT INTO dbo.PrefacturasWeb", StringComparison.Ordinal))
            {
                if (connection.Store.FailTracking) throw new InvalidOperationException("Tracking insert failed");
                Assert.Contains("DB_NAME()", CommandText, StringComparison.Ordinal);
                Assert.Equal(2, Parameters.Count);
                transaction.PendingTracking = new(connection.Database, (int)Parameters["Number"].Value!, (int)Parameters["UserId"].Value!);
            }
            else throw new InvalidOperationException($"Unexpected mutation: {CommandText}");
            return 1;
        }

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            EnsureTransaction();
            if (CommandText.Contains("vehdbfvehiculos", StringComparison.Ordinal))
                return Table(new { VehicleId = 1, Plate = "TEST42", VehicleDescription = "QA vehicle", ClientId = 2,
                    ClientName = "QA customer", ClientTaxId = "" }).CreateDataReader();
            if (CommandText.Contains("InvdbfProductos", StringComparison.Ordinal))
                return Table(new { ProductId = 1, Description = "QA product", UnitId = 1, Unit = "UND", IsTaxable = 0, Cost = 30m }).CreateDataReader();
            throw new InvalidOperationException($"Unexpected query: {CommandText}");
        }

        private Transaction EnsureTransaction()
        {
            Assert.NotNull(connection.ActiveTransaction);
            Assert.Same(connection.ActiveTransaction, DbTransaction);
            return connection.ActiveTransaction;
        }

        private static DataTable Table<T>(T row) where T : notnull
        {
            var table = new DataTable();
            var properties = typeof(T).GetProperties();
            foreach (var property in properties) table.Columns.Add(property.Name, property.PropertyType);
            table.Rows.Add(properties.Select(property => property.GetValue(row)).ToArray());
            return table;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) parameterStorage.Dispose();
            base.Dispose(disposing);
        }
    }
}
