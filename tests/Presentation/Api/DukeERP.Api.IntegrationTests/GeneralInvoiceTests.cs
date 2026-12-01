using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Xml.Linq;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Invoices;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.Invoices;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class GeneralInvoiceTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("31", 0)]
    [InlineData("32", 0)]
    [InlineData("31", 1)]
    [InlineData("", 1)]
    public async Task CreatesGeneralSaleThroughExistingProcedureWithoutVehicle(string ncfType, int kind)
    {
        var database = new MemoryDatabase();
        var result = await new InvoiceService(database, new Context()).CreateGeneralAsync(InvoiceCommand(ncfType, kind));
        Assert.True(result.IsSuccess, result.Error.Description);
        Assert.Equal("A000000001", result.Value!.Number);
        Assert.Equal(118m, result.Value.Total);
        Assert.Equal(kind == 1 ? 118m : 0m, result.Value.CreditAmount);
        Assert.Equal(kind == 0 ? 118m : 0m, result.Value.PaidAmount);
        Assert.Equal("0", database.Xml!.Element("Venlub")!.Value);
        Assert.Equal("0", database.Xml.Element("Prefactura")!.Value);
        Assert.Equal("WEBGEN", database.Xml.Element("Referencia_proceso")!.Value);
        Assert.Empty(database.Xml.Element("Numpla")!.Value);
        Assert.Equal(ncfType, database.Xml.Element("Tipo_ncf")!.Value);
        Assert.Equal("1900-01-01", database.Xml.Element("Tiecam")!.Value);
        Assert.Equal(ncfType.Length == 0 ? "" : "E310000000001", result.Value.Ncf);
        if (ncfType.Length == 0)
        {
            Assert.Null(result.Value.NcfDueDate);
            Assert.Equal(0, database.FiscalValidationCalls);
        }
        Assert.Equal(1, database.ProcedureCalls);
        Assert.True(database.LockReleased);
    }

    [Fact]
    public async Task RejectsInsufficientCreditStockAndPaymentBeforeCallingProcedure()
    {
        var database = new MemoryDatabase { CreditLimit = 50m };
        var service = new InvoiceService(database, new Context());
        Assert.Equal(InvoiceErrors.InsufficientCredit, (await service.CreateGeneralAsync(InvoiceCommand("", 1))).Error);
        Assert.Equal(InvoiceErrors.InsufficientStock, (await service.CreateGeneralAsync(InvoiceCommand("") with
        { Lines = [new() { ProductId = 1, Quantity = 11, UnitPrice = 118 }] })).Error);
        Assert.Equal(InvoiceErrors.PaymentsDoNotMatchTotal, (await service.CreateGeneralAsync(InvoiceCommand("") with
        { Payments = [new() { Method = "Efectivo", Amount = 1 }] })).Error);
        Assert.Equal(0, database.ProcedureCalls);
        Assert.True(database.LockReleased);
    }

    [Fact]
    public async Task DoesNotReportReadFailureAsAnUncreatedInvoiceAfterCommit()
    {
        var database = new MemoryDatabase { FailReadback = true, FailRelease = true };
        var result = await new InvoiceService(database, new Context()).CreateGeneralAsync(InvoiceCommand("31"));
        Assert.True(result.IsSuccess);
        Assert.Equal("A000000001", result.Value!.Number);
        Assert.True(result.Value.DetailsPending);
        Assert.Equal(1, database.ProcedureCalls);
        Assert.True(database.LockReleased);
    }

    [Fact]
    public async Task ProcedureFailureAndInvalidInputNeverReturnACreatedInvoice()
    {
        var database = new MemoryDatabase { FailProcedure = true };
        var service = new InvoiceService(database, new Context());
        Assert.Equal(InvoiceErrors.NcfTypeInvalid, (await service.CreateGeneralAsync(InvoiceCommand("99"))).Error);
        Assert.Equal(0, database.Connections);
        Assert.Equal(InvoiceErrors.PartialCreditPayment, (await service.CreateGeneralAsync(InvoiceCommand("", 1) with
        { Payments = [new() { Method = "Efectivo", Amount = 10 }] })).Error);
        var result = await service.CreateGeneralAsync(InvoiceCommand("31"));
        Assert.Equal("Invoice.ProcedureFailed", result.Error.Code);
        Assert.True(database.LockReleased);
    }

    [Theory]
    [InlineData("", false, 395, 0, 334.75, 0, 60.25, 395)]
    [InlineData("31", false, 395, 10, 334.75, 33.48, 54.23, 355.50)]
    [InlineData("44", false, 395, 0, 334.75, 0, 0, 334.75)]
    [InlineData("46", false, 118, 10, 100, 10, 0, 90)]
    [InlineData("31", true, 395, 10, 395, 39.50, 0, 355.50)]
    public void GeneralCalculationsPreserveTaxesDiscountsAndFiscalExemptions(string ncfType, bool noTax,
        decimal price, decimal percent, decimal amount, decimal discount, decimal tax, decimal total)
    {
        var line = InvoiceService.CalculateGeneralLine(new() { ProductId = 1, Quantity = 1, UnitPrice = price,
            DiscountPercent = percent }, new(1, "Product", 1, 1, 10m, 20m), noTax, ncfType, 1);
        Assert.Equal(amount, line.TaxableBase);
        Assert.Equal(discount, line.Discount);
        Assert.Equal(tax, line.Tax);
        Assert.Equal(total, line.TaxableBase - line.Discount + line.Tax);
    }

    private static CreateGeneralInvoiceCommand InvoiceCommand(string ncfType, int kind = 0) => new()
    {
        CustomerId = 1, NcfType = ncfType, InvoiceKind = kind, SalespersonId = 7,
        DueDate = kind == 1 ? new DateTime(2027, 1, 1) : null,
        Lines = [new() { ProductId = 1, Quantity = 1, UnitPrice = 118 }],
        Payments = kind == 1 ? [] : [new() { Method = "Efectivo", Amount = 118 }]
    };

    private sealed class Context : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(new("7", "1", "TEST", "1", true));
    }

    // ADO.NET en memoria: ningún test se conecta a SQL Server ni consume secuencias.
    private sealed class MemoryDatabase : ISqlConnectionFactory
    {
        public decimal CreditLimit { get; init; } = 1000m;
        public bool FailReadback { get; init; }
        public bool FailProcedure { get; init; }
        public bool FailRelease { get; init; }
        public int ProcedureCalls { get; private set; }
        public int FiscalValidationCalls { get; set; }
        public int Connections { get; private set; }
        public bool LockReleased { get; set; }
        public XElement? Xml { get; private set; }
        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            Connections++;
            return Task.FromResult<DbConnection>(new Connection(this));
        }

        public DataTable Query(string sql, DbParameterCollection parameters)
        {
            if (sql.Contains("AS CreditLimit", StringComparison.Ordinal)) return Table(new
            { Id = 1, Name = "Cliente", TaxId = "123456789", Address = "Calle", Phone = "809", TaxExempt = false, CreditLimit, Balance = 0m });
            if (sql.Contains("AS Stock", StringComparison.Ordinal)) return Table(new
            { Id = 1, Description = "Producto", UnitId = 1, IsTaxable = 1, Cost = 10m, Stock = 10m });
            if (sql == "dbo.pa_inv_ventas_villa_lubri")
            {
                ProcedureCalls++;
                Xml = XElement.Parse((string)parameters["cDetalle_xml"].Value!);
                return Table(new { Retorno = FailProcedure ? "" : "A000000001", CErrorMessage = FailProcedure ? "Fallo simulado" : "" });
            }
            if (sql.Contains("AS NcfDueDate", StringComparison.Ordinal))
            {
                if (FailReadback) throw new ReadbackException();
                return Table(new { Ncf = Xml?.Element("Tipo_ncf")?.Value.Length > 0 ? "E310000000001" : "", NcfDueDate = new DateTime(2027, 12, 31) });
            }
            throw new InvalidOperationException($"Unexpected SQL in memory test: {sql}");
        }

        private static DataTable Table<T>(T row)
        {
            var table = new DataTable();
            var properties = typeof(T).GetProperties();
            foreach (var property in properties) table.Columns.Add(property.Name, property.PropertyType);
            table.Rows.Add(properties.Select(property => property.GetValue(row)).ToArray());
            return table;
        }
    }

    private sealed class ReadbackException : DbException { }
    private sealed class Connection(MemoryDatabase database) : DbConnection
    {
        [AllowNull] public override string ConnectionString { get; set; } = "";
        public override string Database => "Memory";
        public override string DataSource => "Memory";
        public override string ServerVersion => "1";
        public override ConnectionState State => ConnectionState.Open;
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        public override void Open() { }
        public override void Close() { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => new Command(this, database);
    }

    private sealed class Command(Connection connection, MemoryDatabase database) : DbCommand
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
        public override object ExecuteScalar()
        {
            if (CommandText.Contains("sp_getapplock", StringComparison.Ordinal)) return 0;
            if (CommandText.Contains("valor1", StringComparison.Ordinal)) { database.FiscalValidationCalls++; return 250000m; }
            if (CommandText.Contains("COUNT(1)", StringComparison.Ordinal)) { database.FiscalValidationCalls++; return 1; }
            return "Vendedor";
        }
        public override int ExecuteNonQuery()
        {
            if (!CommandText.Contains("sp_releaseapplock", StringComparison.Ordinal)) throw new InvalidOperationException("Unexpected mutation");
            database.LockReleased = true;
            if (database.FailRelease) throw new ReadbackException();
            return 0;
        }
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => database.Query(CommandText, Parameters).CreateDataReader();
        protected override void Dispose(bool disposing) { if (disposing) parameters.Dispose(); base.Dispose(disposing); }
    }
}
