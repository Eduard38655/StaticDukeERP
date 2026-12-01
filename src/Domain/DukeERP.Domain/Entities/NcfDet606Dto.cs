namespace DukeERP.Domain.Entities;

public class NcfDet606Dto
{
    public int Numreg { get; set; }                      // int NOT NULL
    public string RncSup { get; set; } = null!;          // char(11) NOT NULL
    public int Tipfac { get; set; }                      // int NOT NULL
    public DateTime Fecfac { get; set; }                 // datetime NOT NULL
    public decimal Monfac { get; set; }                  // numeric(18,2) NOT NULL
    public decimal Monitb { get; set; }                  // numeric(18,2) NOT NULL
    public int Ordreg { get; set; }                      // int NOT NULL
    public int Tipobs { get; set; }                      // int NOT NULL
    public DateTime Fecpag { get; set; }                 // datetime NOT NULL
    public decimal Itbret { get; set; }                  // numeric(18,2) NOT NULL
    public string Commod { get; set; } = null!;          // char(19) NOT NULL
    public string Numdoc { get; set; } = null!;          // char(10) NOT NULL
    public string Reffac { get; set; } = null!;          // char(15) NOT NULL
    public int Tipreg { get; set; }                      // int NOT NULL
    public string NomSup { get; set; } = null!;          // nvarchar(70) NOT NULL
    public string? Tipo { get; set; }                    // nvarchar(50) NULL
    public decimal? Totret { get; set; }                 // numeric(18,2) NULL
    public int? Forpag { get; set; }                     // int NULL
    public decimal? Monpro { get; set; }                 // numeric(12,2) NULL
    public decimal? Monotros { get; set; }               // numeric(12,2) NULL
    public decimal? Monimpsel { get; set; }              // numeric(12,2) NULL
    public decimal? Monisrper { get; set; }              // numeric(12,2) NULL
    public int? Codtipret { get; set; }                  // int NULL
    public decimal? Monitbcom { get; set; }              // numeric(12,2) NULL
    public decimal? Monitbade { get; set; }              // numeric(12,2) NULL
    public decimal? Monitbcos { get; set; }              // numeric(12,2) NULL
    public decimal? Monitbpro { get; set; }              // numeric(12,2) NULL
    public decimal? Montobie { get; set; }               // numeric(12,2) NULL
    public decimal? Montoser { get; set; }               // numeric(12,2) NULL
    public decimal? Isrret { get; set; }                 // numeric(12,2) NULL
    public string? Ncfreg { get; set; }                  // char(19) NULL
    public int? ItbisProporcionalidad { get; set; }      // int NULL
}
