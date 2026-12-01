namespace DukeERP.Application.Modules.Suplidores;

public sealed record SuplidorDto
{
    public int CodSup { get; init; }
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
    public decimal BalSup { get; init; }
    public int CodGas { get; init; }
    public int Nulo { get; init; }
    public DateTime FecIng { get; init; }
    public string CueCon { get; init; } = string.Empty;
    public string CueGas { get; init; } = string.Empty;
    public int? RetIsr { get; init; }
    public int? RetItbis { get; init; }
    public string? RefSup { get; init; }
    public int? CodTipRet { get; init; }
    public int? SupTar { get; init; }
    public string? ObsSup { get; init; }
    public string DesCiu { get; init; } = string.Empty;
    public string DesTip { get; init; } = string.Empty;
    public string DesCon { get; init; } = string.Empty;
    public string DesGas { get; init; } = string.Empty;
    public string DesTipRet { get; init; } = string.Empty;
    public string DesCueCon { get; init; } = string.Empty;
    public string DesCueGas { get; init; } = string.Empty;
}

public sealed record CatalogoSuplidorDto(int Codigo, string Descripcion);

public sealed record CuentaSuplidorDto(string Codigo, string Descripcion);

public sealed record CatalogosSuplidorDto(
    IReadOnlyList<CatalogoSuplidorDto> Ciudades,
    IReadOnlyList<CatalogoSuplidorDto> Tipos,
    IReadOnlyList<CatalogoSuplidorDto> Conceptos,
    IReadOnlyList<CatalogoSuplidorDto> Gastos,
    IReadOnlyList<CatalogoSuplidorDto> TiposRetencion,
    IReadOnlyList<CuentaSuplidorDto> Cuentas);
