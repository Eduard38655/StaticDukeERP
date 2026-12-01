namespace DukeERP.Domain.Entities;

public class NcfEncfTiposDto
{
    public string TipoNcf { get; set; } = null!;         // char(2) NOT NULL - PK
    public string Serie { get; set; } = null!;           // char(1) NOT NULL
    public string Descripcion { get; set; } = null!;     // nvarchar(100) NOT NULL
    public int? UsoVentas { get; set; }                  // int NULL
    public int AlertaRestando { get; set; }              // int NOT NULL
    public int PedirFecha { get; set; }                  // int NOT NULL
    public byte? NoEnviar { get; set; }                  // tinyint NULL
}
