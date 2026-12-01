using System;
using System.Collections.Generic;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace DukeERP.Application.Modules.Banks;

public sealed record BanksDto
{


    public int codban { get; set; }
    public string desban { get; set; } = string.Empty;
    public string rncban { get; set; } = string.Empty;
    public int nulo { get; set; }
}
 
