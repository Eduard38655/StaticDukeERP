namespace DukeERP.Application.Modules.Inventory;

public sealed record InventoryDto
{
    public int CodPro { get; init; }

    public string DesPro { get; init; } = string.Empty;

    public decimal ExiPro { get; init; }

    public decimal CosPro { get; init; }

    public string RefPro { get; init; } = string.Empty;

    public string BarPro { get; init; } = string.Empty;

    public int CodUni { get; init; }

    public int CodMar { get; init; }

    public int CodDep { get; init; }

    public int MaxPro { get; init; }

    public int MinPro { get; init; }

    public int TipPro { get; init; }

    public int CodSup { get; init; }

    public string LocPro { get; init; } = string.Empty;

    public int ItbPro { get; init; }

    public decimal BenCon { get; init; }

    public decimal BenCre { get; init; }

    public decimal BenEsp { get; init; }

    public decimal PreCon { get; init; }

    public decimal PreCre { get; init; }

    public decimal PreEsp { get; init; }

    public decimal DesMax { get; init; }

    public decimal PreCom { get; init; }

    public decimal MonCom { get; init; }

    public int TipCom { get; init; }

    public int Nulo { get; init; }

    public decimal PrePro { get; init; }

    // Relaciones
    public string DesUni { get; init; } = string.Empty;

    public string AbrUni { get; init; } = string.Empty;

    public string DesMar { get; init; } = string.Empty;

    public string DesDep { get; init; } = string.Empty;

    public string NomSup { get; init; } = string.Empty;
}
