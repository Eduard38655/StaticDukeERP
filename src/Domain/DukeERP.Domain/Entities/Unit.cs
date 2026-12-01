using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record Unit
{
    public int CodUni { get; init; }

    public string DesUni { get; init; } = string.Empty;

    public string AbrUni { get; init; } = string.Empty;

    public int Nulo { get; init; }
}

 
