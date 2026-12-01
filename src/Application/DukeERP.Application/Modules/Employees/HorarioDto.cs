using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Employees;

public sealed record HorarioDto
{
    public int CodHor { get; init; }
    public string DesHor { get; init; } = string.Empty;
    public string EntMan { get; init; } = string.Empty;
    public string EntTar { get; init; } = string.Empty;
    public string SalMan { get; init; } = string.Empty;
    public string SalTar { get; init; } = string.Empty;
    public int Nulo { get; init; }
}
