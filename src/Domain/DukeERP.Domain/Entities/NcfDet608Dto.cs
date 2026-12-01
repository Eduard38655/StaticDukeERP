namespace DukeERP.Domain.Entities;

public class NcfDet608Dto
{
    public int Numreg { get; set; }                      // int NOT NULL
    public DateTime Fecfac { get; set; }                 // datetime NOT NULL
    public string Ncfreg { get; set; } = null!;          // char(19) NOT NULL
    public int Ordreg { get; set; }                      // int NOT NULL
    public string Numfac { get; set; } = null!;          // char(10) NOT NULL
    public int CodTip { get; set; }                      // int NOT NULL
    public string NomNcf { get; set; } = null!;          // varchar(50) NOT NULL
    public string Notcan { get; set; } = null!;          // varchar(200) NOT NULL
    public DateTime? Feccan { get; set; }                // datetime NULL
}
