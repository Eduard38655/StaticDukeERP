using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Platform;
using DukeERP.Application.Modules.PreInvoices;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.PreInvoices;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class PreInvoiceWebTrackingSqlTests
{
    [WebTrackingSqlFact]
    public async Task WebCreationPersistsItsCreatorAndGenericCreationDoesNotCreateWebTracking()
    {
        var factory = ReadVerifiedDevelopmentFactory();
        await using var connection = await factory.OpenConnectionAsync();
        Assert.Equal(1, await connection.ExecuteScalarAsync<int>(
            "SELECT CASE WHEN OBJECT_ID(N'dbo.PrefacturasWeb', N'U') IS NULL THEN 0 ELSE 1 END;"));

        var vehicleId = await connection.ExecuteScalarAsync<int>(
            """
            SELECT TOP (1) v.codveh
            FROM dbo.vehdbfvehiculos AS v
            INNER JOIN Duke_Comun.dbo.cxcdbfclientes AS c ON c.codcli = v.codcli
            WHERE v.codveh > 0 AND v.nulo = 0 AND c.nulo = 0
            ORDER BY v.codveh;
            """);
        var productId = await connection.ExecuteScalarAsync<int>(
            "SELECT TOP (1) codpro FROM Duke_Comun.dbo.InvdbfProductos WHERE codpro > 0 AND nulo = 0 ORDER BY codpro;");
        var users = (await connection.QueryAsync<int>(
            """
            SELECT TOP (2) a.codemp
            FROM dbo.nomdbfautenticacion AS a
            INNER JOIN dbo.nomdbfempleados AS e ON e.codemp = a.codemp
            WHERE a.codemp > 0 AND e.nulo = 0
            ORDER BY a.codemp;
            """)).AsList();
        Assert.True(vehicleId > 0 && productId > 0 && users.Count > 0, "Development requires existing active catalogs and an existing account.");

        var creator = users[0];
        var editor = users.Count > 1 ? users[1] : creator;
        var marker = $"DUKEERP_QA_WEBTRACE_{Guid.NewGuid():N}";
        var comments = new[] { marker + "_WEB", marker + "_UPDATED", marker + "_GENERIC" };
        var initialTraceId = await connection.ExecuteScalarAsync<long>("SELECT ISNULL(MAX(Id), 0) FROM dbo.PrefacturasWeb;");
        var beforeUtc = await connection.ExecuteScalarAsync<DateTime>("SELECT SYSUTCDATETIME();");
        var command = new CreatePreInvoiceCommand
        {
            VehicleId = vehicleId,
            CurrentMileage = 100,
            ChangeIntervalCode = 3,
            ChangeTimeCode = 3,
            Comment = comments[0],
            Lines = [new() { ProductId = productId, Quantity = 1, UnitPrice = 1 }]
        };

        try
        {
            // Real SQL and service; the operational context is synthetic, not an authentication test.
            var service = new PreInvoiceService(factory, new Context(creator));
            await EnsureNextNumberHasNoExistingDetailsAsync(connection);
            var created = await service.CreateFromWebAsync(command);
            Assert.True(created.IsSuccess, created.Error.Code);
            var number = created.Value!.Number;
            var trace = await connection.QuerySingleAsync<Trace>(
                """
                SELECT Id, Empresa, NumeroPrefactura, UsuarioCreador, FechaCreacionUtc
                FROM dbo.PrefacturasWeb
                WHERE Id > @InitialTraceId AND Empresa = DB_NAME() AND NumeroPrefactura = @Number;
                """, new { InitialTraceId = initialTraceId, Number = number });
            var afterUtc = await connection.ExecuteScalarAsync<DateTime>("SELECT SYSUTCDATETIME();");
            Assert.Equal("duke", trace.Empresa, ignoreCase: true);
            Assert.Equal(number, trace.NumeroPrefactura);
            Assert.Equal(creator, trace.UsuarioCreador);
            Assert.InRange(trace.FechaCreacionUtc, beforeUtc.AddMilliseconds(-1), afterUtc.AddMilliseconds(1));
            Assert.Equal(creator, await connection.ExecuteScalarAsync<int>(
                "SELECT codusu FROM dbo.invdbfprefactura WHERE numfac = @Number AND comfac = @Comment;",
                new { Number = number, Comment = comments[0] }));
            Assert.Equal(1, await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.invdbfdetprefactura WHERE numfac = @Number;", new { Number = number }));

            var updated = await new PreInvoiceService(factory, new Context(editor)).UpdateAsync(number, command with { Comment = comments[1] });
            Assert.True(updated.IsSuccess, updated.Error.Code);
            Assert.Equal(1, await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.PrefacturasWeb WHERE Id > @InitialTraceId AND Empresa = DB_NAME() AND NumeroPrefactura = @Number;",
                new { InitialTraceId = initialTraceId, Number = number }));
            Assert.Equal(creator, await connection.ExecuteScalarAsync<int>(
                "SELECT UsuarioCreador FROM dbo.PrefacturasWeb WHERE Id = @Id;", new { trace.Id }));
            Assert.Equal(trace.FechaCreacionUtc, await connection.ExecuteScalarAsync<DateTime>(
                "SELECT FechaCreacionUtc FROM dbo.PrefacturasWeb WHERE Id = @Id;", new { trace.Id }));

            await EnsureNextNumberHasNoExistingDetailsAsync(connection);
            var generic = await service.CreateAsync(command with { Comment = comments[2] });
            Assert.True(generic.IsSuccess, generic.Error.Code);
            Assert.Equal(0, await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.PrefacturasWeb WHERE Id > @InitialTraceId AND Empresa = DB_NAME() AND NumeroPrefactura = @Number;",
                new { InitialTraceId = initialTraceId, Number = generic.Value!.Number }));
            Assert.Equal(1, await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.invdbfprefactura WHERE numfac = @Number AND comfac = @Comment;",
                new { Number = generic.Value.Number, Comment = comments[2] }));
        }
        finally
        {
            await RemoveOwnedRecordsAsync(connection, comments, creator, productId, initialTraceId);
        }
    }

    private static async Task EnsureNextNumberHasNoExistingDetailsAsync(DbConnection connection)
    {
        var existingDetails = await connection.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*) FROM dbo.invdbfdetprefactura
            WHERE numfac = (SELECT ISNULL(MAX(numfac), 0) + 1 FROM dbo.invdbfprefactura);
            """);
        Assert.True(existingDetails == 0, "QA creation refused a candidate number with pre-existing orphan details.");
    }

    private static async Task RemoveOwnedRecordsAsync(DbConnection connection, string[] comments, int creator, int productId, long initialTraceId)
    {
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            await connection.ExecuteAsync(
                """
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock @Resource = N'DukeERP:invdbfprefactura:write',
                    @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
                IF @result < 0 THROW 51000, 'Unable to acquire scoped QA cleanup lock.', 1;
                """, transaction: transaction);
            var ownedNumbers = (await connection.QueryAsync<int>(
                "SELECT numfac FROM dbo.invdbfprefactura WITH (UPDLOCK, HOLDLOCK) WHERE comfac IN @Comments AND codusu = @Creator;",
                new { Comments = comments, Creator = creator }, transaction)).AsList();
            foreach (var number in ownedNumbers)
            {
                var occurrences = await connection.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM dbo.invdbfprefactura WHERE numfac = @Number;", new { Number = number }, transaction);
                if (occurrences != 1)
                    throw new InvalidOperationException("Scoped QA cleanup refused an ambiguous pre-invoice number.");

                var detailCount = await connection.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM dbo.invdbfdetprefactura WHERE numfac = @Number;", new { Number = number }, transaction);
                var expectedDetailCount = await connection.ExecuteScalarAsync<int>(
                    """
                    SELECT COUNT(*) FROM dbo.invdbfdetprefactura
                    WHERE numfac = @Number AND codpro = @ProductId AND canven = 1 AND preven = 1 AND numord = 1;
                    """, new { Number = number, ProductId = productId }, transaction);
                if (detailCount != 1 || expectedDetailCount != 1)
                    throw new InvalidOperationException("Scoped QA cleanup refused unexpected or pre-existing pre-invoice details.");

                await connection.ExecuteAsync(
                    """
                    DELETE FROM dbo.PrefacturasWeb
                    WHERE Id > @InitialTraceId AND Empresa = DB_NAME()
                      AND NumeroPrefactura = @Number AND UsuarioCreador = @Creator;
                    DELETE FROM dbo.invdbfdetprefactura WHERE numfac = @Number;
                    DELETE FROM dbo.invdbfprefactura
                    WHERE numfac = @Number AND comfac IN @Comments AND codusu = @Creator;
                    """, new { InitialTraceId = initialTraceId, Number = number, Creator = creator, Comments = comments }, transaction);
            }
            Assert.Equal(0, await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.invdbfprefactura WHERE comfac IN @Comments;", new { Comments = comments }, transaction));
            foreach (var number in ownedNumbers)
            {
                Assert.Equal(0, await connection.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM dbo.invdbfdetprefactura WHERE numfac = @Number;", new { Number = number }, transaction));
                Assert.Equal(0, await connection.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM dbo.PrefacturasWeb WHERE Id > @InitialTraceId AND Empresa = DB_NAME() AND NumeroPrefactura = @Number AND UsuarioCreador = @Creator;",
                    new { InitialTraceId = initialTraceId, Number = number, Creator = creator }, transaction));
            }
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static VerifiedDevelopmentFactory ReadVerifiedDevelopmentFactory()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "DukeERP.slnx"))) root = root.Parent;
        if (root is null) throw new InvalidOperationException("Repository root not found.");
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(root.FullName, "src/Presentation/Api/DukeERP.Api/appsettings.Development.json"))
            .AddUserSecrets<Program>(optional: true).Build();
        using var configurationLifetime = configuration as IDisposable;
        var settings = new SqlConnectionStringBuilder(configuration.GetConnectionString("Duke")
            ?? throw new InvalidOperationException("Authorized Development connection is unavailable."))
        {
            ApplicationName = "DukeERP Web PreInvoice Scoped QA",
            ConnectTimeout = 15
        };
        if (!string.Equals(settings.InitialCatalog, "duke", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Development database does not match the investigated MCP target.");
        return new VerifiedDevelopmentFactory(settings.ConnectionString);
    }

    private sealed class VerifiedDevelopmentFactory(string connectionString) : ISqlConnectionFactory
    {
        public async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            var connection = new SqlConnection(connectionString);
            try
            {
                await connection.OpenAsync(cancellationToken);
                var identity = await connection.QuerySingleAsync<Identity>(new CommandDefinition(
                    "SELECT CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) AS ServerName, DB_NAME() AS DatabaseName;",
                    cancellationToken: cancellationToken));
                if (!string.Equals(identity.ServerName, "L", StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(identity.DatabaseName, "duke", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Development connection does not match the investigated MCP identity.");
                return connection;
            }
            catch
            {
                await connection.DisposeAsync();
                throw new InvalidOperationException("Unable to open and verify the authorized Development SQL target.");
            }
        }
    }

    private sealed class Context(int user) : IOperationalContextAccessor
    {
        public Result<OperationalContext> GetContext() => Result<OperationalContext>.Success(
            new(user.ToString(CultureInfo.InvariantCulture), "1", "QA_WEBTRACE", "1", true));
    }

    private sealed class WebTrackingSqlFactAttribute : FactAttribute
    {
        public WebTrackingSqlFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("DUKEERP_ENABLE_WEB_PREINVOICE_SQL_TESTS") != "1")
                Skip = "Explicit opt-in required; writes and cleans only identifiable QA pre-invoices in verified Development.";
        }
    }

    private sealed record Identity(string ServerName, string DatabaseName);
    private sealed record Trace(long Id, string Empresa, int NumeroPrefactura, int UsuarioCreador, DateTime FechaCreacionUtc);
}
