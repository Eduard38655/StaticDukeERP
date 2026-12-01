using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Cxc;

/// <summary>
/// Orquesta los procesos CxC: valida, calcula los totales en el servidor (nunca confía en los del cliente),
/// verifica las facturas pendientes del cliente y delega la grabación a los procedimientos legacy.
/// </summary>
public sealed class CxcProcessService(ICxcProcessStore store, IOperationalContextAccessor context) : ICxcProcesses
{
    public Task<Result<CxcProcessCatalogs>> GetCatalogsAsync(CancellationToken cancellationToken = default) =>
        store.GetCatalogsAsync(cancellationToken);

    public async Task<Result<IReadOnlyList<CxcPendingInvoice>>> GetPendingInvoicesAsync(int customerId, int? currency,
        CancellationToken cancellationToken = default)
    {
        if (customerId <= 0) return Result<IReadOnlyList<CxcPendingInvoice>>.Failure(CxcProcessErrors.Invalid("Seleccione un cliente."));
        if (await store.GetCustomerAsync(customerId, cancellationToken) is null)
            return Result<IReadOnlyList<CxcPendingInvoice>>.Failure(CxcProcessErrors.CustomerNotFound(customerId));
        return Result<IReadOnlyList<CxcPendingInvoice>>.Success(await store.GetPendingInvoicesAsync(customerId, currency, cancellationToken));
    }

    public async Task<Result<IReadOnlyList<CxcOpenAdvance>>> GetOpenAdvancesAsync(int customerId, CancellationToken cancellationToken = default)
    {
        if (customerId <= 0) return Result<IReadOnlyList<CxcOpenAdvance>>.Failure(CxcProcessErrors.Invalid("Seleccione un cliente."));
        return Result<IReadOnlyList<CxcOpenAdvance>>.Success(await store.GetOpenAdvancesAsync(customerId, cancellationToken));
    }

    public async Task<Result<CxcProcessPreview>> PreviewAsync(string kind, object command, CancellationToken cancellationToken = default)
    {
        var prepared = await PrepareAsync(kind, command, requireContext: false, cancellationToken);
        return prepared.IsSuccess ? Result<CxcProcessPreview>.Success(prepared.Value!.Totals) : Result<CxcProcessPreview>.Failure(prepared.Error);
    }

    public async Task<Result<CxcProcessResult>> CreateAsync(string kind, object command, CancellationToken cancellationToken = default)
    {
        var prepared = await PrepareAsync(kind, command, requireContext: true, cancellationToken);
        if (!prepared.IsSuccess) return Result<CxcProcessResult>.Failure(prepared.Error);
        var document = prepared.Value!;
        if (document.Totals.Accounting.Count > 0)
        {
            var accounts = document.Totals.Accounting.Select(line => line.Account.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (!await store.AccountsAreActiveAsync(accounts, cancellationToken))
                return Result<CxcProcessResult>.Failure(CxcProcessErrors.AccountingAccountInvalid);
        }

        return await store.CreateAsync(document, cancellationToken);
    }

    public async Task<Result<CxcProcessResult>> ApplyAdvancesAsync(CxcAdvanceApplicationCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var header = CxcProcessCalculator.ValidateHeader(command.Date, 1, 1) ?? CxcProcessCalculator.ValidateText(command.Note, 100, "La nota");
        if (header is not null) return Result<CxcProcessResult>.Failure(header);
        var user = User();
        if (user.Error is not null) return Result<CxcProcessResult>.Failure(user.Error);
        var customer = await store.GetCustomerAsync(command.CustomerId, cancellationToken);
        if (customer is null) return Result<CxcProcessResult>.Failure(CxcProcessErrors.CustomerNotFound(command.CustomerId));
        var pending = await store.GetPendingInvoicesAsync(customer.Code, null, cancellationToken);
        var advances = await store.GetOpenAdvancesAsync(customer.Code, cancellationToken);
        var (total, remaining, error) = CxcProcessCalculator.AdvanceApplication(command, pending, advances);
        if (error is not null) return Result<CxcProcessResult>.Failure(error);
        var seller = command.SellerId is > 0 ? command.SellerId.Value : customer.SellerId;
        if (seller <= 0) return Result<CxcProcessResult>.Failure(CxcProcessErrors.Invalid("El cliente no tiene vendedor; selecciónelo."));
        var totals = new CxcProcessPreview(total, 0, 0, 0, 0, remaining, 0, 0, total, string.Empty, [], []);
        return await store.ApplyAdvancesAsync(new CxcPreparedDocument(CxcDocumentKinds.Advances, customer, seller, user.UserId,
            user.Branch, command, totals, pending, null, string.Empty, advances), cancellationToken);
    }

    public async Task<Result<CxcProcessResult>> CancelAsync(string kind, string number, CxcCancelCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!CxcDocumentKinds.IsValid(kind)) return Result<CxcProcessResult>.Failure(CxcProcessErrors.Invalid("Tipo de documento no válido."));
        if (string.IsNullOrWhiteSpace(number) || number.Trim().Length > 10)
            return Result<CxcProcessResult>.Failure(CxcProcessErrors.Invalid("El número de documento no es válido."));
        var error = (command.Date == default ? CxcProcessErrors.Invalid("La fecha de anulación no es válida.") : null)
            ?? CxcProcessCalculator.ValidateText(command.Reason, 100, "El motivo de anulación", required: true);
        if (error is not null) return Result<CxcProcessResult>.Failure(error);
        var user = User();
        if (user.Error is not null) return Result<CxcProcessResult>.Failure(user.Error);
        return await store.CancelAsync(new CxcCancellation(kind, number.Trim().ToUpperInvariant(), command.Date,
            command.Reason.Trim(), user.UserId, user.Branch), cancellationToken);
    }

