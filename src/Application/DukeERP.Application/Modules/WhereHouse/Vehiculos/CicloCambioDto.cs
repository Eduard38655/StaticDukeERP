namespace DukeERP.Application.Modules.WhereHouse.Vehiculos;

public sealed record CicloCambioDto
{
    public int CodCam { get; init; }

    public string DesCam { get; init; } = string.Empty;

    public int KmsCam { get; init; }

    public int MilCam { get; init; }

    public int TieCam { get; init; }

    public int Nulo { get; init; }
}
