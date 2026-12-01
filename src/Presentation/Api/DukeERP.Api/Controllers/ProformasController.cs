using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Facturacion;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// ProFormas de CxC. Sin programa propio en invdbfprogramas: se usan REGISTROS DE FACTURAS de CxC [inferido] —
/// proceso 45 (crear/modificar/anular) y consulta 59 / reporte 51 (ver e imprimir).
/// </summary>
[ApiController]
[Route("api/proformas")]
public sealed class ProformasController(ProformaService service) : ControllerBase
{
    [RequireAccess(59, AlternativeCodes = new[] { 45, 51 })]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await service.ListAsync(search, from, to, page, pageSize, cancellationToken));

    [RequireAccess(45, AlternativeCodes = new[] { 59 })]
    [HttpGet("concepts")]
    public async Task<IActionResult> GetConcepts(CancellationToken cancellationToken) => Ok(await service.ConceptsAsync(cancellationToken));

    [RequireAccess(59, AlternativeCodes = new[] { 45, 51 })]
    [HttpGet("{number:int}")]
    public async Task<IActionResult> GetById(int number, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(59, Capability.Imprimir, AlternativeCodes = new[] { 45, 51 })]
    [HttpGet("{number:int}/print")]
    public async Task<IActionResult> Print(int number, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(45, Capability.Crear)]
    [HttpPost("preview")]
    public IActionResult Preview([FromBody] SaveProformaCommand command)
    {
        var result = ProformaService.Calculate(command);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(45, Capability.Crear)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveProformaCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(command, cancellationToken);
        return result.IsSuccess ? Created($"/api/proformas/{result.Value}", new { number = result.Value }) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(45, Capability.Modificar)]
    [HttpPut("{number:int}")]
    public async Task<IActionResult> Update(int number, [FromBody] SaveProformaCommand command, CancellationToken cancellationToken)
    {
        var result = await service.UpdateAsync(number, command, cancellationToken);
        return result.IsSuccess ? Ok(new { number = result.Value }) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(45, Capability.Cancelar)]
    [HttpPost("{number:int}/cancel")]
    public async Task<IActionResult> Cancel(int number, [FromBody] CancelDocumentCommand command, CancellationToken cancellationToken)
    {
        var result = await service.CancelAsync(number, command, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
