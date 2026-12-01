namespace DukeERP.Application.Modules.Color;

public sealed record ColorDto
{
    public int CodCol { get; init; }

    public string DesCol { get; init; } = string.Empty;

    public int Nulo { get; init; }
}
