using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;


/*Pagos Adelante*/
public sealed class CxpdbfpagosDepositosDto
{
    public string Numpag { get; set; } = default!;
    public DateTime Fecpag { get; set; }
    public string? Refpag { get; set; }
    public int Codsup { get; set; }
    public int Sucursal { get; set; }
    public int Moneda { get; set; }
    public decimal Tasa { get; set; }
    public decimal Totpag { get; set; }
    public decimal Totdes { get; set; }
    public decimal? Totdep { get; set; }
    public decimal Balsup { get; set; }
    public decimal? Totretitb { get; set; }
    public decimal? Totretisr { get; set; }
    public string NotPag { get; set; } = default!;
    public string Compag { get; set; } = default!;
    public byte Nulo { get; set; }
    public DateTime? FechaRegistro { get; set; }

    
    public string? Nomsuplidor { get; set; }   // cxpdbfsuplidor.nomsup
    public string? Desmon { get; set; }   // invdbfmonedas.desmon
    public string? Dessuc { get; set; }   // invdbfsucursal.dessuc
    public string? NomUsuario { get; set; }   // nomdbfempleados.nomemp

     
    public decimal? TotalAplicado { get; set; }   
    public int? CantidadDocs { get; set; }   
}
