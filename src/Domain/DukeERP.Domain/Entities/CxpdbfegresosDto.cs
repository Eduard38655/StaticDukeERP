using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record CxpdbfegresosDto
{
    public string Numreg { get; set; } = string.Empty;
    public DateTime Fecreg { get; set; }
    public string Refreg { get; set; } = string.Empty;
    public string Horreg { get; set; } = string.Empty;
    public string Nomsup { get; set; } = string.Empty;
    public decimal Totreg { get; set; }
    public string Codtra { get; set; } = string.Empty;
    public string Conreg { get; set; } = string.Empty;
    public int Nulo { get; set; }
    public DateTime Feccan { get; set; }
    public string Notcan { get; set; } = string.Empty;
    public int Usucan { get; set; }
    public int Codusu { get; set; }
    public string Comreg { get; set; } = string.Empty;
    public DateTime? FechaRegistro { get; set; }
    public decimal? Tasa { get; set; }
    public int? Moneda { get; set; }
    public int? Codsup { get; set; }
    public decimal? Balreg { get; set; }
    public byte? Tipreg { get; set; }
    public decimal? Totefe { get; set; }
    public decimal? Totche { get; set; }
    public decimal? Tottar { get; set; }
    public decimal? Tottra { get; set; }
    public long? Numche { get; set; }
    public int? Numregban { get; set; }
    public int? Numsol { get; set; }
    public decimal? Tototr { get; set; }
    public int? Sucursal { get; set; }
    public int? Faccer { get; set; }
}
