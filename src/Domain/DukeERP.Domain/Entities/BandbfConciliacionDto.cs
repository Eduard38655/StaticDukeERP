namespace DukeERP.Domain.Entities;

public class BandbfConciliacionDto
{
    public int Numcon { get; set; }                      // int NOT NULL - PK
    public DateTime Feccon { get; set; }                 // datetime NOT NULL
    public int Codcue { get; set; }                      // int NOT NULL
    public decimal Totcon { get; set; }                  // numeric(18,2) NOT NULL
    public int Codusu { get; set; }                      // int NOT NULL
    public DateTime Feccan { get; set; }                 // datetime NOT NULL
    public string Notcan { get; set; } = null!;          // nvarchar(70) NOT NULL
    public int Usucan { get; set; }                      // int NOT NULL
    public int Nulo { get; set; }                        // int NOT NULL
    public decimal BalAnt { get; set; }                  // numeric(18,2) NOT NULL
    public DateTime FecAnt { get; set; }                 // datetime NOT NULL
    public DateTime? FechaRegistro { get; set; }         // datetime NULL (default getdate())
    public decimal? BalanceTransito { get; set; }        // numeric(18,2) NULL
    public decimal? BalanceLibro { get; set; }           // numeric(18,2) NULL
    public int? Sucursal { get; set; }                   // int NULL
}
