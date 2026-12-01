namespace DukeERP.Domain.Entities;

public class NcfEncfSecuenciaDto
{
    public int IdRegistro { get; set; }                  // int NOT NULL
    public DateTime Fecha { get; set; }                  // datetime NOT NULL
    public string Hora { get; set; } = null!;            // char(10) NOT NULL
    public string NumeroSolicitud { get; set; } = null!; // varchar(15) NOT NULL
    public string NumeroAutorizacion { get; set; } = null!; // varchar(15) NOT NULL
    public string TipoNcf { get; set; } = null!;         // char(2) NOT NULL
    public string Serie { get; set; } = null!;           // char(1) NOT NULL
    public int NcfAprobados { get; set; }                // int NOT NULL
    public int Inicio { get; set; }                      // int NOT NULL
    public int Fin { get; set; }                         // int NOT NULL
    public int Secuencia { get; set; }                   // int NOT NULL
    public DateTime FecVenNcf { get; set; }              // datetime NOT NULL
    public int Usuario { get; set; }                     // int NOT NULL
    public DateTime FechaRegistro { get; set; }          // datetime NOT NULL
    public int Nulo { get; set; }                        // int NOT NULL
}
