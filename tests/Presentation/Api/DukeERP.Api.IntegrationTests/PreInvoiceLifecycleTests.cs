using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Xml.Linq;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Invoices;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.PreInvoices;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.Invoices;
using DukeERP.Infrastructure.Modules.PreInvoices;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class PreInvoiceLifecycleTests
{
    [Fact]
    public async Task ClosePreservesDataAndOwnerAndRejectsSubsequentEdits()
    {
        using var database = new MemoryDatabase();
        var service = new PreInvoiceService(database, new Context("7"));
        var closed = await service.CloseAsync(42);
        Assert.True(closed.IsSuccess);
        Assert.Equal("closed", closed.Value!.Status);
        Assert.False(closed.Value.IsEditable);
        Assert.True(closed.Value.CanInvoice);
        Assert.Equal(100m, closed.Value.Total);
        Assert.Equal(7, database.ClosedBy);
        var repeated = await new PreInvoiceService(database, new Context("19")).CloseAsync(42);
        Assert.True(repeated.IsSuccess);
        Assert.Equal(7, database.ClosedBy);
        Assert.Equal(1, database.Writes);
        var update = await service.UpdateAsync(42, new CreatePreInvoiceCommand
        {
            VehicleId = 1, ChangeIntervalCode = 3, ChangeTimeCode = 3, Lines = [new() { ProductId = 1, Quantity = 1, UnitPrice = 100 }]
        });
        Assert.Equal(PreInvoiceErrors.NotEditable(42), update.Error);
        Assert.Equal(1, database.Writes);
    }

    [Theory]
    [InlineData(0, false, "", "PreInvoice.NotFound")]
    [InlineData(2, false, "", "PreInvoice.DuplicateNumber")]
    [InlineData(1, true, "", "PreInvoice.CannotClose")]
    [InlineData(1, false, "A000000001", "PreInvoice.CannotClose")]
    public async Task InvalidCloseDoesNotWrite(int rows, bool canceled, string invoice, string error)
    {
        using var database = new MemoryDatabase { Rows = rows, Canceled = canceled, InvoiceNumber = invoice };
        var result = await new PreInvoiceService(database, new Context("7")).CloseAsync(42);
        Assert.Equal(error, result.Error.Code);
        Assert.Equal(0, database.Writes);
    }

    [Fact]
    public async Task FailedReadRollsBackClose()
    {
        using var database = new MemoryDatabase { FailRead = true };
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PreInvoiceService(database, new Context("7")).CloseAsync(42));
        Assert.Equal(0, database.ClosedBy);
        Assert.Equal(0, database.Writes);
    }

    [Fact]
    public async Task CloseRequiresAPositiveAuthenticatedUser()
    {
        using var database = new MemoryDatabase();
        var result = await new PreInvoiceService(database, new Context("0")).CloseAsync(42);
        Assert.Equal(PreInvoiceErrors.InvalidUser, result.Error);
        Assert.Equal(0, database.Connections);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ClosedPreInvoiceConvertsFromStoredDataOnceIncludingCredit(int kind)
    {
        using var database = new MemoryDatabase { ClosedBy = 7 };
        var service = new InvoiceService(database, new Context("19"));
        var command = Conversion(kind);
        var result = await service.CreateFromPreInvoiceAsync(command);
        Assert.True(result.IsSuccess, result.Error.Description);
        Assert.Equal("A000000001", database.InvoiceNumber);
        Assert.Equal(42, (int)database.InvoiceXml!.Element("Prefactura")!);
        Assert.Equal(100m, (decimal)database.InvoiceXml.Element("Totfac")!);
        var repeated = await service.CreateFromPreInvoiceAsync(command);
        Assert.Equal(InvoiceErrors.PreInvoiceNotEditable(42), repeated.Error);
        Assert.Equal(1, database.ProcedureCalls);
    }

    [Fact]
    public async Task PaymentMismatchAndProcedureFailureDoNotProcessPreInvoice()
    {
        using var database = new MemoryDatabase();
        var service = new InvoiceService(database, new Context("7"));
        var mismatch = await service.CreateFromPreInvoiceAsync(Conversion(0) with { Payments = [new() { Method = "Efectivo", Amount = 50 }] });
        Assert.Equal(InvoiceErrors.PaymentsDoNotMatchTotal, mismatch.Error);
        Assert.Equal(0, database.ProcedureCalls);
        database.FailProcedure = true;
        var failed = await service.CreateFromPreInvoiceAsync(Conversion(0));
        Assert.False(failed.IsSuccess);
        Assert.Empty(database.InvoiceNumber);
        Assert.Equal(0, database.ClosedBy);
    }

    [Theory]
    [InlineData(0, false, "", 0, "Invoice.PreInvoiceNotFound")]
    [InlineData(2, false, "", 0, "PreInvoice.DuplicateNumber")]
    [InlineData(1, true, "", 0, "Invoice.PreInvoiceNotEditable")]
    [InlineData(1, false, "A000000001", 0, "Invoice.PreInvoiceNotEditable")]
    [InlineData(1, false, "", 7, "Invoice.PreInvoiceRequiresConversion")]
    public async Task DirectBillingValidatesLinkedPreInvoiceBeforeInvokingProcedure(int rows, bool canceled, string invoice, int closedBy, string error)
    {
        using var database = new MemoryDatabase { Rows = rows, Canceled = canceled, InvoiceNumber = invoice, ClosedBy = closedBy };
        var result = await new InvoiceService(database, new Context("7")).CreateAsync(new CreateInvoiceDirectCommand
        {
            VehicleId = 1, PreInvoiceNumber = 42, NcfType = "32", SalespersonId = 7, ChangeIntervalCode = 3, ChangeTimeCode = 3,
            Payments = [new() { Method = "Efectivo", Amount = 100 }],
            Lines = [new() { ProductId = 1, Quantity = 1, UnitPrice = 100 }]
        });
        Assert.Equal(error, result.Error.Code);
        Assert.Equal(0, database.ProcedureCalls);
    }

    [Fact]
    public async Task ConcurrentCloseAndConversionSerializeAndCannotConvertTwice()
    {
        using var database = new MemoryDatabase();
        var close = new PreInvoiceService(database, new Context("7")).CloseAsync(42);
        var first = new InvoiceService(database, new Context("19")).CreateFromPreInvoiceAsync(Conversion(0));
        var second = new InvoiceService(database, new Context("19")).CreateFromPreInvoiceAsync(Conversion(0));
        await Task.WhenAll(close, first, second);
        Assert.True((await close).IsSuccess);
        Assert.True((await first).IsSuccess);
        Assert.False((await second).IsSuccess);
        Assert.Equal(1, database.ProcedureCalls);
        Assert.Equal(7, database.ClosedBy);
    }

    private static CreateInvoiceCommand Conversion(int kind) => new()
    {
        PreInvoiceNumber = 42, NcfType = "32", SalespersonId = 7, InvoiceKind = kind,
        DueDate = kind == 1 ? DateTime.Today.AddDays(30) : null,
        Payments = kind == 0 ? [new() { Method = "Efectivo", Amount = 100 }] : []
    };

    private sealed class Context(string user) : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new(user, "1", "TEST", "1", true));
    }

    // Executes the actual Dapper/service paths against a transactional in-memory ADO.NET boundary.
    // No connection to business databases, no invoices or inventory writes in SQL Server.
    private sealed class MemoryDatabase : ISqlConnectionFactory, IDisposable
    {
        internal readonly SemaphoreSlim Gate = new(1);
        public int Rows { get; init; } = 1;
        public bool Canceled { get; init; }
        public int ClosedBy { get; set; }
        public string InvoiceNumber { get; set; } = "";
        public int Writes { get; set; }
        public int Connections { get; private set; }
        public int ProcedureCalls { get; private set; }
        public bool FailRead { get; init; }
        public bool FailProcedure { get; set; }
        public XElement? InvoiceXml { get; private set; }
        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            Connections++;
            return Task.FromResult<DbConnection>(new Connection(this));
        }
        public void Dispose() => Gate.Dispose();

        public DataTable Query(string sql, Command command)
        {
            if (sql.Contains("IsCanceled", StringComparison.Ordinal))
                return Table(new { IsCanceled = Canceled, InvoiceNumber, ClosedBy }, Rows);
            if (sql.Contains("AS IsEditable", StringComparison.Ordinal) && !sql.Contains("AS ClientName", StringComparison.Ordinal))
                return Table(new { Number = 42, Date = new DateTime(2026, 1, 10), IsEditable = !Canceled && InvoiceNumber == "" && ClosedBy == 0 });
            if (sql.Contains("p.numfac AS Number", StringComparison.Ordinal))
            {
                if (FailRead) throw new InvalidOperationException("Read failed");
                var owner = command.ConnectionValue.Transaction?.PendingClosedBy ?? ClosedBy;
                return Table(new { Number = 42, Total = 100m, IsEditable = owner == 0 && InvoiceNumber == "" && !Canceled,
                    CanInvoice = !Canceled && InvoiceNumber == "", Status = Canceled ? "canceled" : InvoiceNumber != "" ? "invoiced" : owner != 0 ? "closed" : "open", InvoiceNumber });
            }
            if (sql.Contains("Employee1Id", StringComparison.Ordinal) && !sql.Contains("AS ClientName", StringComparison.Ordinal))
                return Table(new { Employee1Id = 7, Employee2Id = 0, Employee3Id = 0 });
            if (sql.Contains("AS ClientAddress", StringComparison.Ordinal))
                return Table(new { ClientId = 2, ClientName = "Customer", ClientTaxId = "", ClientAddress = "", ClientPhone = "" });
            if (sql.Contains("AS ClientName", StringComparison.Ordinal))
                return Table(new { Number = 42, ClientName = "Customer", ClientTaxId = "", ClientId = 2, Total = 100m, Discount = 0m, Tax = 0m,
                    Subtotal = 100m, Comment = "Stored comment", Plate = "TEST42", VehicleDescription = "Stored vehicle", NextChangeMileage = 100m,
                    NextChangeDate = (DateTime?)null, Employee1Id = 7, Employee2Id = 0, Employee3Id = 0, IsEditable = !Canceled && InvoiceNumber == "" });
            if (sql.Contains("AS Address", StringComparison.Ordinal)) return Table(new { Address = "", Phone = "" });
            if (sql.Contains("AS CreditLimit", StringComparison.Ordinal)) return Table(new { CreditLimit = 100m, Balance = 0m });
            if (sql.Contains("AS TaxableBase", StringComparison.Ordinal))
                return Table(new { ProductId = 1, Quantity = 1m, UnitPrice = 100m, Discount = 0m, UnitId = 1, Tax = 0m, Cost = 30m,
                    TaxableBase = 100m, Order = 1, DiscountPercent = 0m, IsTaxable = 0, Description = "Stored product", Content = 1m });
            if (sql.Contains("invdbfdetprefactura", StringComparison.Ordinal)) return Table(new { Order = 1 }, 0);
            if (sql == "dbo.pa_inv_ventas_villa_lubri")
            {
                ProcedureCalls++;
                InvoiceXml = XElement.Parse((string)command.Parameters["cDetalle_xml"].Value!);
                if (FailProcedure) return Table(new { Retorno = "0" });
                InvoiceNumber = "A000000001";
                return Table(new { Retorno = InvoiceNumber });
            }
            if (sql.Contains("AS Ncf", StringComparison.Ordinal)) return Table(new { Ncf = "E320000000001", NcfDueDate = DateTime.Today });
            throw new InvalidOperationException($"Unexpected query: {sql}");
        }
        private static DataTable Table<T>(T row, int count = 1) where T : notnull
        {
            var table = new DataTable();
            var properties = typeof(T).GetProperties();
            foreach (var property in properties) table.Columns.Add(property.Name, Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType);
            for (var index = 0; index < count; index++) table.Rows.Add(properties.Select(property => property.GetValue(row) ?? DBNull.Value).ToArray());
            return table;
        }
    }

    private sealed class Connection(MemoryDatabase database) : DbConnection
    {
        internal Transaction? Transaction { get; private set; }
        internal bool HoldsLock { get; set; }
        internal MemoryDatabase DatabaseValue => database;
        [AllowNull] public override string ConnectionString { get; set; } = "";
        public override string Database => "Memory";
        public override string DataSource => "Memory";
        public override string ServerVersion => "1";
        public override ConnectionState State => ConnectionState.Open;
        public override void Open() { }
        public override void Close() { }
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => Transaction = new Transaction(this);
        protected override DbCommand CreateDbCommand() => new Command(this);
        internal void Release() { if (HoldsLock) { HoldsLock = false; database.Gate.Release(); } }
        protected override void Dispose(bool disposing) { if (disposing) Release(); base.Dispose(disposing); }
    }

    private sealed class Transaction(Connection connection) : DbTransaction
    {
        internal int? PendingClosedBy { get; set; }
        public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
        protected override DbConnection DbConnection => connection;
        public override void Commit()
        {
            if (PendingClosedBy is int user) { connection.DatabaseValue.ClosedBy = user; connection.DatabaseValue.Writes++; }
            connection.Release();
        }
        public override void Rollback() => connection.Release();
        protected override void Dispose(bool disposing) { if (disposing) connection.Release(); base.Dispose(disposing); }
    }

    private sealed class Command(Connection connection) : DbCommand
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
        public override object ExecuteScalar() => CommandText.Contains("valor1", StringComparison.Ordinal) ? 1000m : "Salesperson";
        public override async Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken)
        {
            if (!CommandText.Contains("sp_getapplock", StringComparison.Ordinal)) return ExecuteScalar();
            await connection.DatabaseValue.Gate.WaitAsync(cancellationToken);
            connection.HoldsLock = true;
            await Task.Yield();
            return 0;
        }
        public override int ExecuteNonQuery()
        {
            if (CommandText.Contains("sp_releaseapplock", StringComparison.Ordinal)) { connection.Release(); return 0; }
            if (CommandText.StartsWith("UPDATE dbo.invdbfprefactura SET cierre", StringComparison.Ordinal))
            { connection.Transaction!.PendingClosedBy = (int)Parameters["UserId"].Value!; return 1; }
            throw new InvalidOperationException($"Unexpected mutation: {CommandText}");
        }
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => connection.DatabaseValue.Query(CommandText, this).CreateDataReader();
        protected override void Dispose(bool disposing) { if (disposing) parameters.Dispose(); base.Dispose(disposing); }
    }
}
