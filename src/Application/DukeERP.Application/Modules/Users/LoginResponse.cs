using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Users;

public sealed record LoginResponse
{

    public int EmployeeCode {  get; set; }
    public string UserName { get; set; } = string.Empty;
    public string? Role { get; set; } = string.Empty;

}
