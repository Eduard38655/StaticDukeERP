using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DukeERP.Application.Modules.Banks;

public sealed record BankAccount
{
    public int Codcue { get; set; }
    public string Numcue { get; set; } = string.Empty;
    public int Codban { get; set; }
    public string Descue { get; set; } = string.Empty;
    public string Dircue { get; set; } = string.Empty;
    public string Telcue { get; set; } = string.Empty;
    public string Gercue { get; set; } = string.Empty;
    public int Ultche { get; set; }
    public decimal Balini { get; set; }
    public DateTime Fecini { get; set; }
    public int Forche { get; set; }
    public int Tipcue { get; set; }
    public int Nulo { get; set; }
    public string Cuecon { get; set; } = string.Empty;
    public int? Codtar { get; set; }
    public int? Cuenta { get; set; }
    public int? Orden { get; set; }
    public int? Fornom { get; set; }
    public string? Cuepri { get; set; }

}

 
 
