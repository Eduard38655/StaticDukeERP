using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Banks;

public sealed record BankRegister
{
    public int Numreg { get; set; }
    public DateTime Fecreg { get; set; }
    public decimal? Numche { get; set; }
    public int Codcue { get; set; }   // FK a bandbfcuentas.codcue
    public string? Numcue { get; set; }
    public string? Descue { get; set; }
    public string? Banco { get; set; }
    public int Codtip { get; set; }   // FK a bandbftipos.codtip
    public decimal Totdeb { get; set; }
    public decimal Totcre { get; set; }
    public int Impche { get; set; }
    public string Notre1 { get; set; } = string.Empty;
    public string Notre2 { get; set; } = string.Empty;
    public string Notre3 { get; set; } = string.Empty;
    public int Nulo { get; set; }
    public string Codtra { get; set; } = string.Empty;
    public string Ncfreg { get; set; } = string.Empty;
    public DateTime Feccan { get; set; }
    public string Notcan { get; set; } = string.Empty;
    public int Usucan { get; set; }
    public string Estreg { get; set; } = string.Empty; // char(1)
    public int Marcar { get; set; }
    public int Regini { get; set; }
    public int Proceso { get; set; }
    public int Codusu { get; set; }
    public string? Ncfmod { get; set; }
    public decimal? Totcap { get; set; }
    public decimal? Totint { get; set; }
    public byte? Cheend { get; set; }
    public decimal? Totretisr { get; set; }
    public decimal? Totretitb { get; set; }
    public int? Sucursal { get; set; }
    public string? Tipent { get; set; }
    public string? Desreg { get; set; }
    public decimal? Tasa { get; set; }
    public decimal? Totcom { get; set; }
    public int? Codsup { get; set; }
    public DateTime? FechaRegistro { get; set; }
}
