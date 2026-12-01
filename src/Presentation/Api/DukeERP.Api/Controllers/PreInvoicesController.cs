using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.PreInvoices;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Employees;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/pre-invoices")]
public sealed class PreInvoicesController(IPreInvoiceService service, IEmployeesQueries employees) : ControllerBase
{
    [RequireAccess(0, Capability.Consultar)]
    [HttpGet("employees")]
    public async Task<IActionResult> GetEmployees(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        var result = await employees.GetAllEmployeesAsync(null, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);
        var options = result.Items.Where(employee => employee.nulo == 0)
            .Select(employee => new PreInvoiceEmployeeDto(employee.codEmp, employee.nomEmp.Trim())).ToArray();
        return Ok(new PagedResult<PreInvoiceEmployeeDto>(options, result.Page, result.PageSize, result.TotalItems, result.TotalPages));
    }

    [RequireAccess(0, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] bool onlyOpen = false,
        CancellationToken cancellationToken = default)
    {
        var result = await service.GetPagedAsync(search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), onlyOpen, cancellationToken);
        return Ok(result);
    }

    /// <summary>Historial de facturas para F5 en Prefactura: por placa, cliente o modelo/año. Sin filtros devuelve vacío.</summary>
    [RequireAccess(0, Capability.Consultar)]
    [HttpGet("history")]
    public async Task<IActionResult> GetHistory(
        [FromQuery] string? plate,
        [FromQuery] string? client,
        [FromQuery] string? model,
        [FromQuery] int? year,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new PreInvoiceHistoryQuery { Plate = plate, Client = client, Model = model, Year = year };
        var result = await service.GetHistoryAsync(query, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);
        return Ok(result);
    }

    [RequireAccess(0, Capability.Consultar)]
    [HttpGet("history/{invoiceNumber}")]
    public async Task<IActionResult> GetHistoryInvoice(string invoiceNumber, CancellationToken cancellationToken = default)
    {
        var invoice = await service.GetHistoryInvoiceAsync(invoiceNumber, cancellationToken);
        return invoice is null
            ? PreInvoiceErrors.HistoryInvoiceNotFound(invoiceNumber).ToProblemResult(HttpContext)
            : Ok(invoice);
    }

    [RequireAccess(0, Capability.Consultar)]
    [HttpGet("{number:int}")]
    public async Task<IActionResult> GetById(int number, CancellationToken cancellationToken = default)
    {
        var preInvoice = await service.GetByNumberAsync(number, cancellationToken);
        return preInvoice is null
            ? PreInvoiceErrors.NotFound(number).ToProblemResult(HttpContext)
            : Ok(preInvoice);
    }

    [RequireAccess(0, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreatePreInvoiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? CreatedAtAction(nameof(GetById), new { number = result.Value.Number }, result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(0, Capability.Crear)]
    [HttpPost("web")]
    public async Task<IActionResult> CreateFromWeb(
        [FromBody] CreatePreInvoiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.CreateFromWebAsync(command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? CreatedAtAction(nameof(GetById), new { number = result.Value.Number }, result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(0, Capability.Modificar)]
    [HttpPut("{number:int}")]
    public async Task<IActionResult> Update(
        int number,
        [FromBody] CreatePreInvoiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.UpdateAsync(number, command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? Ok(result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(0, Capability.Modificar)]
    [HttpPost("{number:int}/close")]
    public async Task<IActionResult> Close(int number, CancellationToken cancellationToken = default)
    {
        var result = await service.CloseAsync(number, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? Ok(result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

}
