namespace DukeERP.Application.Modules.WhereHouse.Vehiculos;

public sealed record MantenimientoVehiculoDto
{
    public int CodMod { get; init; }

    public int AnoVeh { get; init; }

    public int AnoFin { get; init; }

    public int CodPro { get; init; }

    public int CanPro { get; init; }

    public int CodDep { get; init; }

    public string DesMod { get; init; } = string.Empty;

    public string DesPro { get; init; } = string.Empty;

    public string DesDep { get; init; } = string.Empty;

    public string Categoria { get; init; } = string.Empty;
}

public sealed record MantenimientoVehiculoInput
{
    public int CodMod { get; init; }

    public int AnoVeh { get; init; }

    public int AnoFin { get; init; }

    public int CodPro { get; init; }

    public int CanPro { get; init; }

    public int CodDep { get; init; }
}

public sealed record ProductoVehiculoDto
{
    public int CodPro { get; init; }

    public string DesPro { get; init; } = string.Empty;

    public int CodDep { get; init; }

    public string DesDep { get; init; } = string.Empty;
}

public sealed record MantenimientoVehiculoKey
{
    public int CodMod { get; init; }

    public int AnoVeh { get; init; }

    public int AnoFin { get; init; }

    public int CodPro { get; init; }

    public int CodDep { get; init; }
}
