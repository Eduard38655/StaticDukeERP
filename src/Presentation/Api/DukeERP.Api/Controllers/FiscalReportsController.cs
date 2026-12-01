using System.Text;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.ContabilidadFiscal;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.NCF;
using DukeERP.Domain.Modules.Platform;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

/// <summary>
/// Formatos DGII 606/607/608: procesos 825/826/827 (vista previa y generación), consultas 875/876/877,
/// reportes 850/852/853 (impresión y TXT) y 851 Notas de crédito [04].
/// </summary>
[ApiController]
[Route("api/fiscal")]
[Produces("application/json")]
public sealed class FiscalReportsController(IFiscalPeriodService service) : ControllerBase
{
    [RequireAccess(825, Capability.Consultar)]
    [HttpGet("606/preview")]
    public Task<IActionResult> Preview606([FromQuery] string period, CancellationToken cancellationToken) => Preview(606, period, cancellationToken);

    [RequireAccess(826, Capability.Consultar)]
    [HttpGet("607/preview")]
    public Task<IActionResult> Preview607([FromQuery] string period, CancellationToken cancellationToken) => Preview(607, period, cancellationToken);

    [RequireAccess(827, Capability.Consultar)]
    [HttpGet("608/preview")]
    public Task<IActionResult> Preview608([FromQuery] string period, CancellationToken cancellationToken) => Preview(608, period, cancellationToken);

    [RequireAccess(825, Capability.Crear)]
    [HttpPost("606/generate")]
    public Task<IActionResult> Generate606([FromBody] FiscalPeriodRequest request, CancellationToken cancellationToken) => Generate(606, request, cancellationToken);

    [RequireAccess(826, Capability.Crear)]
    [HttpPost("607/generate")]
    public Task<IActionResult> Generate607([FromBody] FiscalPeriodRequest request, CancellationToken cancellationToken) => Generate(607, request, cancellationToken);

    [RequireAccess(827, Capability.Crear)]
    [HttpPost("608/generate")]
    public Task<IActionResult> Generate608([FromBody] FiscalPeriodRequest request, CancellationToken cancellationToken) => Generate(608, request, cancellationToken);

    [RequireAccess(875, Capability.Consultar)]
    [HttpGet("606/stored")]
    public Task<IActionResult> Stored606([FromQuery] string period, CancellationToken cancellationToken) => Stored(606, period, cancellationToken);

    [RequireAccess(876, Capability.Consultar)]
    [HttpGet("607/stored")]
    public Task<IActionResult> Stored607([FromQuery] string period, CancellationToken cancellationToken) => Stored(607, period, cancellationToken);

    [RequireAccess(877, Capability.Consultar)]
    [HttpGet("608/stored")]
    public Task<IActionResult> Stored608([FromQuery] string period, CancellationToken cancellationToken) => Stored(608, period, cancellationToken);

    [RequireAccess(850, Capability.Imprimir)]
    [HttpGet("606/report")]
    public Task<IActionResult> Report606([FromQuery] string period, CancellationToken cancellationToken) => Stored(606, period, cancellationToken);

    [RequireAccess(852, Capability.Imprimir)]
    [HttpGet("607/report")]
    public Task<IActionResult> Report607([FromQuery] string period, CancellationToken cancellationToken) => Stored(607, period, cancellationToken);

    [RequireAccess(853, Capability.Imprimir)]
    [HttpGet("608/report")]
    public Task<IActionResult> Report608([FromQuery] string period, CancellationToken cancellationToken) => Stored(608, period, cancellationToken);

    [RequireAccess(850, Capability.Imprimir)]
    [HttpGet("606/txt")]
    public Task<IActionResult> Txt606([FromQuery] string period, CancellationToken cancellationToken) => Txt(606, period, cancellationToken);

    [RequireAccess(852, Capability.Imprimir)]
    [HttpGet("607/txt")]
    public Task<IActionResult> Txt607([FromQuery] string period, CancellationToken cancellationToken) => Txt(607, period, cancellationToken);

    [RequireAccess(853, Capability.Imprimir)]
    [HttpGet("608/txt")]
    public Task<IActionResult> Txt608([FromQuery] string period, CancellationToken cancellationToken) => Txt(608, period, cancellationToken);

    [RequireAccess(851, Capability.Imprimir)]
    [HttpGet("credit-notes")]
    public async Task<IActionResult> GetCreditNotes([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken cancellationToken)
    {
        var result = await service.GetCreditNotesAsync(from, to, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    private async Task<IActionResult> Preview(int format, string period, CancellationToken cancellationToken)
    {
        var result = await service.PreviewAsync(format, period, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    private async Task<IActionResult> Generate(int format, FiscalPeriodRequest request, CancellationToken cancellationToken)
    {
        if (ActorClaims.Actor(User) is not { } actor) return Unauthorized();
        var result = await service.GenerateAsync(format, request.Periodo ?? "", actor, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    private async Task<IActionResult> Stored(int format, string period, CancellationToken cancellationToken)
    {
        var result = await service.GetStoredAsync(format, period, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    private async Task<IActionResult> Txt(int format, string period, CancellationToken cancellationToken)
    {
        var result = await service.ExportTxtAsync(format, period, cancellationToken);
        if (result.IsFailure) return result.Error.ToProblemResult(HttpContext);
        FiscalPeriodService.ParsePeriod(period, out var normalized);
        return File(Encoding.UTF8.GetBytes(result.Value!), "text/plain; charset=utf-8", $"DGII_F_{format}_{normalized}.txt");
    }
}
