using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record ViewBanDetalleConciliacionDto
{
    public int Numcon { get; set; }
    public DateTime Feccon { get; set; }
    public int Codcue { get; set; }
    public decimal Totcon { get; set; }
    public int Codusu { get; set; }
    public DateTime Feccan { get; set; }
    public string Notcan { get; set; } = string.Empty;
    public int Usucan { get; set; }
    public int Nulo { get; set; }
    public int Numreg { get; set; }
    public string Estreg { get; set; } = string.Empty;
    public string Desban { get; set; } = string.Empty;
    public string Rncban { get; set; } = string.Empty;
    public string Numcue { get; set; } = string.Empty;
    public int Codban { get; set; }
    public string Descue { get; set; } = string.Empty;
    public string Dircue { get; set; } = string.Empty;
    public string Telcue { get; set; } = string.Empty;
    public string Gercue { get; set; } = string.Empty;
    public int Tipcue { get; set; }
    public decimal BalAnt { get; set; }
    public DateTime FecAnt { get; set; }
    public DateTime Fecreg { get; set; }
    public decimal Numche { get; set; }
    public int Codtip { get; set; }
    public decimal Totdeb { get; set; }
    public decimal Totcre { get; set; }
    public string Desreg { get; set; } = string.Empty;
    public string Abrtip { get; set; } = string.Empty;
    public string Destip { get; set; } = string.Empty;
    public int Funtip { get; set; }
}
