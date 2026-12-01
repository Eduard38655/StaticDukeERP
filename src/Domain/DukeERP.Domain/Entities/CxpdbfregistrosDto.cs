using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record CxpdbfregistrosDto
{

    public string Numreg { get; set; } = string.Empty;
    public DateTime Fecreg { get; set; }
    public string Refreg { get; set; } = string.Empty;
    public int Codsup { get; set; }
    public decimal Totreg { get; set; }
    public decimal Balreg { get; set; }
    public string Ncfreg { get; set; } = string.Empty;
    public int Codgas { get; set; }
    public string Codtra { get; set; } = string.Empty;
    public decimal Totitb { get; set; }
    public string Horreg { get; set; } = string.Empty;
    public DateTime Fecven { get; set; }
    public int Codcon { get; set; }
    public string Notre1 { get; set; } = string.Empty;
    public string Notre2 { get; set; } = string.Empty;
    public string Notre3 { get; set; } = string.Empty;
    public int Nulo { get; set; }
    public int Ncfinf { get; set; }
    public DateTime Feccan { get; set; }
    public int Usucan { get; set; }
    public string Notcan { get; set; } = string.Empty;
    public int Codusu { get; set; }
    public decimal Tipreg { get; set; }
    public decimal? Monexe { get; set; }
    public int? Codisr { get; set; }
    public int? Coditb { get; set; }
    public decimal? Totretisr { get; set; }
    public decimal? Totretitb { get; set; }
    public int? Sucursal { get; set; }
    public int? Moneda { get; set; }
    public decimal? Tasa { get; set; }
    public int? Codtipret { get; set; }
    public decimal? ServicioGravado { get; set; }
    public decimal? ServicioExento { get; set; }
    public decimal? ServicioIsc { get; set; }
    public decimal? ServicioOtros { get; set; }
    public decimal? ServicioPropina { get; set; }
    public decimal? ServicioItbis { get; set; }
    public decimal? BienesGravado { get; set; }
    public decimal? BienesExento { get; set; }
    public decimal? BienesIsc { get; set; }
    public decimal? BienesOtros { get; set; }
    public decimal? BienesPropina { get; set; }
    public decimal? BienesItbis { get; set; }
    public int? Itbiscosto { get; set; }
    public DateTime? FechaRegistro { get; set; }
    public int? ItbisProporcionalidad { get; set; }
    public decimal? Balsup { get; set; }
    public string EncfEstatus { get; set; } = string.Empty;
    public string EncfCodigoSeguridad { get; set; } = string.Empty;
    public string EncfTrackid { get; set; } = string.Empty;
    public DateTime? EncfFechaFirma { get; set; }
    public DateTime? FecVenNcf { get; set; }
}
