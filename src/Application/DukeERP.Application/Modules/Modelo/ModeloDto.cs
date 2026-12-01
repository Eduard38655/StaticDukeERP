namespace DukeERP.Application.Modules.Modelo;

public sealed record ModeloDto
{
    public int CodMar { get; init; }

    public int CodMod { get; init; }

    public string DesMod { get; init; } = string.Empty;

    public int Nulo { get; init; }

    public string DesMar { get; init; } = string.Empty;
}

public sealed record ModeloMarcaDto
{
    public int CodMar { get; init; }

    public string DesMar { get; init; } = string.Empty;
}
