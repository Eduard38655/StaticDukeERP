namespace DukeERP.Domain.Entities;

public sealed record ColorVehiculo
{
    public int CodCol { get; init; }

    public string DesCol { get; init; } = string.Empty;

    public int Nulo { get; init; }
}