    public async Task<Result<CxcDocumentDetail>> GetDocumentAsync(string kind, string number, CancellationToken cancellationToken = default)
    {
        if (!CxcDocumentKinds.IsValid(kind) || string.IsNullOrWhiteSpace(number) || number.Trim().Length > 10)
            return Result<CxcDocumentDetail>.Failure(CxcProcessErrors.Invalid("Tipo o número de documento no válido."));
        var document = await store.GetDocumentAsync(kind, number.Trim().ToUpperInvariant(), cancellationToken);
        return document is null ? Result<CxcDocumentDetail>.Failure(CxcProcessErrors.DocumentNotFound(number.Trim()))
            : Result<CxcDocumentDetail>.Success(document);
    }

    private async Task<Result<CxcPreparedDocument>> PrepareAsync(string kind, object command, bool requireContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var user = requireContext ? User() : (0, 0, null);
        if (user.Error is not null) return Result<CxcPreparedDocument>.Failure(user.Error);
        return command switch
        {
            CxcCollectionCommand c when kind == CxcDocumentKinds.Collections => await CollectionAsync(c, user.UserId, user.Branch, cancellationToken),
            CxcNoteCommand c when kind == CxcDocumentKinds.Notes => await NoteAsync(c, user.UserId, user.Branch, cancellationToken),
            CxcInvoiceRecordCommand c when kind == CxcDocumentKinds.InvoiceRecords => await InvoiceRecordAsync(c, user.UserId, user.Branch, cancellationToken),
            CxcOtherIncomeCommand c when kind == CxcDocumentKinds.OtherIncome => OtherIncome(c, user.UserId, user.Branch),
            CxcReturnedCheckCommand c when kind == CxcDocumentKinds.ReturnedChecks => await ReturnedCheckAsync(c, user.UserId, user.Branch, cancellationToken),
            CxcFutureCheckCommand c when kind == CxcDocumentKinds.FutureChecks => await FutureCheckAsync(c, user.UserId, user.Branch, cancellationToken),
            CxcAdvanceCommand c when kind == CxcDocumentKinds.Advances => await AdvanceAsync(c, user.UserId, user.Branch, cancellationToken),
            _ => Result<CxcPreparedDocument>.Failure(CxcProcessErrors.Invalid("Tipo de documento no válido."))
        };
    }

