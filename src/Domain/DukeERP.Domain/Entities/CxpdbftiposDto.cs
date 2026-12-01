using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record CxpdbftiposDto
{
    public int Codtip { get; set; }
    public string Destip { get; set; } = string.Empty;
    public int Nulo { get; set; }
}
