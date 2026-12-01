using System.Data.Common;
using System.Net.Http.Json;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DukeERP.Api.IntegrationTests;

// Dedicated HTTP boundary: no test using this factory can open a business database.
internal sealed class CancellationApiTestFactory(Action<IServiceCollection>? configure = null) : WebApplicationFactory<Program>
{
    internal MemoryAuthenticationRepository Repository { get; } = new();
    internal ForbiddenSqlConnectionFactory Sql { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAuthenticationRepository>();
            services.AddSingleton<IAuthenticationRepository>(Repository);
            services.RemoveAll<ICredentialHasher>();
            services.AddSingleton<ICredentialHasher>(new MemoryCredentialHasher());
            configure?.Invoke(services);
            services.RemoveAll<ISqlConnectionFactory>();
            services.AddSingleton<ISqlConnectionFactory>(Sql);
        });
    }

    internal static async Task LoginAsync(HttpClient client)
    {
        await AddCsrfAsync(client);
        using var response = await client.PostAsJsonAsync("/api/users/login",
            new { username = "qa-cancel", password = "qa-password" });
        response.EnsureSuccessStatusCode();
    }

    internal static async Task AddCsrfAsync(HttpClient client)
    {
        var token = await client.GetFromJsonAsync<CsrfResponse>("/api/users/csrf");
        client.DefaultRequestHeaders.Remove("X-Duke-CSRF");
        client.DefaultRequestHeaders.Add("X-Duke-CSRF", token!.Token);
    }

    private sealed record CsrfResponse(string Token);

    private sealed class MemoryCredentialHasher : ICredentialHasher
    {
        public bool Verify(string password, string encodedHash) => password == "qa-password" && encodedHash == "qa-memory-hash";
        public string Hash(string password) => "qa-memory-hash";
    }

    internal sealed class ForbiddenSqlConnectionFactory : ISqlConnectionFactory
    {
        internal int OpenCount { get; private set; }

        public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            OpenCount++;
            throw new InvalidOperationException("SQL access is forbidden in cancellation HTTP tests. Replace the exercised service with a fake.");
        }
    }

    internal sealed class MemoryAuthenticationRepository : IAuthenticationRepository
    {
        internal AuthenticationAccount Account { get; set; } = new()
        {
            EmployeeCode = 9001,
            Username = "qa-cancel",
            DisplayName = "Cancellation QA",
            PasswordHash = "qa-memory-hash",
            SecurityVersion = Guid.NewGuid(),
            RowVersion = [1]
        };

        internal IReadOnlyList<AccessGrant> Permissions { get; set; } = [];
        internal List<string> AuditEvents { get; } = [];

        public Task<AuthenticationAccount?> FindByUsernameAsync(string username, CancellationToken cancellationToken) =>
            Task.FromResult<AuthenticationAccount?>(username == Account.Username ? Account : null);

        public Task<AuthenticationAccount?> FindByIdAsync(int employeeCode, CancellationToken cancellationToken) =>
            Task.FromResult<AuthenticationAccount?>(employeeCode == Account.EmployeeCode ? Account : null);

        public Task<IReadOnlyList<AccessGrant>> GetPermissionsAsync(int employeeCode, CancellationToken cancellationToken) =>
            Task.FromResult(Permissions);

        public Task<bool> ChangePasswordAsync(AuthenticationAccount account, string hash, string? address, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Password changes are outside these cancellation tests.");

        public Task RevokeSessionsAsync(int employeeCode, string? address, CancellationToken cancellationToken)
        {
            Account = Account with { SecurityVersion = Guid.NewGuid() };
            return Task.CompletedTask;
        }

        public Task AuditAsync(int? employeeCode, string eventName, string? address, CancellationToken cancellationToken)
        {
            AuditEvents.Add(eventName);
            return Task.CompletedTask;
        }
    }
}
