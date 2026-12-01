using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Marca;

 

public sealed record MarcaDto
{
    public int CodMar { get; init; }

    public string DesMar { get; init; } = string.Empty;

    public int Nulo { get; init; }
}
