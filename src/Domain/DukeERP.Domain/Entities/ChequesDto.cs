using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public class ChequesDto
{
    public string Numreg { get; set; } = string.Empty;
    public DateTime Fecreg { get; set; }
    public string Numfac { get; set; } = string.Empty;
    public string Nomcli { get; set; } = string.Empty;
    public string Ncfreg { get; set; } = string.Empty;
    public decimal Totitb { get; set; }
    public decimal Totreg { get; set; }
    public string Conreg { get; set; } = string.Empty;
    public int TipReg { get; set; }
    public string? Horreg { get; set; }
    public string Refreg { get; set; } = string.Empty;
    public string Ncffac { get; set; } = string.Empty;
    public DateTime FecFac { get; set; }
    public decimal TotFac { get; set; }
    public decimal Balreg { get; set; }
    public DateTime Fecven { get; set; }
    public int Nulo { get; set; }
    public string Codtra { get; set; } = string.Empty;
    public int Codusu { get; set; }
    public int Codven { get; set; }
    public string Dircli { get; set; } = string.Empty;
    public string Telcli { get; set; } = string.Empty;
    public int Codcli { get; set; }
    public decimal Balcli { get; set; }
}
