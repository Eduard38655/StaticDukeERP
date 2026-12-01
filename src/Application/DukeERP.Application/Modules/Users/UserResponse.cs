using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Users;

public sealed record UserResponse(

   LoginResponse? Usuario,
    List<PermisosDto> Permisos

    );

