using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public record Marca
{
    public int codmar { get; set; }
    public string desmar { get; set; } = string.Empty;
    public bool nulo { get; set; }

}
