using System;

namespace DukeERP.Application.Modules.Orders;

public sealed class PrefacturaDto
{
    public int CodEmp { get; set; }
    public string Empleado { get; set; } = string.Empty;
    public int CodCli { get; set; }
    public string Cliente { get; set; } = string.Empty;
    public int Codusu { get; set; }
    public string? Numfac { get; set; }
    public string Factura { get; set; } = string.Empty;
    public DateTime Fecfac { get; set; }
    public decimal Totfac { get; set; }
    public decimal Totdes { get; set; }
    public decimal Totitb { get; set; }
    public decimal Subtot { get; set; }
    public DateTime? Fecca { get; set; }
    public int Nulo { get; set; }
 

}
