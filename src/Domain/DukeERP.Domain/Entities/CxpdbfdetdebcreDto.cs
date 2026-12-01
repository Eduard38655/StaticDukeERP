namespace DukeERP.Domain.Entities;

public class CxpdbfdetdebcreDto
{
    public string Numreg { get; set; } = string.Empty;
    public string Numfac { get; set; } = string.Empty;

    public decimal Monreg { get; set; }
    public decimal Monitb { get; set; }
    public decimal Monimp { get; set; }

    public decimal? Monbalreg { get; set; }

    public decimal? MontoServicioGravado { get; set; }
    public decimal? MontoServicioExento { get; set; }
    public decimal? MontoServicioIsc { get; set; }
    public decimal? MontoServicioOtros { get; set; }
    public decimal? MontoServicioPropina { get; set; }
    public decimal? MontoServicioItbis { get; set; }

    public decimal? MontoBienesGravado { get; set; }
    public decimal? MontoBienesExento { get; set; }
    public decimal? MontoBienesIsc { get; set; }
    public decimal? MontoBienesOtros { get; set; }
    public decimal? MontoBienesPropina { get; set; }
    public decimal? MontoBienesItbis { get; set; }
}
