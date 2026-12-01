namespace DukeERP.Domain.Entities;

public class Ncf608Dto
{
    public int Numreg { get; set; }                      // int NOT NULL - PK
    public string RncEmp { get; set; } = null!;          // char(15) NOT NULL
    public DateTime Fecreg { get; set; }                 // datetime NOT NULL
    public string Perenv { get; set; } = null!;          // char(7) NOT NULL
    public int Canreg { get; set; }                      // int NOT NULL
    public string NomEmp { get; set; } = null!;          // varchar(70) NOT NULL
    public int Codusu { get; set; }                      // int NOT NULL
}
