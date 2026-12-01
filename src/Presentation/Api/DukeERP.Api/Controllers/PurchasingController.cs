using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.OperationalDocuments;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/purchasing")]
public sealed class PurchasingController(IOperationalDocumentQueries queries) : ControllerBase
{
    [RequireAccess(12, AlternativeCodes = new[] { 102 })]
    [HttpGet("orders")]
    public async Task<IActionResult> GetOrders([FromQuery] OperationalDocumentFilter filter, CancellationToken cancellationToken)
    {
        var result = await queries.GetAllAsync(OperationalDocumentKind.PurchaseOrder, filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(12, AlternativeCodes = new[] { 102 })]
    [HttpGet("orders/{number}")]
    public async Task<IActionResult> GetOrder(string number, CancellationToken cancellationToken)
    {
        var result = await queries.GetByIdAsync(OperationalDocumentKind.PurchaseOrder, number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(13, AlternativeCodes = new[] { 37 })]
    [HttpGet("receipts")]
    public async Task<IActionResult> GetReceipts([FromQuery] OperationalDocumentFilter filter, CancellationToken cancellationToken)
    {
        var result = await queries.GetAllAsync(OperationalDocumentKind.PurchaseReceipt, filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(13, AlternativeCodes = new[] { 37 })]
    [HttpGet("receipts/{number}")]
    public async Task<IActionResult> GetReceipt(string number, CancellationToken cancellationToken)
    {
        var result = await queries.GetByIdAsync(OperationalDocumentKind.PurchaseReceipt, number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(14, AlternativeCodes = new[] { 38 })]
    [HttpGet("returns")]
    public async Task<IActionResult> GetReturns([FromQuery] OperationalDocumentFilter filter, CancellationToken cancellationToken)
    {
        var result = await queries.GetAllAsync(OperationalDocumentKind.PurchaseReturn, filter, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(14, AlternativeCodes = new[] { 38 })]
    [HttpGet("returns/{number}")]
    public async Task<IActionResult> GetReturn(string number, CancellationToken cancellationToken)
    {
        var result = await queries.GetByIdAsync(OperationalDocumentKind.PurchaseReturn, number, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
