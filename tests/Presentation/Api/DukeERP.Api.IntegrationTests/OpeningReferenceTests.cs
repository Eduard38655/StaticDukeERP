using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Xml.Linq;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.OpeningInventory;
using DukeERP.Infrastructure.Modules.OpeningInventory;
using Microsoft.Data.SqlClient;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class OpeningReferenceTests
{
    private const string Number = "0000000021";

    [Fact]
    public async Task InvalidOrUntrustedInputNeverOpensSql()
    {
        var db = new Database(); var actions = new OpeningReferenceActions(db);
        foreach (var command in new[] { new UpdateOpeningReferenceCommand(new string('x', 51), new('A', 64)), new("\u0001", new('A', 64)), new("ref", "bad"), new(null!, new('A', 64)) })
            Assert.True((await actions.UpdateAsync(Number, command, 17)).IsFailure);
        Assert.True((await actions.UpdateAsync(Number, new("ref", new('A', 64)), 0)).IsFailure);
        Assert.True((await actions.GetReviewAsync(" ")).IsFailure);
        Assert.Equal(0, db.OpenCount);
    }

    [Theory]
    [InlineData(0, "OpeningReference.NotFound")]
    [InlineData(2, "OpeningReference.AmbiguousNumber")]
    public async Task IdentityMustBeUnique(int headers, string code)
    {
        var db = new Database { Headers = headers };
        var result = await new OpeningReferenceActions(db).UpdateAsync(Number, new("Ref", new('A', 64)), 17);
        Assert.Equal(code, result.Error.Code); Assert.Equal(0, db.Calls); Assert.True(db.RolledBack);
    }

    [Theory]
    [InlineData("Nulo", "1")]
    [InlineData("Procesado", "2026-10-18")]
    [InlineData("Procesado", "null")]
    [InlineData("Codtra", "TX123")]
    [InlineData("Codtra", " ")]
    [InlineData("Codtra", "null")]
    [InlineData("Codalm", "0")]
    [InlineData("Sucursal", "256")]
    [InlineData("Fecha", "2026-10-18T10:30:00")]
    public async Task UnknownProcessedOrNonPreservableStatesCannotBeReopened(string field, string value)
    {
        var db = new Database();
        db.Header.Rows[0][field] = value == "null" ? DBNull.Value
            : db.Header.Columns[field]!.DataType == typeof(DateTime) ? DateTime.Parse(value, CultureInfo.InvariantCulture)
            : db.Header.Columns[field]!.DataType == typeof(int) ? int.Parse(value, CultureInfo.InvariantCulture) : value;
        var actions = new OpeningReferenceActions(db);
        var review = (await actions.GetReviewAsync(Number)).Value!;
        Assert.False(review.CanEdit);
        Assert.Equal("OpeningReference.NotEditable", (await actions.UpdateAsync(Number, new("Ref", review.Fingerprint), 17)).Error.Code);
        Assert.Equal(0, db.Calls);
    }

    [Fact]
    public async Task LineChangesInvalidateReviewAndEmptyOrUnrepresentableLinesCannotSave()
    {
        var db = new Database(); var actions = new OpeningReferenceActions(db);
        var review = (await actions.GetReviewAsync(Number)).Value!;
        db.Lines.Rows[0]["Canant"] = 9.1234m;
        Assert.Equal("OpeningReference.StaleReview", (await actions.UpdateAsync(Number, new("Ref", review.Fingerprint), 17)).Error.Code);
        db.Lines.Rows[0]["Canant"] = 1.12345m;
        Assert.False((await actions.GetReviewAsync(Number)).Value!.CanEdit);
        db.Lines.Clear();
        Assert.False((await actions.GetReviewAsync(Number)).Value!.CanEdit);
        Assert.Equal(0, db.Calls);
    }

    [Fact]
    public async Task ExactSnapshotBuildsEscapedXmlWithoutChangingQuantitiesCostsOrScope()
    {
        var db = new Database(); var actions = new OpeningReferenceActions(db);
        var before = (await actions.GetReviewAsync(Number)).Value!;
        const string reference = "A&B <físico> \"QA\"";
        var result = await actions.UpdateAsync(Number, new(reference, before.Fingerprint), 17);
        Assert.True(result.IsSuccess); Assert.Equal(reference, result.Value!.Reference);
        Assert.NotEqual(before.Fingerprint, result.Value.Fingerprint);
        Assert.Equal("dbo.pa_Inv_inventario_inicial", db.Procedure);
        Assert.Equal(1, db.ParameterCount); Assert.Equal(DbType.Xml, db.ParameterType);
        var xml = XElement.Parse(db.Xml!);
        Assert.Equal("MODIFICAR", xml.Element("Proceso")!.Value);
        Assert.Equal("17", xml.Element("Codemp")!.Value);
        Assert.Equal("2", xml.Element("Codalm")!.Value);
        Assert.Equal("1", xml.Element("Sucursal")!.Value);
        Assert.Equal("2026-10-18", xml.Element("Fecha")!.Value);
        Assert.Equal(reference, xml.Element("Refreg")!.Value);
        var line = Assert.Single(xml.Elements("Detalle"));
        Assert.Equal("1.2345", line.Element("Canpro")!.Value);
        Assert.Equal("-2.3456", line.Element("Canant")!.Value);
        Assert.Equal("0.0000", line.Element("Conpro")!.Value);
        Assert.Equal("3.4567", line.Element("Conant")!.Value);
        Assert.Equal("987.654321", line.Element("Costo")!.Value);
        Assert.True(db.Committed); Assert.False(db.RolledBack);
        Assert.Contains(db.Queries, sql => sql.Contains("UPDLOCK, HOLDLOCK", StringComparison.Ordinal));
        Assert.Contains(db.Queries, sql => sql.Contains("d WITH (HOLDLOCK)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NoChangeDoesNotRunProcedureOrReplaceAuthor()
    {
        var db = new Database(); var actions = new OpeningReferenceActions(db);
        var review = (await actions.GetReviewAsync(Number)).Value!;
        Assert.True((await actions.UpdateAsync(Number, new(review.Reference!, review.Fingerprint), 17)).IsSuccess);
        Assert.Equal(0, db.Calls); Assert.Equal(9, db.Header.Rows[0]["Codemp"]);
    }

    [Fact]
    public async Task AddedDependenciesBlockReplacingDetails()
    {
        var db = new Database { Dependencies = 1 }; var actions = new OpeningReferenceActions(db);
        var review = (await actions.GetReviewAsync(Number)).Value!;
        Assert.Equal("OpeningReference.NotEditable", (await actions.UpdateAsync(Number, new("Ref", review.Fingerprint), 17)).Error.Code);
        Assert.Equal(0, db.Calls); Assert.True(db.RolledBack);
    }

    [Theory]
    [InlineData("reject", "Rejected")]
    [InlineData("technical", "ProcedureFailed")]
    [InlineData("latererror", "ProcedureFailed")]
    [InlineData("duplicate", "ProcedureFailed")]
    [InlineData("innerrollback", "ProcedureFailed")]
    [InlineData("nochange", "InconsistentUpdate")]
    [InlineData("linechanged", "InconsistentUpdate")]
    [InlineData("scopechanged", "InconsistentUpdate")]
    [InlineData("actorschanged", "InconsistentUpdate")]
    public async Task RejectionAndAnyUnexpectedChangeNeverCommit(string mode, string code)
    {
        var db = new Database { Mode = mode }; var actions = new OpeningReferenceActions(db);
        var review = (await actions.GetReviewAsync(Number)).Value!;
        var result = await actions.UpdateAsync(Number, new("Ref", review.Fingerprint), 17);
        Assert.Equal("OpeningReference." + code, result.Error.Code);
        Assert.DoesNotContain("SECRET", result.Error.Description, StringComparison.Ordinal);
        Assert.False(db.Committed);
        if (mode != "innerrollback") Assert.True(db.RolledBack);
    }

    private sealed class Database : ISqlConnectionFactory
    {
        public int Headers { get; init; } = 1;
        public int Dependencies { get; init; }
        public string Mode { get; init; } = "success";
        public int OpenCount { get; private set; }
        public int Calls { get; set; }
        public bool Committed { get; set; }
        public bool RolledBack { get; set; }
        public string? Procedure { get; set; }
        public string? Xml { get; set; }
        public int ParameterCount { get; set; }
        public DbType ParameterType { get; set; }
        public List<string> Queries { get; } = [];
        public DataTable Header { get; } = Table(
            ["Numero", "Fecha", "Hora", "Codemp", "Procesado", "Codalm", "Nulo", "Feccan", "Notcan", "Usucan", "Sucursal", "Refreg", "Codtra"],
            [Number, new DateTime(2026, 10, 18), "10:00:00", 9, new DateTime(1900, 1, 1), 2, 0, new DateTime(1900, 1, 1), "", 0, 1, "Original", ""]);
        public DataTable Lines { get; } = Table(
            ["Numero", "Codpro", "Coduni", "Canpro", "Canant", "Conpro", "Conant", "Orden", "Costo"],
            [Number, 2, 3, 1.2345m, -2.3456m, 0.0000m, 3.4567m, 1, 987.654321m]);
        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        { OpenCount++; return Task.FromResult<DbConnection>(new Connection(this)); }
    }
    private static DataTable Table(string[] names, object[] values)
    {
        var table = new DataTable();
        for (var i = 0; i < names.Length; i++) table.Columns.Add(names[i], values[i].GetType());
        table.Rows.Add(values); return table;
    }
    private sealed class Connection(Database db) : DbConnection
    {
        public Transaction? Current { get; private set; }
        [AllowNull] public override string ConnectionString { get; set; } = "";
        public override string Database => "Memory";
        public override string DataSource => "Memory";
        public override string ServerVersion => "1";
        public override ConnectionState State => ConnectionState.Open;
        public override void Open() { }
        public override void Close() { }
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => Current = new(this, db);
        protected override DbCommand CreateDbCommand() => new Command(this, db);
    }
    private sealed class Transaction(Connection connection, Database db) : DbTransaction
    {
        public bool Finished { get; set; }
        public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
        protected override DbConnection? DbConnection => Finished ? null : connection;
        public override void Commit() { db.Committed = true; Finished = true; }
        public override void Rollback() { db.RolledBack = true; Finished = true; }
    }
    private sealed class Command(Connection connection, Database db) : DbCommand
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
        public override object ExecuteScalar() { Assert.Same(connection.Current, DbTransaction); return db.Dependencies; }
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            if (CommandType == CommandType.Text)
            {
                db.Queries.Add(CommandText); var header = db.Header.Clone();
                for (var i = 0; i < db.Headers; i++) header.ImportRow(db.Header.Rows[0]);
                return new DataTableReader([header, db.Lines.Copy()]);
            }
            db.Calls++; db.Procedure = CommandText; db.ParameterCount = holder.Parameters.Count;
            db.Xml = Convert.ToString(holder.Parameters[0].Value, CultureInfo.InvariantCulture);
            db.ParameterType = holder.Parameters[0].DbType;
            Assert.Same(connection.Current, DbTransaction);
            var outcome = Table(["Retorno", "cErrorMessage"], [Number, ""]);
            if (db.Mode == "reject") { outcome.Rows[0]["Retorno"] = ""; outcome.Rows[0]["cErrorMessage"] = "SECRET"; return outcome.CreateDataReader(); }
            if (db.Mode == "technical") { outcome.Columns.Add("cErrorNumber", typeof(int)); outcome.Rows[0]["cErrorNumber"] = 50000; return outcome.CreateDataReader(); }
            if (db.Mode == "innerrollback") { connection.Current!.Finished = true; return outcome.CreateDataReader(); }
            if (db.Mode != "nochange")
            {
                var xml = XElement.Parse(db.Xml!);
                db.Header.Rows[0]["Refreg"] = xml.Element("Refreg")!.Value;
                db.Header.Rows[0]["Codemp"] = int.Parse(xml.Element("Codemp")!.Value, CultureInfo.InvariantCulture);
            }
            if (db.Mode == "linechanged") db.Lines.Rows[0]["Costo"] = 1m;
            if (db.Mode == "scopechanged") db.Header.Rows[0]["Sucursal"] = 3;
            if (db.Mode == "actorschanged") db.Header.Rows[0]["Codemp"] = 999;
            return db.Mode switch
            {
                "duplicate" => new DataTableReader([outcome, outcome.Copy()]),
                "latererror" => new DataTableReader([outcome, Table(["Retorno", "cErrorMessage"], ["", "SECRET"])]),
                _ => outcome.CreateDataReader()
            };
        }
        protected override void Dispose(bool disposing) { if (disposing) holder.Dispose(); base.Dispose(disposing); }
    }
}
