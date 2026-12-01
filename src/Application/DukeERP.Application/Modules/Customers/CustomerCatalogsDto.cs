namespace DukeERP.Application.Modules.Customers;

public sealed record CustomerCatalogOptionDto(int Code, string Description);

public sealed record CustomerCatalogsDto(
    IReadOnlyList<CustomerCatalogOptionDto> Conditions,
    IReadOnlyList<CustomerCatalogOptionDto> CustomerTypes,
    IReadOnlyList<CustomerCatalogOptionDto> Cities,
    IReadOnlyList<CustomerCatalogOptionDto> Departments);
