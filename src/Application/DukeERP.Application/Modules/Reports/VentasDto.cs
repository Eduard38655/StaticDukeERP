using System;

namespace DukeERP.Application.Modules.Reports;

public sealed record VentasDto
{
    public string Numfac { get; set; } = string.Empty;
    public DateTime Fecfac { get; set; }
    public string Reffac { get; set; } = string.Empty;
    public decimal Totfac { get; set; }
    public decimal Totdes { get; set; }
    public int Codcli { get; set; }
    public int Codcon { get; set; }
    public int Tipfac { get; set; }
    public int Codven { get; set; }
    public string Horfac { get; set; } = string.Empty;
    public DateTime Venfac { get; set; }
    public decimal Totitb { get; set; }
    public decimal Totefe { get; set; }
    public decimal Totche { get; set; }
    public decimal Tottar { get; set; }
    public decimal Totvou { get; set; }
    public string Nomcli { get; set; } = string.Empty;
    public string Rnccli { get; set; } = string.Empty;
    public decimal Totfle { get; set; }
    public int Codusu { get; set; }
    public decimal Totcos { get; set; }
    public string Ncffac { get; set; } = string.Empty;
    public string Comfac { get; set; } = string.Empty;
    public decimal Subtot { get; set; }
    public int Nulo { get; set; }
    public string Codtra { get; set; } = string.Empty;
    public DateTime Feccan { get; set; }
    public string Notcan { get; set; } = string.Empty;
    public int Usucan { get; set; }
    public string NotPag { get; set; } = string.Empty;
    public int Faccob { get; set; }
    public decimal Medpon { get; set; }
    public decimal Totdev { get; set; }
    public int Numvou { get; set; }
    public decimal Totade { get; set; }
    public int? Venlub { get; set; }
    public string? Numpla { get; set; }
    public decimal Totcam { get; set; }
    public string Emacli { get; set; } = string.Empty;
    public string Telcli { get; set; } = string.Empty;
    public string Desveh { get; set; } = string.Empty;
    public decimal? Kmscam { get; set; }
    public DateTime? Tiecam { get; set; }
    public int Emp001 { get; set; }
    public int Emp002 { get; set; }
    public int Emp003 { get; set; }
    public int? Codanu { get; set; }
    public int? Concepto { get; set; }
    public int? Factura { get; set; }
    public decimal? Creaut { get; set; }
    public string? Cerrado { get; set; }
    public decimal? Cancuo { get; set; }
    public decimal? Devuelta { get; set; }
    public decimal? Totret { get; set; }
    public int? Faccer { get; set; }
    public int? Moneda { get; set; }
    public int? Codrut { get; set; }
    public int? Codalm { get; set; }
    public int? Codtrans { get; set; }
    public string? Dircli { get; set; }
    public string? Numorden { get; set; }
    public string? Pascos { get; set; }
    public decimal? Totgra2 { get; set; }
    public decimal? Totgraesp { get; set; }
    public decimal? Totgra { get; set; }
    public decimal? Totexe { get; set; }
    public decimal? Tottra { get; set; }
    public DateTime? FecVenNcf { get; set; }
    public decimal? Balcli { get; set; }
    public DateTime? Fechacobro { get; set; }
    public int? Contraentrega { get; set; }
    public decimal? Tasa { get; set; }
    public string? ReferenciaProceso { get; set; }
    public int? Sucursal { get; set; }
    public int? Numdep { get; set; }
    public decimal? Totcom { get; set; }
    public string? Numcaj { get; set; }
    public DateTime? FechaRegistro { get; set; }
    public string? EncfTrackid { get; set; }
    public string? EncfEstatus { get; set; }
    public decimal? TotalIsrRetenido { get; set; }
    public decimal? TotalItbisRetenido { get; set; }
    public string? EnvioNombre { get; set; }
    public string? EnvioDireccion { get; set; }
    public string? EnvioSector { get; set; }
    public string? EnvioTelefono { get; set; }
    public string? EncfCodigoSeguridad { get; set; }
    public int? ProductoDespacho { get; set; }
    public DateTime? EncfFechaFirma { get; set; }
    public string? Numnif { get; set; }
    public decimal? Porley { get; set; }
    public decimal? Tototr { get; set; }
    public decimal? Tardebito { get; set; }
    public decimal? Totcar { get; set; }
    public decimal? Donacion { get; set; }
    public decimal? Propina { get; set; }
    public byte? Norma0707 { get; set; }



}