    private async Task<Result<CxcPreparedDocument>> CollectionAsync(CxcCollectionCommand command, int userId, int branch, CancellationToken token)
    {
        var error = CxcProcessCalculator.ValidateHeader(command.Date, command.Currency, command.Rate)
            ?? CxcProcessCalculator.ValidateText(command.Reference, 10, "La referencia")
            ?? CxcProcessCalculator.ValidateText(command.Note, 100, "La nota de pago")
            ?? CxcProcessCalculator.ValidateText(command.Comment, 150, "El comentario")
            ?? CxcProcessCalculator.ValidateText(command.BankName, 50, "El banco")
            ?? CxcProcessCalculator.ValidateText(command.FutureCheck, 10, "El cheque futuro")
            ?? ValidateCheckNumber(command.CheckNumber, command.Payment.Check > 0);
        if (error is not null) return Fail(error);
        var customer = await store.GetCustomerAsync(command.CustomerId, token);
        if (customer is null) return Fail(CxcProcessErrors.CustomerNotFound(command.CustomerId));
        var pending = await store.GetPendingInvoicesAsync(customer.Code, command.Currency, token);
        var (preview, calcError) = CxcProcessCalculator.Collection(command, pending);
        if (calcError is not null) return Fail(calcError);
        var seller = Seller(command.SellerId, customer, pending, command.Applications.Select(line => line.InvoiceNumber));
        if (seller <= 0) return Fail(CxcProcessErrors.Invalid("El cliente no tiene vendedor; selecciónelo."));
        return Ok(CxcDocumentKinds.Collections, customer, seller, userId, branch, command, preview, pending);
    }

    private async Task<Result<CxcPreparedDocument>> NoteAsync(CxcNoteCommand command, int userId, int branch, CancellationToken token)
    {
        var error = CxcProcessCalculator.ValidateHeader(command.Date, 1, 1)
            ?? CxcProcessCalculator.ValidateText(command.Reference, 20, "La referencia")
            ?? CxcProcessCalculator.ValidateText(command.Concept, 100, "El concepto", required: true);
        if (error is not null) return Fail(error);
        var customer = await store.GetCustomerAsync(command.CustomerId, token);
        if (customer is null) return Fail(CxcProcessErrors.CustomerNotFound(command.CustomerId));
        var pending = await store.GetPendingInvoicesAsync(customer.Code, null, token);
        var (preview, calcError) = CxcProcessCalculator.Note(command, pending);
        if (calcError is not null) return Fail(calcError);
        var accounting = Accounting(command.Accounting, preview, out var accountingError);
        if (accountingError is not null) return Fail(accountingError);
        var invoice = pending.First(item => string.Equals(item.Number.Trim(), command.Applications[0].InvoiceNumber.Trim(), StringComparison.OrdinalIgnoreCase));
        var ncfType = command.GenerateNcf ? CxcProcessCalculator.NoteNcfType(invoice.Ncf, command.Type) : string.Empty;
        var seller = Seller(command.SellerId, customer, pending, [invoice.Number]);
        if (seller <= 0) return Fail(CxcProcessErrors.Invalid("El cliente no tiene vendedor; selecciónelo."));
        return Result<CxcPreparedDocument>.Success(new(CxcDocumentKinds.Notes, customer, seller, userId, branch, command,
            preview with { Accounting = accounting }, pending, null, ncfType, []));
    }

    private async Task<Result<CxcPreparedDocument>> InvoiceRecordAsync(CxcInvoiceRecordCommand command, int userId, int branch, CancellationToken token)
    {
        var error = CxcProcessCalculator.ValidateHeader(command.Date, command.Currency, command.Rate)
            ?? CxcProcessCalculator.ValidateText(command.Reference, 15, "La referencia")
            ?? CxcProcessCalculator.ValidateText(command.Concept, 100, "El concepto")
            ?? CxcProcessCalculator.ValidateText(command.NcfType, 2, "El tipo de NCF")
            ?? (command.DueDate is { } due && due < command.Date ? CxcProcessErrors.Invalid("El vencimiento no puede ser anterior a la fecha.") : null);
        if (error is not null) return Fail(error);
        var customer = await store.GetCustomerAsync(command.CustomerId, token);
        if (customer is null) return Fail(CxcProcessErrors.CustomerNotFound(command.CustomerId));
        var (preview, calcError) = CxcProcessCalculator.InvoiceRecord(command);
        if (calcError is not null) return Fail(calcError);
        var ncfType = command.NcfType.Trim();
        // Regla declarada en pa_cxc_registros_detalles pero inefectiva allí (@Rnccli nunca se asigna): la aplica la API.
        if (ncfType.Length > 0 && ncfType is not ("02" or "32") && customer.Rnc.Trim().Length == 0)
            return Fail(CxcProcessErrors.Invalid("Para este tipo de NCF el cliente debe tener RNC."));
        if (ncfType is "02" or "32" && customer.Rnc.Trim().Length == 0 && preview.Total >= await store.GetRncThresholdAsync(token))
            return Fail(CxcProcessErrors.Invalid("Para facturas de consumo de este monto el cliente debe tener RNC."));
        var accounting = Accounting(command.Accounting, preview, out var accountingError);
        if (accountingError is not null) return Fail(accountingError);
        var seller = command.SellerId is > 0 ? command.SellerId.Value : customer.SellerId;
        return Result<CxcPreparedDocument>.Success(new(CxcDocumentKinds.InvoiceRecords, customer, seller, userId, branch, command,
            preview with { Accounting = accounting }, [], null, ncfType, []));
    }

