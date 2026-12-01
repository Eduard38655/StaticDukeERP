using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record CxpdbfmenoresDto
{
    public int Numreg { get; set; }
    public DateTime Fecreg { get; set; }
    public int Codgas { get; set; }
    public decimal Totreg { get; set; }
    public int Canreg { get; set; }
    public int Nulo { get; set; }
    public DateTime Feccan { get; set; }
    public int Usucan { get; set; }
    public string Notcan { get; set; }=string.Empty;
    public string Notreg { get; set; } = string.Empty;
    public string Ncfreg { get; set; } = string.Empty;
    public int Codusu { get; set; }
    public string Codtra { get; set; } = string.Empty;
}
