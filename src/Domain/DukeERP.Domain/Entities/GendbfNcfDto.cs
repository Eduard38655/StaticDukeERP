namespace DukeERP.Domain.Entities;

public class GendbfNcfDto
{
    public int Numero { get; set; }                      // int NOT NULL - PK
    public string TipoNcf { get; set; } = null!;         // char(2) NOT NULL
    public string Descripcion { get; set; } = null!;     // nvarchar(100) NOT NULL
    public string Serie { get; set; } = null!;           // char(1) NOT NULL
    public int Secuencia { get; set; }                   // int NOT NULL
    public int Final { get; set; }                       // int NOT NULL
    public DateTime? FecVenNcf { get; set; }             // datetime NULL
    public int? UsoVentas { get; set; }                  // int NULL
    public int? AlertaRestando { get; set; }             // int NULL
}
