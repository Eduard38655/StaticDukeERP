namespace DukeERP.Domain.Entities;

public sealed record Modelo
{
    public int CodMar { get; init; }

    public int CodMod { get; init; }

    public string DesMod { get; init; } = string.Empty;

    public int Nulo { get; init; }
}
