namespace DukeERP.Domain.Entities;

public sealed record Vehiculo
{
    public int CodVeh { get; init; }

    public string PlaVeh { get; init; } = string.Empty;

    public int CodMar { get; init; }

    public int CodMod { get; init; }

    public int CodCol { get; init; }

    public int AnoVeh { get; init; }

    public int CodCli { get; init; }

    public int Nulo { get; init; }

    public string DesVeh { get; init; } = string.Empty;

    public int KmsCam { get; init; }

    public int TieCam { get; init; }

    public int? TipCam { get; init; }

    public int? Alerta { get; init; }
}
