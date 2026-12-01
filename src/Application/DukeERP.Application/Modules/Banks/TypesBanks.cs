using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Banks;

public sealed record TypesBanks
{
    public int Codtip { get; set; }
    public string Destip { get; set; } = string.Empty;
    public int Funtip { get; set; }
    public string Abrtip { get; set; } = string.Empty; // char(2)
    public int Ncftip { get; set; }
    public decimal Ultsec { get; set; }
    public int Vertip { get; set; }
    public int Nulo { get; set; }
    public string Cuecon { get; set; } = string.Empty;
    public string Tipent { get; set; } = string.Empty; // char(2)
    public int? Capint { get; set; }
    public int? SuplidorTarjeta { get; set; }

}
