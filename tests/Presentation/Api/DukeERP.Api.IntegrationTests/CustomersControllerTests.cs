using DukeERP.Api.Modules.Customers;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Customers;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class CustomersControllerTests
{
    [Fact]
    public async Task InsertCustomerReturnsCreatedCustomerWithoutRouteGeneration()
    {
        var customer = new CustomerDto
        {
            Codcli = 49754,
            Nomcli = "CLIENTE DE PRUEBA"
        };
        var controller = new CustomersController(new StubCustomerQueries(customer));

        var result = await controller.InsertCustomer(
            new CreateCustomerDto { Nomcli = customer.Nomcli },
            CancellationToken.None);

        var created = Assert.IsType<CreatedResult>(result);
        Assert.Equal("/api/customers/get-customer/49754", created.Location);
        Assert.Same(customer, created.Value);
    }

    private sealed class StubCustomerQueries(CustomerDto customer) : ICustomerQueries
    {
        public Task<CustomerDto?> InsertCustomerAsync(
            CreateCustomerDto customerToCreate,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<CustomerDto?>(customer);
        }

        public Task<PagedResult<CustomerDto>> GetAllCustomer(
            string? search,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> DeleteCustomerByIdAsync(
            int CustomerId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<CustomerDto?> GetCustomerByIdAsync(
            int CustomerId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> UpdateCustomerAsync(
            int CustomerId,
            UpdateCustomerDto customerToUpdate,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<CustomerCatalogsDto> GetCatalogsAsync(
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<RncLookupDto> LookupRncAsync(
            string rnc,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
