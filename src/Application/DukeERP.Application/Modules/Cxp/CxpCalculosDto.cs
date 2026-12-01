namespace DukeERP.Application.Modules.Cxp;

public sealed record CxpCalculosDto
{
    public decimal SuplidoresSaldo { get; set; }
    public decimal Vencer { get; set; }
    public decimal Vencido { get; set; }
    public decimal TotalPagar { get; set; }
}

