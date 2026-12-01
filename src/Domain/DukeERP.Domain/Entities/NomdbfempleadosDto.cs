using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record NomdbfempleadosDto
{
    public int CodEmp { get; set; }
    public string Nomemp { get; set; } = string.Empty;
    public string Diremp { get; set; } = string.Empty;
    public string Telemp { get; set; } = string.Empty;
    public string Cedemp { get; set; } = string.Empty;
    public string Celemp { get; set; } = string.Empty;
    public int Coddep { get; set; }
    public int Codhor { get; set; }
    public string Claemp { get; set; } = string.Empty;   // char(10)
    public string Caremp { get; set; } = string.Empty;
    public decimal Sueemp { get; set; }
    public int Venemp { get; set; }
    public int Tipnom { get; set; }
    public int Tippag { get; set; }
    public string Refemp { get; set; } = string.Empty;
    public string Cueban { get; set; } = string.Empty;
    public decimal Cuopre { get; set; }
    public DateTime Fecing { get; set; }
    public DateTime Fecnac { get; set; }
    public int Sinafp { get; set; }
    public int Sinars { get; set; }
    public int Sinisr { get; set; }
    public int Nulo { get; set; }
    public decimal Balemp { get; set; }



    public int? Empmec { get; set; }
    public int? VacEmp { get; set; }
    public int? Codalm { get; set; }
    public string? Disemp { get; set; }

    public string? Nomusu { get; set; }

    public int? Pantalla { get; set; }
    public int? NumeroNomina { get; set; }
    public string? Motsal { get; set; }
    public string? EmaEmp { get; set; }
    public DateTime? Fecsal { get; set; }
    public string? Carnet { get; set; }
    public int? Tipemp { get; set; }
    public string? Codnac { get; set; }
    public string? Codcar { get; set; }
}
