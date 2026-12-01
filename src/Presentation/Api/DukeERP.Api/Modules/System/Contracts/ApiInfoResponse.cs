namespace DukeERP.Api.Modules.System.Contracts;

public sealed record ApiInfoResponse(
    string Name,
    string Version,
    string Environment,
    DateTime UtcTime);
