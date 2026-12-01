namespace DukeERP.Domain.Entities;

public class BandbfCuentasDto
{
    public int Codcue { get; set; }                      // int NOT NULL - PK
    public string Numcue { get; set; } = null!;          // char(20) NOT NULL
    public int Codban { get; set; }                      // int NOT NULL
    public string Descue { get; set; } = null!;          // char(100) NOT NULL
    public string Dircue { get; set; } = null!;          // char(100) NOT NULL
    public string Telcue { get; set; } = null!;          // char(100) NOT NULL
    public string Gercue { get; set; } = null!;          // char(100) NOT NULL
    public int Ultche { get; set; }                      // int NOT NULL (último cheque)
    public decimal Balini { get; set; }                  // numeric(18,2) NOT NULL
    public DateTime Fecini { get; set; }                 // datetime NOT NULL
    public int Forche { get; set; }                      // int NOT NULL (formato de cheque)
    public int Tipcue { get; set; }                      // int NOT NULL
    public int Nulo { get; set; }                        // int NOT NULL
    public string Cuecon { get; set; } = null!;          // char(25) NOT NULL (cuenta contable)
    public int? Codtar { get; set; }                     // int NULL
    public int? Cuenta { get; set; }                     // int NULL
    public int? Orden { get; set; }                      // int NULL (default 1)
    public int? Fornom { get; set; }                     // int NULL (default 1)
    public string? Cuepri { get; set; }                  // char(25) NULL (default '')
}