    private static Result<CxcPreparedDocument> OtherIncome(CxcOtherIncomeCommand command, int userId, int branch)
    {
        var error = CxcProcessCalculator.ValidateHeader(command.Date, command.Currency, command.Rate)
            ?? CxcProcessCalculator.ValidateText(command.ReceivedFrom, 100, "Recibido de", required: true)
            ?? CxcProcessCalculator.ValidateText(command.Reference, 10, "La referencia")
            ?? CxcProcessCalculator.ValidateText(command.Concept, 200, "El concepto", required: true)
            ?? (command.TypeId <= 0 ? CxcProcessErrors.Invalid("Seleccione el tipo de ingreso.") : null);
        if (error is not null) return Fail(error);
        var (preview, calcError) = CxcProcessCalculator.OtherIncome(command);
        if (calcError is not null) return Fail(calcError);
        var accounting = Accounting(command.Accounting, preview, out var accountingError);
        return accountingError is not null ? Fail(accountingError)
            : Ok(CxcDocumentKinds.OtherIncome, null, 0, userId, branch, command, preview with { Accounting = accounting }, []);
    }

    private async Task<Result<CxcPreparedDocument>> ReturnedCheckAsync(CxcReturnedCheckCommand command, int userId, int branch, CancellationToken token)
    {
        var error = CxcProcessCalculator.ValidateHeader(command.Date, command.Currency, command.Rate)
            ?? CxcProcessCalculator.ValidateText(command.CheckNumber, 15, "El número de cheque", required: true)
            // pa_cxc_cheques_devueltos copia Refreg a BandbfRegistros.numche, que es numeric(18,0).
            ?? ValidateCheckNumber(command.CheckNumber, required: true)
            ?? CxcProcessCalculator.ValidateText(command.Concept, 100, "El concepto", required: true);
        if (error is not null) return Fail(error);
        var customer = await store.GetCustomerAsync(command.CustomerId, token);
        if (customer is null) return Fail(CxcProcessErrors.CustomerNotFound(command.CustomerId));
        var account = await store.GetBankAccountAsync(command.AccountId, token);
        if (account is null) return Fail(CxcProcessErrors.Invalid("Seleccione la cuenta bancaria donde se depositó el cheque."));
        if (!await store.BankExistsAsync(command.BankId, token)) return Fail(CxcProcessErrors.Invalid("Seleccione el banco emisor del cheque."));
        var (preview, calcError) = CxcProcessCalculator.ReturnedCheck(command, account);
        if (calcError is not null) return Fail(calcError);
        var accounting = Accounting(command.Accounting, preview, out var accountingError);
        if (accountingError is not null) return Fail(accountingError);
        var seller = command.SellerId is > 0 ? command.SellerId.Value : customer.SellerId;
        return Result<CxcPreparedDocument>.Success(new(CxcDocumentKinds.ReturnedChecks, customer, seller, userId, branch, command,
            preview with { Accounting = accounting }, [], account, string.Empty, []));
    }

