namespace DukeERP.Domain.Entities;

public sealed record CompatibilidadVehiculo
{
    public int CodMod { get; init; }

    public int AnoVeh { get; init; }

    public int AnoFin { get; init; }

    public int CodPro { get; init; }

    public int CanPro { get; init; }

    public int CodDep { get; init; }
}
