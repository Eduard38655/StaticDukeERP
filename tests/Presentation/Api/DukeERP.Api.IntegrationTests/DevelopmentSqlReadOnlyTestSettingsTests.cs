using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class DevelopmentSqlReadOnlyTestSettingsTests
{
    private const string FictionalDevelopment = "Server=fake-development.invalid;Database=fake_database;Integrated Security=True;Encrypt=True";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("true")]
    [InlineData(" 1")]
    [InlineData("1 ")]
    public void LiveSqlRequiresTheExactExplicitFlag(string? flag)
    {
        Assert.Equal(DevelopmentSqlReadOnlyTestSettings.NotEnabled,
            DevelopmentSqlReadOnlyTestSettings.Evaluate(flag, FictionalDevelopment, FictionalDevelopment));
    }

    [Fact]
    public void DefaultSettingsNeverEnableLiveSql()
    {
        Assert.Equal(DevelopmentSqlReadOnlyTestSettings.NotEnabled,
            DevelopmentSqlReadOnlyTestSettings.Evaluate(null, null, null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void ExplicitFlagStillRequiresAnOptInConnection(string? candidate)
    {
        Assert.Equal(DevelopmentSqlReadOnlyTestSettings.MissingConnection,
            DevelopmentSqlReadOnlyTestSettings.Evaluate("1", candidate, FictionalDevelopment));
    }

    [Fact]
    public void MissingDevelopmentCannotFallBackToTheCandidate()
    {
        Assert.Equal(DevelopmentSqlReadOnlyTestSettings.DevelopmentUnavailable,
            DevelopmentSqlReadOnlyTestSettings.Evaluate("1", FictionalDevelopment, null));
    }

    [Theory]
    [InlineData("not a connection string", FictionalDevelopment)]
    [InlineData("Server=fake-development.invalid;Connect Timeout=not-a-number", FictionalDevelopment)]
    [InlineData("Server=fake-development.invalid;Connect Timeout=999999999999999999999", FictionalDevelopment)]
    [InlineData(FictionalDevelopment, "not a connection string")]
    public void MalformedConnectionsReturnOnlyTheFixedReason(string candidate, string development)
    {
        Assert.Equal(DevelopmentSqlReadOnlyTestSettings.InvalidConnection,
            DevelopmentSqlReadOnlyTestSettings.Evaluate("1", candidate, development));
    }

    [Theory]
    [InlineData("Server=fake-other.invalid;Database=fake_database;Integrated Security=True;Encrypt=True")]
    [InlineData("Server=fake-development.invalid;Database=fake_other;Integrated Security=True;Encrypt=True")]
    [InlineData("Server=fake-development.invalid;Database=fake_database;User ID=fake_user;Password=fake_password;Encrypt=True")]
    public void AnyDifferentDevelopmentSettingKeepsLiveSqlDisabled(string candidate)
    {
        Assert.Equal(DevelopmentSqlReadOnlyTestSettings.DevelopmentMismatch,
            DevelopmentSqlReadOnlyTestSettings.Evaluate("1", candidate, FictionalDevelopment));
    }

    [Theory]
    [InlineData(FictionalDevelopment)]
    [InlineData("Data Source=fake-development.invalid;Initial Catalog=fake_database;Integrated Security=true;Encrypt=true")]
    public void ExplicitFlagAndEquivalentEffectiveDevelopmentSettingsAllowTheReadOnlyOptIn(string candidate)
    {
        Assert.Null(DevelopmentSqlReadOnlyTestSettings.Evaluate("1", candidate, FictionalDevelopment));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("{\"Unrelated\":{\"Value\":\"fake\"}}")]
    public void DevelopmentRemainsEffectiveWhenSecretsDoNotOverrideItsConnection(string? userSecretsJson)
    {
        var development = System.Text.Json.JsonSerializer.Serialize(new { ConnectionStrings = new { Duke = FictionalDevelopment } });
        Assert.Equal(FictionalDevelopment,
            DevelopmentSqlReadOnlyTestSettings.ResolveEffectiveConnection(development, userSecretsJson));
    }

    [Theory]
    [InlineData("{\"ConnectionStrings\":{\"Duke\":\"Server=fake-json.invalid;Database=fake_json;Integrated Security=True\"}}")]
    [InlineData("{\"ConnectionStrings:Duke\":\"Server=fake-json.invalid;Database=fake_json;Integrated Security=True\"}")]
    [InlineData("{\"connectionstrings:duke\":\"Server=fake-json.invalid;Database=fake_json;Integrated Security=True\"}")]
    public void UserSecretsOverrideDevelopmentUsingNestedOrFlatCaseInsensitiveKeys(string userSecretsJson)
    {
        const string expected = "Server=fake-json.invalid;Database=fake_json;Integrated Security=True";
        var development = System.Text.Json.JsonSerializer.Serialize(new { ConnectionStrings = new { Duke = FictionalDevelopment } });
        var effective = DevelopmentSqlReadOnlyTestSettings.ResolveEffectiveConnection(development, userSecretsJson);
        Assert.Equal(expected, effective);
        Assert.Null(DevelopmentSqlReadOnlyTestSettings.Evaluate("1", expected, effective));
        Assert.Equal(DevelopmentSqlReadOnlyTestSettings.DevelopmentMismatch,
            DevelopmentSqlReadOnlyTestSettings.Evaluate("1", FictionalDevelopment, effective));
        Assert.Equal(DevelopmentSqlReadOnlyTestSettings.NotEnabled,
            DevelopmentSqlReadOnlyTestSettings.Evaluate(null, expected, effective));
    }

    [Fact]
    public void AnAuthorizedSecretCanProvideTheConnectionWhenDevelopmentHasNoConnectionKey()
    {
        var secrets = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string> { ["ConnectionStrings:Duke"] = FictionalDevelopment });
        Assert.Equal(FictionalDevelopment,
            DevelopmentSqlReadOnlyTestSettings.ResolveEffectiveConnection("{}", secrets));
    }

    [Theory]
    [InlineData("{\"ConnectionStrings:Duke\":null}")]
    [InlineData("{\"ConnectionStrings\":{\"Duke\":\"\"}}")]
    public void AnExplicitNullOrEmptySecretDoesNotFallBackToTheDevelopmentConnection(string userSecretsJson)
    {
        var development = System.Text.Json.JsonSerializer.Serialize(new { ConnectionStrings = new { Duke = FictionalDevelopment } });
        var effective = DevelopmentSqlReadOnlyTestSettings.ResolveEffectiveConnection(development, userSecretsJson);
        Assert.Equal(DevelopmentSqlReadOnlyTestSettings.DevelopmentUnavailable,
            DevelopmentSqlReadOnlyTestSettings.Evaluate("1", FictionalDevelopment, effective));
    }

    [Theory]
    [InlineData("not-json", "{}")]
    [InlineData("{}", "not-json")]
    [InlineData("[]", "{}")]
    [InlineData("{}", "[]")]
    [InlineData("{}", "{\"ConnectionStrings:Duke\":\"fake-first\",\"ConnectionStrings\":{\"Duke\":\"fake-second\"}}")]
    public void MalformedOrAmbiguousJsonFailsClosedWithoutExposingItsValues(string developmentJson, string userSecretsJson)
    {
        Assert.Null(DevelopmentSqlReadOnlyTestSettings.ResolveEffectiveConnection(developmentJson, userSecretsJson));
    }

    [Fact]
    public void InvalidUserSecretsCannotSilentlyFallBackToAValidDevelopmentConnection()
    {
        var development = System.Text.Json.JsonSerializer.Serialize(new { ConnectionStrings = new { Duke = FictionalDevelopment } });
        var effective = DevelopmentSqlReadOnlyTestSettings.ResolveEffectiveConnection(development, "not-json");
        Assert.Equal(DevelopmentSqlReadOnlyTestSettings.DevelopmentUnavailable,
            DevelopmentSqlReadOnlyTestSettings.Evaluate("1", FictionalDevelopment, effective));
    }

    [Fact]
    public void AConnectionValueWithTheWrongTypeCannotEnableSql()
    {
        var effective = DevelopmentSqlReadOnlyTestSettings.ResolveEffectiveConnection("{}", "{\"ConnectionStrings:Duke\":123}");
        Assert.Equal(DevelopmentSqlReadOnlyTestSettings.InvalidConnection,
            DevelopmentSqlReadOnlyTestSettings.Evaluate("1", FictionalDevelopment, effective));
    }
}
