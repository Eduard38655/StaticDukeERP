using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace DukeERP.Api.IntegrationTests;

internal static class DevelopmentSqlReadOnlyTestSettings
{
    internal const string EnableVariable = "DUKEERP_ENABLE_SQL_READONLY_TESTS";
    internal const string NotEnabled = "Las pruebas SQL están deshabilitadas. Sólo se habilitan expresamente con DUKEERP_ENABLE_SQL_READONLY_TESTS=1.";
    internal const string MissingConnection = "Falta la conexión optativa de la prueba SQL. No se abrirá ninguna conexión.";
    internal const string DevelopmentUnavailable = "No se pudo verificar la configuración efectiva autorizada de Development. No se abrirá ninguna conexión.";
    internal const string InvalidConnection = "La configuración SQL no es válida. No se abrirá ninguna conexión.";
    internal const string DevelopmentMismatch = "La conexión optativa no coincide con la configuración efectiva autorizada de Development. No se abrirá ninguna conexión.";

    internal static string? GetSkipReason(string connectionVariable)
    {
        var enabled = Environment.GetEnvironmentVariable(EnableVariable);
        var candidate = Environment.GetEnvironmentVariable(connectionVariable);
        if (!string.Equals(enabled, "1", StringComparison.Ordinal)) return NotEnabled;
        if (string.IsNullOrWhiteSpace(candidate)) return MissingConnection;
        return Evaluate(enabled, candidate, ReadDevelopmentConnection());
    }

    // Pure validation: parsing and comparison never create or open a SqlConnection.
    internal static string? Evaluate(string? enabled, string? candidate, string? developmentConnection)
    {
        if (!string.Equals(enabled, "1", StringComparison.Ordinal)) return NotEnabled;
        if (string.IsNullOrWhiteSpace(candidate)) return MissingConnection;
        if (string.IsNullOrWhiteSpace(developmentConnection)) return DevelopmentUnavailable;
        try
        {
            var actual = new SqlConnectionStringBuilder(candidate);
            var expected = new SqlConnectionStringBuilder(developmentConnection);
            return actual.EquivalentTo(expected) ? null : DevelopmentMismatch;
        }
        catch (ArgumentException)
        {
            // Parser exceptions can contain connection data; expose only a fixed reason.
            return InvalidConnection;
        }
        catch (FormatException) { return InvalidConnection; }
        catch (OverflowException) { return InvalidConnection; }
    }

    // Uses the same JSON provider semantics as Development, but only synthetic inputs in unit tests.
    internal static string? ResolveEffectiveConnection(string developmentJson, string? userSecretsJson)
    {
        try
        {
            using var development = new MemoryStream(Encoding.UTF8.GetBytes(developmentJson));
            using var secrets = userSecretsJson is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(userSecretsJson));
            var builder = new ConfigurationBuilder().AddJsonStream(development);
            if (secrets is not null) builder.AddJsonStream(secrets);
            var configuration = builder.Build();
            using var configurationLifetime = configuration as IDisposable;
            return configuration.GetConnectionString("Duke");
        }
        catch (JsonException) { return null; }
        catch (FormatException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    private static string? ReadDevelopmentConnection()
    {
        try
        {
            for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            {
                if (!File.Exists(Path.Combine(directory.FullName, "DukeERP.slnx"))) continue;
                var path = Path.Combine(directory.FullName, "src", "Presentation", "Api", "DukeERP.Api", "appsettings.Development.json");
                // Program belongs to the API assembly. Its generated UserSecretsId comes from
                // DukeERP.Api.csproj, matching the authorized Development override source.
                // Intentionally omit base/Production files, environment providers and CLI overrides.
                var configuration = new ConfigurationBuilder()
                    .AddJsonFile(path, optional: false, reloadOnChange: false)
                    .AddUserSecrets<Program>(optional: true)
                    .Build();
                using var configurationLifetime = configuration as IDisposable;
                return configuration.GetConnectionString("Duke");
            }
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (JsonException) { return null; }
        catch (FormatException) { return null; }
        catch (InvalidOperationException) { return null; }
        return null;
    }
}
