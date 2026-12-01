
namespace DukeERP.Application.Modules.Customers;

public sealed record UpdateCustomerDto
{
 
    public string Nomcli { get; init; } = string.Empty;
    public string Dircli { get; init; } = string.Empty;
    public string Telcli { get; init; } = string.Empty;
    public string Celcli { get; init; } = string.Empty;
    public string Faxcli { get; init; } = string.Empty;
    public string Emacli { get; init; } = string.Empty;
    public string Rnccli { get; init; } = string.Empty;

    public DateTime? Fecing { get; init; }

    public int Codciu { get; init; }
    public decimal? Limcre { get; init; }
}

