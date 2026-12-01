namespace DukeERP.Infrastructure.Persistence;

public sealed class SqlConnectionOptions
{
    public const string DefaultConnectionStringName = "Duke";

    public string ConnectionStringName { get; init; } = DefaultConnectionStringName;

    public string? ConnectionString { get; init; }
}
