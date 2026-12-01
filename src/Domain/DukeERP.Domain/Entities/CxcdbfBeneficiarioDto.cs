using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed class CxcdbfBeneficiarioDto
{
    public int Codben { get; set; }                 // int NOT NULL
    public string Nomben { get; set; } = string.Empty; // nvarchar(200) NOT NULL
    public int Nulo { get; set; }                   // int NOT NULL
}
