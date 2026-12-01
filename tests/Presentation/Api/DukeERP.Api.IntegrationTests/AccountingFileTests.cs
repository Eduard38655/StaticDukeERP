using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Dapper;
using DukeERP.Api.Modules.Accounting;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Modules.Accounting;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class AccountingFileTests
{
    [Fact]
    public async Task ConfigurationPreservesCodesAndUnknownStatusWhenMastersAreMissingOrRepeated()
    {
        var table = new DataTable();
        foreach (var name in new[] { "Code", "RawStatus", "InventoryMatches", "CostMatches" })
            table.Columns.Add(name, typeof(int));
        foreach (var name in new[] { "Description", "InventoryAccountCode", "CostAccountCode",
            "InventoryAccountDescription", "CostAccountDescription" }) table.Columns.Add(name, typeof(string));
        table.Rows.Add(2, 7, 0, 2, "Synthetic", "1101", "5101", DBNull.Value, DBNull.Value);
        table.Rows.Add(3, 0, 0, 1, "Empty inventory", "", "5102", DBNull.Value, "Cost");
        var database = new AccountingReadTests.Database(); database.Results.Enqueue(table);
        var result = await new AccountingFileQueries(database).GetAccountConfigurationsAsync(true);
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.Count);
        Assert.Equal(7, result.Value[0].RawStatus);
        Assert.Equal("1101", result.Value[0].InventoryAccountCode);
        Assert.Equal("5101", result.Value[0].CostAccountCode);
        Assert.Null(result.Value[0].CostAccountDescription);
        Assert.Equal(2, result.Value[0].Warnings.Count);
        Assert.Empty(result.Value[1].Warnings);
        Assert.Equal(true, database.Parameters["IncludeInactive"]);
        var sql = Assert.Single(database.Commands);
        Assert.StartsWith("WITH ", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("EXEC ", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UPDATE ", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfigurationRequiresPermission18AndPassesInactiveFilterWithoutOpeningSql(bool includeInactive)
    {
        var reader = new Reader();
        using var factory = new CancellationApiTestFactory(services =>
        {
            services.RemoveAll<IAccountingFileQueries>(); services.AddSingleton<IAccountingFileQueries>(reader);
        });
        using var client = factory.CreateClient();
        var path = "/api/accounting/account-configurations?includeInactive=" + includeInactive;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        factory.Repository.Permissions = [new AccessGrant(600, "Catalog", true, true, true, true, true)];
        await CancellationApiTestFactory.LoginAsync(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(0, reader.Calls);
        factory.Repository.Permissions = [new AccessGrant(18, "Configuration", true, false, false, false, false)];
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = await response.Content.ReadFromJsonAsync<AccountingAccountConfiguration[]>();
        Assert.Equal(2, Assert.Single(items!).Code);
        Assert.Equal(includeInactive, reader.IncludeInactive);
        Assert.Equal(1, reader.Calls); Assert.Equal(0, factory.Sql.OpenCount);
    }

    [DevelopmentReadOnlyFact]
    public async Task DevelopmentConfigurationReaderPreservesStoredCountsUsingOnlySelect()
    {
        var factory = new DevelopmentFactory();
        var result = await new AccountingFileQueries(factory).GetAccountConfigurationsAsync(true);
        Assert.True(result.IsSuccess, "Configuration reader failed; no business rows exported.");
        await using var connection = await factory.OpenConnectionAsync();
        var count = await connection.QuerySingleAsync<int>("SELECT COUNT(*) FROM dbo.invdbfconfiguracioncuentas;");
        Assert.True(count == result.Value!.Count, "Configuration reader changed the saved row count.");
        var active = await new AccountingFileQueries(factory).GetAccountConfigurationsAsync(false);
        var activeCount = await connection.QuerySingleAsync<int>("SELECT COUNT(*) FROM dbo.invdbfconfiguracioncuentas WHERE nulo=0;");
        Assert.True(active.IsSuccess && active.Value!.Count == activeCount, "Active configuration count differs.");
    }

    private sealed class Reader : IAccountingFileQueries
    {
        public int Calls { get; private set; }
        public bool IncludeInactive { get; private set; }
        public Task<Result<IReadOnlyList<AccountingAccountConfiguration>>> GetAccountConfigurationsAsync(
            bool includeInactive, CancellationToken cancellationToken = default)
        {
            Calls++; IncludeInactive = includeInactive;
            return Task.FromResult(Result<IReadOnlyList<AccountingAccountConfiguration>>.Success(
                [new(2, "Synthetic", "1101", "5101", 0, null, null, [])]));
        }
    }

    private sealed class DevelopmentReadOnlyFactAttribute : FactAttribute
    {
        public DevelopmentReadOnlyFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("DUKEERP_ENABLE_ACCOUNTING_READONLY_TESTS") != "1")
                Skip = "Explicit opt-in required; default tests never open SQL.";
        }
    }

    private sealed class DevelopmentFactory : ISqlConnectionFactory
    {
        public async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "DukeERP.slnx"))) root = root.Parent;
            if (root is null) throw new InvalidOperationException("Repository root not found.");
            var configuration = new ConfigurationBuilder()
                .AddJsonFile(Path.Combine(root.FullName, "src/Presentation/Api/DukeERP.Api/appsettings.Development.json"))
                .AddUserSecrets(typeof(AccountingFilesController).Assembly, optional: true).Build();
            var settings = new SqlConnectionStringBuilder(configuration.GetConnectionString("Duke"))
            {
                ApplicationName = "DukeERP Accounting Files SELECT Verification", ConnectTimeout = 15
            };
            var connection = new SqlConnection(settings.ConnectionString);
            try
            {
                await connection.OpenAsync(cancellationToken);
                var identity = await connection.QuerySingleAsync<Identity>(
                    "SELECT CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) AS ServerName,DB_NAME() AS DatabaseName;");
                if (!string.Equals(identity.DatabaseName, settings.InitialCatalog, StringComparison.OrdinalIgnoreCase)
                    || identity.ServerName != "L") throw new InvalidOperationException("Development target does not match verified MCP identity.");
                return new AccountingReadSqlTests.GuardedConnection(connection);
            }
            catch { await connection.DisposeAsync(); throw; }
        }
        private sealed record Identity(string ServerName, string DatabaseName);
    }
}