    private async Task<Result<CxcPreparedDocument>> FutureCheckAsync(CxcFutureCheckCommand command, int userId, int branch, CancellationToken token)
    {
        var error = CxcProcessCalculator.ValidateHeader(command.Date, command.Currency, command.Rate)
            ?? CxcProcessCalculator.ValidateText(command.Reference, 15, "La referencia")
            ?? (command.DepositDate < command.Date ? CxcProcessErrors.Invalid("La fecha a depositar no puede ser anterior a la fecha.") : null)
            ?? (command.CheckNumber is <= 0 or > int.MaxValue ? CxcProcessErrors.Invalid("El número de cheque no es válido.") : null);
        if (error is not null) return Fail(error);
        var customer = await store.GetCustomerAsync(command.CustomerId, token);
        if (customer is null) return Fail(CxcProcessErrors.CustomerNotFound(command.CustomerId));
        if (!await store.BankExistsAsync(command.BankId, token)) return Fail(CxcProcessErrors.Invalid("Seleccione el banco del cheque."));
        var pending = await store.GetPendingInvoicesAsync(customer.Code, command.Currency, token);
        var (preview, calcError) = CxcProcessCalculator.FutureCheck(command, pending);
        if (calcError is not null) return Fail(calcError);
        var seller = Seller(command.SellerId, customer, pending, command.Applications.Select(line => line.InvoiceNumber));
        if (seller <= 0) return Fail(CxcProcessErrors.Invalid("El cliente no tiene vendedor; selecciónelo."));
        return Ok(CxcDocumentKinds.FutureChecks, customer, seller, userId, branch, command, preview, pending);
    }

    private async Task<Result<CxcPreparedDocument>> AdvanceAsync(CxcAdvanceCommand command, int userId, int branch, CancellationToken token)
    {
        var error = CxcProcessCalculator.ValidateHeader(command.Date, command.Currency, command.Rate)
            ?? CxcProcessCalculator.ValidateText(command.Reference, 10, "La referencia")
            ?? CxcProcessCalculator.ValidateText(command.Concept, 200, "El concepto", required: true);
        if (error is not null) return Fail(error);
        var customer = await store.GetCustomerAsync(command.CustomerId, token);
        if (customer is null) return Fail(CxcProcessErrors.CustomerNotFound(command.CustomerId));
        var (preview, calcError) = CxcProcessCalculator.Advance(command);
        if (calcError is not null) return Fail(calcError);
        var accounting = Accounting(command.Accounting, preview, out var accountingError);
        return accountingError is not null ? Fail(accountingError)
            : Ok(CxcDocumentKinds.Advances, customer, customer.SellerId, userId, branch, command, preview with { Accounting = accounting }, []);
    }

    private static IReadOnlyList<CxcAccountingLine> Accounting(IReadOnlyList<CxcAccountingLine>? captured, CxcProcessPreview preview, out Error? error)
    {
        var lines = captured is null ? preview.Accounting : CxcProcessCalculator.Renumber(captured);
        error = CxcProcessCalculator.ValidateAccounting(lines, preview.Total);
        return lines;
    }

    private static int Seller(int? requested, CxcCustomerSnapshot customer, IReadOnlyList<CxcPendingInvoice> pending, IEnumerable<string> invoices)
    {
        if (requested is > 0) return requested.Value;
        if (customer.SellerId > 0) return customer.SellerId;
        var first = invoices.Select(number => pending.FirstOrDefault(item => string.Equals(item.Number.Trim(), number.Trim(), StringComparison.OrdinalIgnoreCase)))
            .FirstOrDefault(item => item is not null);
        return first?.SellerId ?? 0;
    }

    private static Error? ValidateCheckNumber(string value, bool required)
    {
        var text = value?.Trim() ?? string.Empty;
        if (text.Length == 0) return required ? CxcProcessErrors.Invalid("Indique el número del cheque.") : null;
        return text.Length > 18 || !text.All(char.IsAsciiDigit) ? CxcProcessErrors.Invalid("El número de cheque sólo admite dígitos (hasta 18).") : null;
    }

    private (int UserId, int Branch, Error? Error) User()
    {
        var result = context.GetContext();
        if (!result.IsSuccess || result.Value is null) return (0, 0, result.IsSuccess ? CxcProcessErrors.InvalidContext : result.Error);
        return int.TryParse(result.Value.Usuario, out var user) && user > 0 &&
               int.TryParse(result.Value.Sucursal, out var branch) && branch is > 0 and <= 255
            ? (user, branch, null) : (0, 0, CxcProcessErrors.InvalidContext);
    }

    private static Result<CxcPreparedDocument> Ok(string kind, CxcCustomerSnapshot? customer, int seller, int userId, int branch,
        object command, CxcProcessPreview preview, IReadOnlyList<CxcPendingInvoice> pending) =>
        Result<CxcPreparedDocument>.Success(new(kind, customer, seller, userId, branch, command, preview, pending, null, string.Empty, []));

    private static Result<CxcPreparedDocument> Fail(Error error) => Result<CxcPreparedDocument>.Failure(error);
}
