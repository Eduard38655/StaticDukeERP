using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Users;

public sealed record PermisosDto
{
    public int PermisoId { get; set; }
    public string DescriptionSection { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanCreate { get; set; }
     

}
