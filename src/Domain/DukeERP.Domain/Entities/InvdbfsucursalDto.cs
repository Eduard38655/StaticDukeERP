using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record InvdbfsucursalDto
{
    public int Codsuc { get; set; }
    public string Dessuc { get; set; } = string.Empty;
    public int Nulo { get; set; }
    public string? NomEmp { get; set; }
    public string? DirEmp { get; set; }
    public string? TelEmp { get; set; }
}
