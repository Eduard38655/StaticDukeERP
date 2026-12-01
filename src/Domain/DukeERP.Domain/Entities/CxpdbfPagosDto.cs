using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record CxpdbfPagosDto
{
    public string Numpag { get; set; } = string.Empty;
    public DateTime Fecpag { get; set; }
    public int Codsup { get; set; }
    public string Horpag { get; set; } = string.Empty;
    public decimal Totpag { get; set; }
    public decimal Totdes { get; set; }
    public decimal Totretitb { get; set; }
    public decimal Totefe { get; set; }
    public decimal Totche { get; set; }
    public string Codtra { get; set; } = string.Empty;
    public int Codusu { get; set; }
    public int Nulo { get; set; }
    public long? Numche { get; set; }
    public int Numreg { get; set; }
    public DateTime Feccan { get; set; }
    public int Usucan { get; set; }
    public string Notcan { get; set; } = string.Empty;
    public string Numsol { get; set; } = string.Empty;
    public decimal Totretisr { get; set; }
    public string Notpag { get; set; } = string.Empty;
    public decimal Tottra { get; set; }
    public int? Numtar { get; set; }
    public decimal? Tottar { get; set; }
    public decimal? Totret { get; set; }
    public int? Moneda { get; set; }
    public int? Sucursal { get; set; }
    public decimal? Tasa { get; set; }
    public DateTime? FechaRegistro { get; set; }
}
