using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Inventory;



public sealed record ProveedorDto
{
    public int CodSup { get; init; }

    public string NomSup { get; init; } = string.Empty;

    public string DirSup { get; init; } = string.Empty;

    public string TelSup { get; init; } = string.Empty;

    public string RncSup { get; init; } = string.Empty;
}
