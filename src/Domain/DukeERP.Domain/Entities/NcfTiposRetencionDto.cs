using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public class NcfTiposRetencionDto
{
    public int Codtip { get; set; }                      // int NOT NULL - PK
    public string Destip { get; set; } = null!;          // nvarchar(150) NOT NULL
    public int Nulo { get; set; }                        // int NOT NULL
}
