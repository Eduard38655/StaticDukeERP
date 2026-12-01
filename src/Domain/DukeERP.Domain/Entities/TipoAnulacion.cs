namespace DukeERP.Domain.Entities;

public sealed record TipoAnulacion
{
    public int CodTip { get; init; }

    public string Destip { get; init; } = string.Empty;

    public int Nulo { get; init; }
}
