using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record ViewBancheques
{

    public string Numreg { get; set; } = string.Empty;
    public DateTime Fecreg { get; set; }
    public string numche { get; set; } = string.Empty;
    public decimal Totcred { get; set; }
    public string Desreg { get; set; } = string.Empty;
    public string notre1 { get; set; } = string.Empty;
    public string notre2 { get; set; } = string.Empty;
    public string notre3 { get; set; } = string.Empty;

    public int nulo { get; set; }
    public string numcue { get; set; } = string.Empty;
    public string Desban { get; set; } = string.Empty;

    public string Descue { get; set; } = string.Empty;

    public string Ccodcue { get; set; } = string.Empty;
    public decimal Cmondeb { get; set; }
    public decimal Cmoncre { get; set; }
    public string Cdescue { get; set; } = string.Empty;
    public string rncban { get; set; } = string.Empty;
    public int CodCue { get; set; }
    public string CodTra { get; set; } = string.Empty;

}

