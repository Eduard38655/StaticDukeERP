using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Application.Modules.Customers;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Modules.Customers;

[ApiController]
[Route("api/customers")]
public sealed class CustomersController(ICustomerQueries queries) : ControllerBase
{
    [RequireAccess(39, Capability.Consultar)]
    [HttpGet("obtener-customers", Name = "GetAllClients")]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] int page, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {


        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 10 : Math.Min(pageSize, 100);
        return Ok(await queries.GetAllCustomer(search, page, pageSize, cancellationToken));




    }


    [RequireAccess(39, Capability.Cancelar)]
    [HttpDelete("delete-customer/{CustomerId:int}")]
    public async Task<IActionResult> DeleteCustomerById(
     [FromRoute] int CustomerId,
     CancellationToken cancellationToken)
    {
        var deleted = await queries.DeleteCustomerByIdAsync(
            CustomerId,
            cancellationToken
        );

        if (!deleted)
        {
            return NotFound(new
            {
                success = false,
                message = "Cliente no encontrado"
            });
        }

        return Ok(new
        {
            success = true
        });
    }


    [RequireAccess(39, Capability.Consultar)]
    [HttpGet("get-customer/{CustomerId:int}")]
    public async Task<IActionResult> GetCustomerByIdAsync(
        [FromRoute] int CustomerId,
        CancellationToken cancellationToken)
    {
        var customer = await queries.GetCustomerByIdAsync(
            CustomerId,
            cancellationToken
        );

        if (customer == null)
        {
            return NotFound(new
            {
                success = false,
                message = "Cliente no encontrado"
            });
        }

        return Ok(customer);
    }

    [RequireAccess(39, Capability.Consultar)]
    [HttpGet("catalogs")]
    public async Task<IActionResult> GetCatalogs(CancellationToken cancellationToken)
    {
        return Ok(await queries.GetCatalogsAsync(cancellationToken));
    }

    [RequireAccess(39, Capability.Modificar)]
    [HttpPatch("update-customer/{customerId:int}")]
    public async Task<IActionResult> UpdateCustomer(
    int customerId,
    [FromBody] UpdateCustomerDto customer,
    CancellationToken cancellationToken)
    {
        if (customer.Limcre is < 0)
        {
            return BadRequest(new { success = false, message = "El límite de crédito no puede ser negativo." });
        }

        var actualizado = await queries.UpdateCustomerAsync(
            customerId,
            customer,
            cancellationToken
        );

        if (!actualizado)
        {
            return NotFound(new
            {
                success = false,
                message = "Cliente no encontrado"
            });
        }

        return Ok(new
        {
            success = true
        });
    }

    [RequireAccess(39, Capability.Consultar)]
    [HttpGet("lookup-rnc")]
    public async Task<IActionResult> LookupRnc(
        [FromQuery] string rnc,
        CancellationToken cancellationToken)
    {
        return Ok(await queries.LookupRncAsync(rnc, cancellationToken));
    }

    [RequireAccess(39, Capability.Crear)]
    [HttpPost("insert-customer")]
    public async Task<IActionResult> InsertCustomer(
        [FromBody] CreateCustomerDto customer,
        CancellationToken cancellationToken)
    {
        var created = await queries.InsertCustomerAsync(
            customer,
            cancellationToken
        );

        if (created is null)
        {
            return BadRequest(new
            {
                success = false,
                message = "Revisa los datos, catálogos y descuentos del cliente."
            });
        }

        return Created($"/api/customers/get-customer/{created.Codcli}", created);
    }
}
