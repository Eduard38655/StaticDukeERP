namespace DukeERP.Domain.Entities;

public class Ncf606Dto
{
    public int Numreg { get; set; }                      // int NOT NULL
    public string RncEmp { get; set; } = null!;          // char(11) NOT NULL
    public DateTime Fecreg { get; set; }                 // datetime NOT NULL
    public string Perenv { get; set; } = null!;          // char(6) NOT NULL
    public int Canreg { get; set; }                      // int NOT NULL
    public string NomEmp { get; set; } = null!;          // nvarchar(70) NOT NULL
    public decimal Totreg { get; set; }                  // numeric(18,2) NOT NULL
    public decimal Totitb { get; set; }                  // numeric(18,2) NOT NULL
    public int Codusu { get; set; }                      // int NOT NULL
    public decimal? Totretitb { get; set; }              // numeric(18,2) NULL
    public decimal? Totretisr { get; set; }              // numeric(18,2) NULL
}
