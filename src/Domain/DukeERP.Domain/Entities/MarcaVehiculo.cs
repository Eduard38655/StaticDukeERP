namespace DukeERP.Domain.Entities;

public sealed record MarcaVehiculo
{
    public int CodMar { get; init; }

    public string DesMar { get; init; } = string.Empty;

    public int Nulo { get; init; }
}
