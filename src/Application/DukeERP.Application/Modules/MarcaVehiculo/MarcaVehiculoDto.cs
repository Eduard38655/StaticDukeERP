namespace DukeERP.Application.Modules.MarcaVehiculo;

public sealed record MarcaVehiculoDto
{
    public int CodMar { get; init; }

    public string DesMar { get; init; } = string.Empty;

    public int Nulo { get; init; }
}
