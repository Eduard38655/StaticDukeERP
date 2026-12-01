using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>15 Inventario inicial: captura, modificación de conteos y procesamiento (cierre).</summary>
[ApiController]
[Route("api/inventory/opening-balances")]
public sealed class OpeningInventoryProcessController(OpeningInventoryProcessService service) : ControllerBase
{
    [RequireAccess(15)]
    [HttpGet("{number}/editable")]
    public async Task<IActionResult> GetEditable(string number, CancellationToken cancellationToken)
    {
        var result = await service.GetEditableAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(15, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] OpeningCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(15, Capability.Modificar)]
    [HttpPut("{number}")]
    public async Task<IActionResult> Update(string number, [FromBody] OpeningCommand command, CancellationToken cancellationToken)
    {
        var result = await service.UpdateAsync(number, command, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(15, Capability.Modificar)]
    [HttpPost("{number}/process")]
    public async Task<IActionResult> Process(string number, CancellationToken cancellationToken)
    {
        var result = await service.ProcessAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
