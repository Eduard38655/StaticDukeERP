using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Api.Common;
using DukeERP.Api.Modules.Accounting.Contracts;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Modules.Accounting;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace DukeERP.Api.Modules.Accounting;

[ApiController]
[Route("api/accounting")]
[Produces("application/json")]
public sealed class AccountingController(IAccountingQueries queries, IAccountingCommands commands) : ControllerBase
{
    [RequireAccess(600, Capability.Consultar)]
    [HttpGet("accounts", Name = "GetAccounts")]
    public async Task<IActionResult> Accounts(CancellationToken cancellationToken) => Ok(await queries.GetAccountsAsync(cancellationToken));

    [RequireAccess(601, Capability.Consultar)]
    [HttpGet("entry-types", Name = "GetEntryTypes")]
    public async Task<IActionResult> EntryTypes(CancellationToken cancellationToken) => Ok(await queries.GetEntryTypesAsync(cancellationToken));

    [RequireAccess(602, Capability.Consultar)]
    [HttpGet("periods", Name = "GetPeriods")]
    public async Task<IActionResult> Periods(CancellationToken cancellationToken) => Ok(await queries.GetPeriodsAsync(cancellationToken));

    [RequireAccess(676, Capability.Consultar)]
    [HttpGet("journal-entries", Name = "GetJournalEntries")]
    public async Task<IActionResult> JournalEntries([FromQuery] DateTime desde, [FromQuery] DateTime hasta, CancellationToken cancellationToken)
    {
        // Sin fechas llegaría DateTime.MinValue y SQL Server rechaza el parámetro datetime (500).
        if (desde == default || hasta == default || hasta < desde)
            return Error.Validation("Accounting.InvalidFilter", "Indique la fecha inicial y final del rango.").ToProblemResult(HttpContext);
        return Ok(await queries.GetJournalEntriesWithLinesAsync(desde, hasta, cancellationToken));
    }

    [RequireAccess(626, Capability.Crear)]
    [HttpPost("journal-entries", Name = "CreateJournalEntry")]
    public async Task<IActionResult> CreateJournalEntry([FromBody] CreateJournalEntryRequest request, CancellationToken cancellationToken)
    {
        var lines = request.Lineas.Select(line => new JournalEntryLine(line.Cuenta, line.Debito, line.Credito, line.Orden)).ToList();
        var command = new CreateJournalEntryCommand(request.Fecha, request.Referencia, request.TipoEntrada,
            request.Concepto, request.Concepto2, request.Concepto3, request.NumeroNcf, request.CodigoUsuario, lines);
        var result = await commands.CreateJournalEntryAsync(command, cancellationToken);
        return result.IsSuccess ? Ok(new CreateJournalEntryResponse(result.Value!)) : result.Error.ToProblemResult(HttpContext);
    }

    [RequireAccess(631, Capability.Crear)]
    [HttpPost("fiscal-closes", Name = "CreateFiscalClose")]
    public async Task<IActionResult> CreateFiscalClose([FromBody] CreateFiscalCloseRequest request, CancellationToken cancellationToken)
    {
        
        var result = await commands.CreateFiscalCloseAsync(new CreateFiscalCloseCommand(request.Periodo, request.CodigoUsuario, request.Observaciones), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToProblemResult(HttpContext);
    }
}
