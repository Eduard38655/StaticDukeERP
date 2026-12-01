namespace DukeERP.Application.Modules.WhereHouse.Vehiculos;

public sealed record VehiculoDto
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

    public string DesMar { get; init; } = string.Empty;

    public string DesMod { get; init; } = string.Empty;

    public string DesCol { get; init; } = string.Empty;

    public string NomCli { get; init; } = string.Empty;
}
