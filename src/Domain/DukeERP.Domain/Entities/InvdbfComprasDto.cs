namespace DukeERP.Domain.Entities;

public sealed class InvdbfComprasDto
{
    public string Numfac { get; set; } = string.Empty;
    public DateTime Fecfac { get; set; }
    public string Reffac { get; set; } = string.Empty;
    public decimal Totfac { get; set; }
    public decimal Totdes { get; set; }
    public int Codsup { get; set; }
    public int Codcon { get; set; }
    public int Tipfac { get; set; }
    public string Horfac { get; set; } = string.Empty;
    public DateTime Venfac { get; set; }
    public decimal Totitb { get; set; }
    public decimal Totfle { get; set; }
    public int Codusu { get; set; }
    public decimal Totcos { get; set; }
    public string Ncffac { get; set; } = string.Empty;
    public string Comfac { get; set; } = string.Empty;
    public decimal Subtot { get; set; }
    public int Nulo { get; set; }
    public string Codtra { get; set; } = string.Empty;
    public DateTime? Feccan { get; set; }
    public string Notcan { get; set; } = string.Empty;
    public int? Usucan { get; set; }
    public int Codgas { get; set; }
    public int Codalm { get; set; }
    public int? Ordfac { get; set; }
    public int? Sucursal { get; set; }
    public decimal Totcxp { get; set; }
    public decimal Tasa { get; set; }
    public int Moneda { get; set; }
    public int? Cierre { get; set; }
    public decimal Sumfle { get; set; }
    public decimal Totdev { get; set; }
    public int? Tipitb { get; set; }
    public string Confac { get; set; } = string.Empty;
    public string Refreg { get; set; } = string.Empty;
    public string EncfTrackid { get; set; } = string.Empty;
    public string EncfEstatus { get; set; } = string.Empty;
    public string EncfCodigoSeguridad { get; set; } = string.Empty;
    public DateTime? EncfFechaFirma { get; set; }
    public decimal Totgra { get; set; }
    public decimal Totgraesp { get; set; }
    public decimal Totexe { get; set; }
    public DateTime? FecVenNcf { get; set; }
    public decimal Totalisrretenido { get; set; }
    public decimal Totalitbisretenido { get; set; }
    public DateTime? FechaRegistro { get; set; }
    public decimal TotalRecargo { get; set; }
    public string Conduce { get; set; } = string.Empty;
    public DateTime? Fecrec { get; set; }
}
