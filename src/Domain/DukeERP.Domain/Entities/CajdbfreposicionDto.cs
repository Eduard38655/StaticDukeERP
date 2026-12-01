using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public class CajdbfreposicionDto
{
    public int Numrep { get; set; }
    public DateTime Fecreg { get; set; }
    public string Horreg { get; set; }=string.Empty;
    public DateTime Feccan { get; set; }
    public int Usucan { get; set; }
    public string Notcan { get; set; } = string.Empty;
    public int Nulo { get; set; }
    public int Codusu { get; set; }
    public decimal Totreg { get; set; }
    public int Regban { get; set; }
    public int Sucursal { get; set; }
    public string? Comrep { get; set; }
    public string? Numegr { get; set; }
    public string? Codtra { get; set; }
}

public class CajdbfdetreposicionDto
{
    public int Numrep { get; set; }
    public string Numreg { get; set; } = string.Empty;
    public DateTime Fecreg { get; set; }
    public int Codsup { get; set; }
    public decimal Monreg { get; set; }
    public string Ncfreg { get; set; } = string.Empty;
}
