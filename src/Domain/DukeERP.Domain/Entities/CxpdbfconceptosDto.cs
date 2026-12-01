using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record CxpdbfconceptosDto
{
    public int Codcon { get; set; }
    public string Descon { get; set; } = string.Empty;
    public int Nulo { get; set; }
}
