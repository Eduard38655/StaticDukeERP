using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Departments;

public sealed record DepartamentoDto
{
    public int CodDep { get; init; }

    public string DesDep { get; init; } = string.Empty;

    public int Nulo { get; init; }

    public int porDes { get; init; }

}
