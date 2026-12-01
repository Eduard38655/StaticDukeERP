using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record CxpdbfdebcreDto
{

    public string Numreg { get; set; }= string.Empty;
    public DateTime Fecreg { get; set; }
    public int Codsup { get; set; }
    public int Codusu { get; set; }
    public string Horreg { get; set; } = string.Empty;
    public decimal Totreg { get; set; }
    public string Codtra { get; set; } = string.Empty;
    public string Conreg { get; set; } = string.Empty;
    public string Ncf { get; set; } = string.Empty;
    public int Nulo { get; set; }
    public int Tipreg { get; set; }
    public string Refreg { get; set; } = string.Empty;
    public decimal Totitb { get; set; }
    public DateTime Feccan { get; set; }
    public int Usucan { get; set; }
    public string Notcan { get; set; } = string.Empty;
    public int Debcom { get; set; }
    public decimal Totimp { get; set; }
    public int? Sucursal { get; set; }
    public int? Moneda { get; set; }
    public decimal? Tasa { get; set; }
    public DateTime? FechaRegistro { get; set; }
    public string? Nomsup { get; set; }
}

