using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record InvdbfmonedasDto
{
    public int Codmon { get; set; }
    public string Desmon { get; set; } = string.Empty;
    public string Abrmon { get; set; } = string.Empty;
    public decimal Tasmon { get; set; }
    public int Nulo { get; set; }
    public string? CodigoIso { get; set; }
}
