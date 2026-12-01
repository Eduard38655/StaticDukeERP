using DukeERP.Api.Common;
using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Application.Modules.Banks;
using DukeERP.Infrastructure.Modules.Banks;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/banks")]
public sealed class BanksController(
    IBanksQueries banksQueries) : ControllerBase
{
 

    [RequireAccess(402, Capability.Consultar)]
    [HttpGet("get-all-banks")]
    public async Task<IActionResult> GetBanks(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await banksQueries.GetBanksAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(402, Capability.Consultar)]
    [HttpGet("{bankId:int}")]
    public async Task<IActionResult> GetBankById(int bankId, CancellationToken cancellationToken)
    {
        var result = await banksQueries.GetBankByIdAsync(bankId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [RequireAccess(400, Capability.Consultar)]
    [HttpGet("accounts")]
    public async Task<IActionResult> GetAccounts(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await banksQueries.GetAccountsAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(400, Capability.Consultar)]
    [HttpGet("accounts/{accountId:int}")]
    public async Task<IActionResult> GetAccountById(int accountId, CancellationToken cancellationToken)
    {
        var result = await banksQueries.GetAccountByIdAsync(accountId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [RequireAccess(401, Capability.Consultar)]
    [HttpGet("account-types")]
    public async Task<IActionResult> GetAccountTypes(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await banksQueries.GetAccountTypesAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(401, Capability.Consultar)]
    [HttpGet("account-types/{typeId:int}")]
    public async Task<IActionResult> GetAccountTypeById(int typeId, CancellationToken cancellationToken)
    {
        var result = await banksQueries.GetAccountTypeByIdAsync(typeId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [RequireAccess(475, Capability.Consultar)]
    [HttpGet("registers")]
    public async Task<IActionResult> GetRegisters(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await banksQueries.GetRegistersAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [RequireAccess(475, Capability.Consultar)]
    [HttpGet("registers/{registerId:int}")]
    public async Task<IActionResult> GetRegisterById(int registerId, CancellationToken cancellationToken)
    {
        var result = await banksQueries.GetRegisterByIdAsync(registerId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    // invdbfmonedas no tiene programa legacy propio: 705 FECHA Y TASA (mantiene la tasa) y, para consultar,
    // también 400/425/475 de bancos [inferido; ver specs/migration/usuarios-seguridad-spec.md].
    [RequireAccess(CurrencyRules.ProgramaFechaTasa, Capability.Consultar, AlternativeCodes = new[] { 400, 425, 475 })]
    [HttpGet("currencies")]
    public async Task<IActionResult> GetCurrencies(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        return Ok(await banksQueries.GetCurrenciesAsync(search, page, pageSize, cancellationToken));
    }

    [RequireAccess(CurrencyRules.ProgramaFechaTasa, Capability.Consultar, AlternativeCodes = new[] { 400, 425, 475 })]
    [HttpGet("currencies/{currencyId:int}")]
    public async Task<IActionResult> GetCurrencyById(int currencyId, CancellationToken cancellationToken)
    {
        var result = await banksQueries.GetCurrencyByIdAsync(currencyId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [RequireAccess(403, Capability.Consultar)]
    [HttpGet("cards")]
    public async Task<IActionResult> GetCards(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        return Ok(await banksQueries.GetCardsAsync(search, page, pageSize, cancellationToken));
    }

    [RequireAccess(403, Capability.Consultar)]
    [HttpGet("cards/{cardId:int}")]
    public async Task<IActionResult> GetCardById(int cardId, CancellationToken cancellationToken)
    {
        var result = await banksQueries.GetCardByIdAsync(cardId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [RequireAccess(403, Capability.Crear)]
    [HttpPost("insert-targeta")]

    public async Task<IActionResult> InsertCard([FromBody] TypeCards cards, CancellationToken cancellationToken = default)
    {
        var consulta = await banksQueries.InsertarTargeta(cards, cancellationToken);
        if (consulta.Success)
        {
            return Ok(new { Message = consulta.Message, Success = consulta.Success });
        }
        return Conflict(new { Message = consulta.Message, Success = false });
    }

    [RequireAccess(403, Capability.Cancelar)]
    [HttpDelete("delete-targeta/{cardsId:int}")]
   public async Task<IActionResult> DeleteTargeta([FromRoute] int cardsId, CancellationToken cancellationToken = default)
    {
        var consulta = await banksQueries.DeleteTargeta(cardsId, cancellationToken);
        if (consulta.Success)
        {
            return Ok(new { Message = consulta.Message, Success = consulta.Success });
        }
        return Conflict(new { Message = consulta.Message, Success = false });
    }



    #region Modulo Banks


    #region Actualizar BANCO
    [RequireAccess(402, Capability.Modificar)]
    [HttpPut("update-bank/{bankId:int}")]
    public async Task<IActionResult> UpdateBank([FromRoute] int bankId, [FromBody] BanksDto banks, CancellationToken cancellationToken = default)
    {

        var consulta = await banksQueries.UpdateBank(bankId, banks, cancellationToken);


        if (consulta.Success)
        {
            return Ok(new { Message = consulta.Message, Success = consulta.Success });
        }

        
            return Ok(new { Message = consulta.Message, Success = consulta.Success });
    
    }
    #endregion



    #region Eliminar BANCO

    [RequireAccess(402, Capability.Cancelar)]
    [HttpDelete("{bankId:int}")]
    public async Task<IActionResult> DeleteBank([FromRoute] int bankId, CancellationToken cancellationToken = default)
    {
        var consulta = await banksQueries.DeleteBank(bankId, cancellationToken);

        if (consulta.Success)
        {
            return Ok(new { Message = consulta.Message, Success = consulta.Success });
        }
        return consulta.Success
            ? Ok(new { Message = consulta.Message, Success = true })
            : Conflict(new { Message = consulta.Message, Success = false });
    }

    #endregion


    #region Insertar Bank

  
    [RequireAccess(402, Capability.Crear)]
    [HttpPost("insert-bank")]
    public async Task<IActionResult> InsertBank([FromBody] BanksDto banks, CancellationToken cancellationToken = default)
    {

        var consulta = await banksQueries.InsertBank(banks, cancellationToken);


        if (consulta.Success)
        {
            return Ok(new { Message = consulta.Message, Success = consulta.Success });
        }


        return consulta.Success
            ? Ok(new { Message = consulta.Message, Success = true })
            : Conflict(new { Message = consulta.Message, Success = false });

    }
     
    #endregion

#endregion




    #region Modulo Account



    #region Actualizar Account

    [RequireAccess(400, Capability.Modificar)]
    [HttpPut("accounts/{accountId:int}")]
    public async Task<IActionResult> UpdateAccount(int accountId, [FromBody] BankAccount account, CancellationToken cancellationToken = default)
    {

        var consulta = await banksQueries.UpdateAccount(accountId, account, cancellationToken);


        if (consulta.Success)
        {
            return Ok(new { Message = consulta.Message, Success = consulta.Success });
        }


        return consulta.Success
            ? Ok(new { Message = consulta.Message, Success = true })
            : Conflict(new { Message = consulta.Message, Success = false });

    }

    #endregion

    [RequireAccess(401, Capability.Modificar)]
    [HttpPut("account-types/{typeId:int}")]
    public async Task<IActionResult> UpdateAccountType(int typeId, [FromBody] TypesBanks types, CancellationToken cancellationToken = default)
    {
        var result = await banksQueries.UpdateTypesAccount(typeId, types, cancellationToken);
        return result.Success
            ? Ok(new { Message = result.Message, Success = true })
            : Conflict(new { Message = result.Message, Success = false });
    }

    [RequireAccess(401, Capability.Crear)]
    [HttpPost("account-types")]
    public async Task<IActionResult> InsertAccountType([FromBody] TypesBanks types, CancellationToken cancellationToken = default)
    {
        var result = await banksQueries.InsertarTypesAccount(types, cancellationToken);
        return result.Success
            ? Ok(new { message = result.Message, success = true, typeId = result.TypeId })
            : Conflict(new { message = result.Message, success = false, typeId = (int?)null });
    }

    [RequireAccess(401, Capability.Cancelar)]
    [HttpDelete("account-types/{typeId:int}")]
    public async Task<IActionResult> DeleteAccountType(int typeId, CancellationToken cancellationToken = default)
    {
        var result = await banksQueries.DeleteTypesAccount(typeId, cancellationToken);
        return result.Success
            ? Ok(new { Message = result.Message, Success = true })
            : Conflict(new { Message = result.Message, Success = false });
    }

    [RequireAccess(CurrencyRules.ProgramaFechaTasa, Capability.Modificar)]
    [HttpPut("currencies/{currencyId:int}")]
    public async Task<IActionResult> UpdateCurrency(int currencyId, [FromBody] TypeCurrency currency, CancellationToken cancellationToken = default)
    {
        if (CurrencyRules.Validar(currency, currencyId) is { } invalido) return invalido.ToProblemResult(HttpContext);
        var result = await banksQueries.UpdateTypeCurrency(currencyId, CurrencyRules.Normalizar(currency), cancellationToken);
        return result.Success
            ? Ok(new { Message = result.Message, Success = true })
            : Conflict(new { Message = result.Message, Success = false });
    }

    [RequireAccess(CurrencyRules.ProgramaFechaTasa, Capability.Crear)]
    [HttpPost("currencies")]
    public async Task<IActionResult> InsertCurrency([FromBody] TypeCurrency currency, CancellationToken cancellationToken = default)
    {
        if (CurrencyRules.Validar(currency) is { } invalido) return invalido.ToProblemResult(HttpContext);
        var result = await banksQueries.InsertTypeCurrency(CurrencyRules.Normalizar(currency), cancellationToken);
        return result.Success
            ? Ok(new { Message = result.Message, Success = true })
            : Conflict(new { Message = result.Message, Success = false });
    }

    [RequireAccess(CurrencyRules.ProgramaFechaTasa, Capability.Cancelar)]
    [HttpDelete("currencies/{currencyId:int}")]
    public async Task<IActionResult> DeleteCurrency(int currencyId, CancellationToken cancellationToken = default)
    {
        var result = await banksQueries.DeleteTypeCurrency(currencyId, cancellationToken);
        return result.Success
            ? Ok(new { Message = result.Message, Success = true })
            : Conflict(new { Message = result.Message, Success = false });
    }

    [RequireAccess(403, Capability.Modificar)]
    [HttpPut("cards/{cardId:int}")]
    public async Task<IActionResult> UpdateCard(int cardId, [FromBody] TypeCards cards, CancellationToken cancellationToken = default)
    {
        var result = await banksQueries.UpdateTargeta(cardId, cards, cancellationToken);
        return result.Success
            ? Ok(new { Message = result.Message, Success = true })
            : Conflict(new { Message = result.Message, Success = false });
    }


    #region Elimianr Account
    [RequireAccess(400, Capability.Cancelar)]
    [HttpDelete("accounts/{accountId:int}")]
    public async Task<IActionResult> DeleteAccount([FromRoute] int accountId, CancellationToken cancellationToken = default)
    {
        var consulta = await banksQueries.DeleteAccount(accountId, cancellationToken);
        if (consulta.Success)
        {
            return Ok(new { Message = consulta.Message, Success = consulta.Success });
        }
        return consulta.Success
            ? Ok(new { Message = consulta.Message, Success = true })
            : Conflict(new { Message = consulta.Message, Success = false });
    }

    #endregion


    #region Insertar Account
    [RequireAccess(400, Capability.Crear)]
    [HttpPost("insert-account")]
    public async Task<IActionResult> InsertAccount([FromBody] BankAccount account, CancellationToken cancellationToken = default)
    {
        var consulta = await banksQueries.InsertAccount(account, cancellationToken);
        if (consulta.Success)
        {
            return Ok(new { Message = consulta.Message, Success = consulta.Success });
        }
        return Conflict(new { Message = consulta.Message, Success = false });
    }

    #endregion

    [RequireAccess(478, Capability.Consultar)]
    [HttpGet("reconciliation")]
    public async Task<IActionResult> GetReconciliation(
        [FromQuery] BankFeatureFilter filter,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateFeatureFilter(filter, ["date", "number", "amount"], reconciliation: true);
        if (validation is not null)
        {
            return validation;
        }

        return Ok(await banksQueries.GetReconciliationAsync(filter, cancellationToken));
    }

    [RequireAccess(478, Capability.Consultar)]
    [HttpGet("reconciliation/{reconciliationId:int}")]
    public async Task<IActionResult> GetReconciliationById(
        int reconciliationId,
        CancellationToken cancellationToken = default)
    {
        var result = await banksQueries.GetReconciliationByIdAsync(reconciliationId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [RequireAccess(400, Capability.Consultar)]
    [HttpGet("initial-balances")]
    public async Task<IActionResult> GetInitialBalances(
        [FromQuery] BankFeatureFilter filter,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateFeatureFilter(filter, ["account", "date", "amount"]);
        if (validation is not null)
        {
            return validation;
        }

        return Ok(await banksQueries.GetInitialBalancesAsync(filter, cancellationToken));
    }

    [RequireAccess(400, Capability.Consultar)]
    [HttpGet("initial-balances/{accountId:int}")]
    public async Task<IActionResult> GetInitialBalanceById(
        int accountId,
        CancellationToken cancellationToken = default)
    {
        var result = await banksQueries.GetInitialBalanceByIdAsync(accountId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [RequireAccess(402, Capability.Consultar)]
    [HttpGet("credit-notes")]
    public async Task<IActionResult> GetCreditNotes(
        [FromQuery] BankFeatureFilter filter,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateFeatureFilter(filter, ["date", "number", "amount"]);
        if (validation is not null)
        {
            return validation;
        }

        return Ok(await banksQueries.GetCreditNotesAsync(filter, cancellationToken));
    }

    [RequireAccess(402, Capability.Consultar)]
    [HttpGet("credit-notes/{noteId}")]
    public async Task<IActionResult> GetCreditNoteById(
        string noteId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(noteId) || noteId.Trim().Length > 10)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(noteId)] = ["El número de nota es obligatorio y no puede exceder 10 caracteres."]
            }));
        }

        var result = await banksQueries.GetCreditNoteByIdAsync(noteId.Trim(), cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [RequireAccess(476, Capability.Consultar)]
    [HttpGet("check-requests")]
    public async Task<IActionResult> GetCheckRequests(
        [FromQuery] BankFeatureFilter filter,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateFeatureFilter(filter, ["date", "number", "amount"]);
        if (validation is not null)
        {
            return validation;
        }

        return Ok(await banksQueries.GetCheckRequestsAsync(filter, cancellationToken));
    }

    [RequireAccess(476, Capability.Consultar)]
    [HttpGet("check-requests/{requestId}/details")]
    public async Task<IActionResult> GetCheckRequestDetails(
        string requestId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(requestId) || requestId.Trim().Length > 10)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(requestId)] = ["El número de solicitud es obligatorio y no puede exceder 10 caracteres."]
            }));
        }

        var result = await banksQueries.GetCheckRequestDetailsAsync(requestId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [RequireAccess(477, Capability.Consultar)]
    [HttpGet("checks")]
    public async Task<IActionResult> GetIssuedChecks(
        [FromQuery] BankFeatureFilter filter,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateFeatureFilter(filter, ["date", "number", "amount"]);
        if (validation is not null)
        {
            return validation;
        }

        return Ok(await banksQueries.GetIssuedChecksAsync(filter, cancellationToken));
    }

    private ActionResult? ValidateFeatureFilter(
        BankFeatureFilter filter,
        string[] allowedSortFields,
        bool reconciliation = false)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (filter.Page < 1 || filter.Page > 1_000_000)
        {
            errors[nameof(filter.Page)] = ["La página debe estar entre 1 y 1000000."];
        }

        if (filter.PageSize < 1 || filter.PageSize > 100)
        {
            errors[nameof(filter.PageSize)] = ["El tamaño de página debe estar entre 1 y 100."];
        }

        if (filter.DateFrom.HasValue && filter.DateTo.HasValue &&
            filter.DateFrom.Value.Date > filter.DateTo.Value.Date)
        {
            errors[nameof(filter.DateFrom)] = ["La fecha inicial no puede ser posterior a la fecha final."];
        }

        if (filter.MinAmount.HasValue && filter.MaxAmount.HasValue &&
            filter.MinAmount.Value > filter.MaxAmount.Value)
        {
            errors[nameof(filter.MinAmount)] = ["El importe mínimo no puede superar el importe máximo."];
        }

        if (filter.Search?.Length > 200)
        {
            errors[nameof(filter.Search)] = ["La búsqueda no puede exceder 200 caracteres."];
        }

        if (filter.AccountId is <= 0 || filter.BankId is <= 0 ||
            filter.CustomerId is <= 0 || filter.RequesterId is <= 0)
        {
            errors["identifier"] = ["Los códigos de cuenta, banco, cliente y solicitante deben ser positivos."];
        }

        if (reconciliation && filter.Status is not null and not 0 and not 1)
        {
            errors[nameof(filter.Status)] = ["El estado de conciliación debe ser 0 (pendiente) o 1 (conciliado)."];
        }

        if (filter.SortBy is not null && !allowedSortFields.Contains(filter.SortBy, StringComparer.OrdinalIgnoreCase))
        {
            errors[nameof(filter.SortBy)] = ["El criterio de ordenamiento no está permitido."];
        }

        if (filter.SortDirection is not null &&
            !string.Equals(filter.SortDirection, "asc", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(filter.SortDirection, "desc", StringComparison.OrdinalIgnoreCase))
        {
            errors[nameof(filter.SortDirection)] = ["La dirección debe ser asc o desc."];
        }

        return errors.Count == 0 ? null : ValidationProblem(new ValidationProblemDetails(errors));
    }

    #endregion
}
