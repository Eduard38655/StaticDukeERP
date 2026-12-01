namespace DukeERP.Domain.Entities;

public class BandbfDetConciliacionDto
{
    public int Numcon { get; set; }                      // int NOT NULL
    public int Numreg { get; set; }                      // int NOT NULL
    public decimal Mondeb { get; set; }                  // numeric(18,2) NOT NULL
    public decimal Moncre { get; set; }                  // numeric(18,2) NOT NULL
    public string Estreg { get; set; } = null!;          // char(1) NOT NULL
    public int Codtip { get; set; }                      // int NOT NULL
    public string Desreg { get; set; } = null!;          // nvarchar(70) NOT NULL
    public decimal? Numche { get; set; }                 // numeric(18,0) NULL
    public int Nulo { get; set; }                        // int NOT NULL
}
