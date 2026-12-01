namespace DukeERP.Application.Modules.Customers;

public sealed record CustomerDepartmentDiscountDto(int DepartmentId, decimal DiscountPercent);

public sealed record CreateCustomerDto
{
    public string Nomcli { get; init; } = string.Empty;
    public string Dircli { get; init; } = string.Empty;
    public string Telcli { get; init; } = string.Empty;
    public string Celcli { get; init; } = string.Empty;
    public string Emacli { get; init; } = string.Empty;
    public string Rnccli { get; init; } = string.Empty;
    public int Codciu { get; init; }
    public int Codtip { get; init; }
    public int Codcon { get; init; }
    public decimal Limcre { get; init; }
    public IReadOnlyList<CustomerDepartmentDiscountDto> Discounts { get; init; } = [];
}
