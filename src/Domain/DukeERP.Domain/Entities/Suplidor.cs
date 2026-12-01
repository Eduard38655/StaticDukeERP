namespace DukeERP.Domain.Entities;

public sealed record Suplidor
{
    public int Codsup { get; init; }
    public string NomSup { get; init; } = string.Empty;
    public string DirSup { get; init; } = string.Empty;
    public string TelSup { get; init; } = string.Empty;
    public int CodCiu { get; init; }
    public int CodTip { get; init; }
    public int CodCon { get; init; }
    public string RncSup { get; init; } = string.Empty;
    public string CelSup { get; init; } = string.Empty;
    public string FaxSup { get; init; } = string.Empty;
    public string EmaSup { get; init; } = string.Empty;
    public string RepSup { get; init; } = string.Empty;
    public int NoItbi { get; init; }
    public int CodGas { get; init; }
    public int Nulo { get; init; }
    public string CueCon { get; init; } = string.Empty;
    public string CueGas { get; init; } = string.Empty;
    public int? RetIsr { get; init; }
    public int? RetItbis { get; init; }
    public string? RefSup { get; init; }
    public int? CodTipRet { get; init; }
    public int? SupTar { get; init; }
    public string? ObsSup { get; init; }
}
