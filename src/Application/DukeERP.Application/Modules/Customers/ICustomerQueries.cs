using DukeERP.Application.Modules.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Customers;

public interface ICustomerQueries
{
    Task<PagedResult<CustomerDto>> GetAllCustomer(
       string? search, int page, int pageSize,
        CancellationToken cancellationToken = default
        );


    Task<bool> DeleteCustomerByIdAsync(
        int CustomerId,
        CancellationToken cancellationToken = default
    );

    Task<CustomerDto?> GetCustomerByIdAsync(
        int CustomerId,
        CancellationToken cancellationToken = default
    );
    Task<bool> UpdateCustomerAsync(
        int CustomerId,
        UpdateCustomerDto customer,
        CancellationToken cancellationToken = default
    );

    Task<CustomerCatalogsDto> GetCatalogsAsync(
        CancellationToken cancellationToken = default
    );

    Task<CustomerDto?> InsertCustomerAsync(
       CreateCustomerDto customer,
        CancellationToken cancellationToken = default
    );

    Task<RncLookupDto> LookupRncAsync(
        string rnc,
        CancellationToken cancellationToken = default
    );
}
