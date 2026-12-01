using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record CxdbfdetpagosDto
{

    public string Numpag { get; set; } = string.Empty;
    public string Numreg { get; set; } = string.Empty;
    public decimal Monpag { get; set; }
    public decimal Mondes { get; set; }
    public decimal Monretitb { get; set; }
    public long Descue { get; set; }
    public decimal Monretisr { get; set; }
}
