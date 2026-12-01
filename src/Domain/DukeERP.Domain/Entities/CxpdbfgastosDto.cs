using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record CxpdbfgastosDto
{
    public int Codgas { get; set; }
    public string Desgas { get; set; }=string.Empty;
    public int Nulo { get; set; }
    public int? ItbisProporcionalidad { get; set; }
}
