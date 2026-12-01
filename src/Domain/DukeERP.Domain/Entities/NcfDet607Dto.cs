namespace DukeERP.Domain.Entities;

public class NcfDet607Dto
{
    public int Numreg { get; set; }                      // int NOT NULL
    public string RncCli { get; set; } = null!;          // char(15) NOT NULL
    public int Tipreg { get; set; }                      // int NOT NULL
    public DateTime Fecfac { get; set; }                 // datetime NOT NULL
    public string Ncfreg { get; set; } = null!;          // char(19) NOT NULL
    public string Ncfmod { get; set; } = null!;          // char(19) NOT NULL
    public decimal Monitb { get; set; }                  // numeric(18,2) NOT NULL
    public decimal Monfac { get; set; }                  // numeric(18,2) NOT NULL
    public int Ordreg { get; set; }                      // int NOT NULL
    public string Numref { get; set; } = null!;          // char(10) NOT NULL
    public int Tiptra { get; set; }                      // int NOT NULL
    public string NomCli { get; set; } = null!;          // varchar(80) NOT NULL
    public string? TipoIngreso { get; set; }             // char(2) NULL
    public DateTime? FechaRetencion { get; set; }        // datetime NULL
    public decimal? ItbisRetenido { get; set; }          // numeric(18,2) NULL
    public decimal? ItbisPercibido { get; set; }         // numeric(18,2) NULL
    public decimal? RetencionRenta { get; set; }         // numeric(18,2) NULL
    public decimal? IsrPercibido { get; set; }           // numeric(18,2) NULL
    public decimal? SelectivoConsumo { get; set; }       // numeric(18,2) NULL
    public decimal? OtrosImpuestosTasa { get; set; }     // numeric(18,2) NULL
    public decimal? PropinaLey { get; set; }             // numeric(18,2) NULL
    public decimal? VentaEfectivo { get; set; }          // numeric(18,2) NULL
    public decimal? VentaCheque { get; set; }            // numeric(18,2) NULL
    public decimal? VentaTarjeta { get; set; }           // numeric(18,2) NULL
    public decimal? VentaCredito { get; set; }           // numeric(18,2) NULL
    public decimal? VentaBonos { get; set; }             // numeric(18,2) NULL
    public decimal? VentaPermuta { get; set; }           // numeric(18,2) NULL
    public decimal? VentaOtrasFormas { get; set; }       // numeric(18,2) NULL
}
