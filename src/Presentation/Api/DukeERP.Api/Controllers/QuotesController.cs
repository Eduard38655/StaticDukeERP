using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Application.Modules.Quotes;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/quotes")]
public sealed class QuotesController(IQuoteService service) : ControllerBase
{
    [RequireAccess(35, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await service.GetPagedAsync(search, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);
        return Ok(result);
    }

    [RequireAccess(10, Capability.Consultar)]
    [HttpGet("next-number")]
    public async Task<IActionResult> GetNextNumber(CancellationToken cancellationToken = default)
    {
        var number = await service.GetNextNumberAsync(cancellationToken);
        return Ok(new { number });
    }

    [RequireAccess(10, Capability.Consultar)]
    [HttpGet("formats")]
    public async Task<IActionResult> GetFormats(CancellationToken cancellationToken = default)
    {
        var formats = await service.GetFormatsAsync(cancellationToken);
        return Ok(formats);
    }

    [RequireAccess(35, Capability.Consultar)]
    [HttpGet("{number}")]
    public async Task<IActionResult> GetById(string number, CancellationToken cancellationToken = default)
    {
        var quote = await service.GetByNumberAsync(number, cancellationToken);
        return quote is null
            ? QuoteErrors.NotFound(number).ToProblemResult(HttpContext)
            : Ok(quote);
    }

    [RequireAccess(10, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] SaveQuoteCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? CreatedAtAction(nameof(GetById), new { number = result.Value.Number }, result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(10, Capability.Modificar)]
    [HttpPut("{number}")]
    public async Task<IActionResult> Update(
        string number,
        [FromBody] SaveQuoteCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.UpdateAsync(number, command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? Ok(result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(35, Capability.Cancelar)]
    [HttpPost("{number}/cancel")]
    public async Task<IActionResult> Cancel(
        string number,
        [FromBody] CancelQuoteCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await service.CancelAsync(number, command, cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? Ok(result.Value)
            : result.Error.ToProblemResult(HttpContext);
    }
    [RequireAccess(35, Capability.Imprimir)]
    [HttpGet("{number}/print")]
    public Task<IActionResult> GetForPrint(string number, CancellationToken cancellationToken) => GetById(number, cancellationToken);

}
