namespace DukeERP.Domain.Entities;

public sealed record BandbfSolicitudDto
{
    public string Numsol { get; set; } = string.Empty;
    public DateTime Fecsol { get; set; }
    public int Codsup { get; set; }
    public string? Horsol { get; set; }
    public decimal Totsol { get; set; }
    public string? Codtra { get; set; }
    public int Codusu { get; set; }
    public int Nulo { get; set; }
    public int Codcue { get; set; }
    public DateTime Feccan { get; set; }
    public int Usucan { get; set; }
    public string? Notcan { get; set; }
    public string? Consol { get; set; }
    public string? Nomben { get; set; }
    public long? Numche { get; set; }
    public int Numreg { get; set; }
    public decimal Totretisr { get; set; }
    public decimal Totretitb { get; set; }
    public byte? Tipsol { get; set; }
    public int? Sucursal { get; set; }
}

public sealed record BandbfdetsolicitudDto
{
    public string Numsol { get; set; } = null!;          // nchar(10) NOT NULL
    public string Numreg { get; set; } = null!;          // nchar(10) NOT NULL
    public decimal Monpag { get; set; }                  // numeric(18,2) NOT NULL
    public string Refreg { get; set; } = null!;          // nchar(20) NOT NULL
    public decimal Monretitb { get; set; }               // numeric(18,4) NOT NULL
    public decimal Mondes { get; set; }                  // numeric(18,4) NOT NULL
    public decimal Monretisr { get; set; }               // numeric(18,2) NOT NULL
}
