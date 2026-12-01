using DukeERP.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Cxp;

public sealed record CxpUnionRegister(
    CxpdbfregistrosDto registro,
    CxpDatosResponse Datos,
    CxpCalculosDto Calculo
    );


