using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public class CxcDebCreDto
{
    public string Numreg { get; set; } = null!;          // char(10) NOT NULL
    public DateTime Fecreg { get; set; }                 // datetime NOT NULL
    public string Numfac { get; set; } = null!;          // char(10) NOT NULL
    public int Codcli { get; set; }                      // int NOT NULL
    public int TipReg { get; set; }                      // int NOT NULL
    public string? Horreg { get; set; }                  // varchar(10) NULL
    public string Refreg { get; set; } = null!;          // char(20) NOT NULL
    public string Conreg { get; set; } = null!;          // nvarchar(100) NOT NULL
    public decimal Totitb { get; set; }                  // numeric(18,2) NOT NULL
    public decimal Totreg { get; set; }                  // numeric(18,2) NOT NULL
    public string Ncfreg { get; set; } = null!;          // char(19) NOT NULL
    public string Ncffac { get; set; } = null!;          // char(19) NOT NULL
    public int Codven { get; set; }                      // int NOT NULL
    public int Codusu { get; set; }                      // int NOT NULL
    public string Codtra { get; set; } = null!;          // char(10) NOT NULL
    public decimal Balcli { get; set; }                  // numeric(18,2) NOT NULL
    public int Nulo { get; set; }                        // int NOT NULL
    public DateTime Feccan { get; set; }                 // datetime NOT NULL
    public string Notcan { get; set; } = null!;          // nvarchar(200) NOT NULL
    public int Usucan { get; set; }                      // int NOT NULL
    public int Tipcre { get; set; }                      // int NOT NULL
    public decimal Totgra { get; set; }                  // numeric(18,2) NOT NULL
    public decimal Totexe { get; set; }                  // numeric(18,2) NOT NULL
    public decimal Monimp { get; set; }                  // numeric(18,2) NOT NULL
    public int? Tipdoc { get; set; }                     // int NULL
    public byte? Moneda { get; set; }                    // tinyint NULL (default 1)
    public DateTime? FechaRegistro { get; set; }         // datetime NULL (default getdate())
    public decimal? Tasa { get; set; }                   // numeric(18,2) NULL (default 1)
    public string? Rnccli { get; set; }                  // nvarchar(15) NULL
    public string? EncfTrackid { get; set; }             // varchar(50) NULL
    public string? EncfEstatus { get; set; }             // varchar(20) NULL
    public string? EncfCodigoSeguridad { get; set; }     // varchar(10) NULL
    public DateTime? EncfFechaFirma { get; set; }        // datetime NULL
    public DateTime? FecVenNcf { get; set; }             // datetime NULL
    public int? Sucursal { get; set; }                   // int NULL
    public decimal? Totgraesp { get; set; }              // numeric(18,2) NULL
}
