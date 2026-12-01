namespace DukeERP.Application.Modules.Unidad;

public sealed record UnidadDto
{
    public int CodUni { get; init; }

    public string DesUni { get; init; } = string.Empty;

    public string AbrUni { get; init; } = string.Empty;

    public int Nulo { get; init; }
}
