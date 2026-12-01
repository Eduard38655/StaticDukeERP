namespace DukeERP.Domain.Entities;

public sealed record Almacen
{
    public int CodAlm { get; init; }

    public string DesAlm { get; init; } = string.Empty;

    public int Nulo { get; init; }
}
