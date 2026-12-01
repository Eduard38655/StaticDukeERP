using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Customers;

public sealed record CustomerDto
{
    public int Codcli { get; init; }
    public string Nomcli { get; init; } = string.Empty;
    public string Dircli { get; init; } = string.Empty;
    public string Telcli { get; init; } = string.Empty;
    public int Codven { get; init; }
    public int Codciu { get; init; }
    public int Codtip { get; init; }
    public int Codrut { get; init; }
    public int Dianac { get; init; }
    public int Mesnac { get; init; }
    public int Noitbi { get; init; }
    public int Nocheq { get; init; }
    public int Cueinc { get; init; }
    public int Codcon { get; init; }
    public string Rnccli { get; init; } = string.Empty;
    public string Celcli { get; init; } = string.Empty;
    public string Faxcli { get; init; } = string.Empty;
    public int Tipncf { get; init; }
    public int Nulo { get; init; }
    public decimal Balcli { get; init; }
    public DateTime Fecing { get; init; }
    public string Emacli { get; init; } = string.Empty;
    public decimal Limcre { get; init; }
    public string Refcli { get; init; } = string.Empty;
    public string Repcli { get; init; } = string.Empty;
    public string Alecli { get; init; } = string.Empty;
    public decimal Monpag { get; init; }
    public DateTime Fecpag { get; init; }
    public string Numpag { get; init; } = string.Empty;
    public int? Codesec { get; init; }
}
