using DukeERP.Domain.Common.Errors;

namespace DukeERP.Application.Modules.Cxc;

/// <summary>Cuentas y tipos de entrada contable propuestos (inferidos de condbfregistros históricos de duke).</summary>
public static class CxcAccountingDefaults
{
    public const string Receivable = "111.03.01";   // CUENTAS X COBRAR CLIENTES — NC/CD confirmados
    public const string Cash = "111.01.01";         // CAJA GENERAL — OI confirmado (57/57)
    public const string SalesDiscount = "42.01";    // DESCUENTO S/VENTAS — NC (8/11) y OI (52/57)
    public const string ItbisPayable = "213.01.01"; // ITBIS OPERACIONAL — NC confirmado
    public const string OtherIncome = "41.03";      // OTROS INGRESOS — cargo de cheque devuelto (4/4)

    public static string EntryType(string kind, int noteType = 2) => kind switch
    {
        CxcDocumentKinds.InvoiceRecords => "RG",
        CxcDocumentKinds.Notes => noteType == 1 ? "ND" : "NC",
        CxcDocumentKinds.OtherIncome => "OI",
        CxcDocumentKinds.ReturnedChecks => "CD",
        CxcDocumentKinds.Advances => "CA",
        _ => string.Empty
    };
}

/// <summary>Cálculos y validaciones puras de los procesos CxC. Todos los montos se redondean a 2 decimales.</summary>
public static class CxcProcessCalculator
{
    /// <summary>Tasa de ITBIS aplicada a los conceptos gravados del registro de facturas (inferida: 18 %).</summary>
    public const decimal ItbisRate = 18m;

    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static bool IsMoney(decimal value) => value >= 0 && value == Round(value);

    public static Error? ValidateHeader(DateOnly date, int currency, decimal rate)
    {
        if (date == default || date.Year < 2000) return CxcProcessErrors.Invalid("La fecha del documento no es válida.");
        if (currency <= 0 || currency > 255) return CxcProcessErrors.Invalid("La moneda no es válida.");
        if (rate <= 0 || rate > 100000) return CxcProcessErrors.Invalid("La tasa de la moneda debe ser mayor que cero.");
        if (currency == 1 && rate != 1) return CxcProcessErrors.Invalid("La moneda local siempre usa tasa 1.");
        return null;
    }

    public static Error? ValidateText(string? value, int max, string label, bool required = false)
    {
        var text = value?.Trim() ?? string.Empty;
        if (required && text.Length == 0) return CxcProcessErrors.Invalid($"{label} es obligatorio.");
        return text.Length > max ? CxcProcessErrors.Invalid($"{label} admite hasta {max} caracteres.") : null;
    }

    public static Error? ValidatePayment(CxcPaymentForms payment)
    {
        if (!IsMoney(payment.Cash) || !IsMoney(payment.Check) || !IsMoney(payment.Card) || !IsMoney(payment.Transfer))
            return CxcProcessErrors.Invalid("Las formas de pago deben ser montos positivos con hasta dos decimales.");
        return payment.Total <= 0 ? CxcProcessErrors.Invalid("Indique al menos una forma de pago con monto.") : null;
    }

    /// <summary>
    /// Recibo de ingreso: por factura, neto (<c>monnet</c>) = monto aplicado − descuento − retención ISR − retención
    /// ITBIS + cargo (regla confirmada en 6 930 de 6 930 detalles desde 2024). El total cobrado (<c>totcob</c>)
    /// es la suma de los netos y debe igualar las formas de pago.
    /// </summary>
    public static (CxcProcessPreview Preview, Error? Error) Collection(CxcCollectionCommand command,
        IReadOnlyList<CxcPendingInvoice> pending)
    {
        var lines = command.Applications;
        if (lines.Count == 0) return (Empty, CxcProcessErrors.Invalid("Seleccione al menos una factura a cobrar."));
        if (lines.Select(line => line.InvoiceNumber.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != lines.Count)
            return (Empty, CxcProcessErrors.Invalid("Una factura aparece más de una vez en el cobro."));
        decimal amount = 0, discount = 0, charge = 0, isr = 0, itbis = 0, net = 0;
        foreach (var line in lines)
        {
            var invoice = Find(pending, line.InvoiceNumber);
            if (invoice is null) return (Empty, CxcProcessErrors.InvoiceNotAvailable(line.InvoiceNumber));
            if (!IsMoney(line.Amount) || !IsMoney(line.Discount) || !IsMoney(line.Charge) || !IsMoney(line.IsrRetention) ||
                !IsMoney(line.ItbisRetention) || line.Amount <= 0)
                return (Empty, CxcProcessErrors.Invalid($"Los montos de {invoice.Number} deben ser positivos con hasta dos decimales."));
            if (line.Amount > invoice.Balance) return (Empty, CxcProcessErrors.ExceedsBalance(invoice.Number));
            var lineNet = Round(line.Amount - line.Discount - line.IsrRetention - line.ItbisRetention + line.Charge);
            if (line.Discount + line.IsrRetention + line.ItbisRetention > line.Amount || lineNet < 0)
                return (Empty, CxcProcessErrors.Invalid($"Descuento y retenciones no pueden superar el monto aplicado a {invoice.Number}."));
            amount += line.Amount; discount += line.Discount; charge += line.Charge;
            isr += line.IsrRetention; itbis += line.ItbisRetention; net += lineNet;
        }

        var preview = new CxcProcessPreview(Round(amount), Round(discount), Round(charge), 0, 0, 0, Round(isr), Round(itbis),
            Round(net), string.Empty, [], []);
        if (net <= 0) return (preview, CxcProcessErrors.Invalid("El total cobrado debe ser mayor que cero."));
        var paymentError = ValidatePayment(command.Payment);
        if (paymentError is not null) return (preview, paymentError);
        if (Round(command.Payment.Total) != Round(net))
            return (preview, CxcProcessErrors.Invalid(
                $"Las formas de pago ({command.Payment.Total:N2}) deben sumar el total cobrado ({net:N2})."));
        return (preview, null);
    }

    /// <summary>
    /// Nota de débito/crédito: con ITBIS, el ITBIS y el exento de la nota son proporcionales a la factura
    /// (<c>monreg × totitb/totreg</c>); sin ITBIS, todo el monto es exento. Ambos modos cubren las 34 notas manuales.
    /// </summary>
    public static (CxcProcessPreview Preview, Error? Error) Note(CxcNoteCommand command, IReadOnlyList<CxcPendingInvoice> pending)
    {
        if (command.Type is not (1 or 2)) return (Empty, CxcProcessErrors.Invalid("El tipo de nota debe ser débito (1) o crédito (2)."));
        if (command.Applications.Count != 1)
            return (Empty, CxcProcessErrors.Invalid("Cada nota afecta una sola factura (configuración 26/2001 desactivada)."));
        var line = command.Applications[0];
        var invoice = Find(pending, line.InvoiceNumber);
        if (invoice is null) return (Empty, CxcProcessErrors.InvoiceNotAvailable(line.InvoiceNumber));
        if (!IsMoney(line.Amount) || line.Amount <= 0) return (Empty, CxcProcessErrors.Invalid("El monto de la nota debe ser mayor que cero."));
        if (command.Type == 2 && line.Amount > invoice.Balance) return (Empty, CxcProcessErrors.ExceedsBalance(invoice.Number));
        var (itbis, exempt, taxed) = NoteSplit(line.Amount, invoice, command.AffectsItbis);
        var accounting = command.Type == 2
            ? new List<CxcAccountingLine>
            {
                new(CxcAccountingDefaults.SalesDiscount, Round(taxed + exempt), 0, 1),
                new(CxcAccountingDefaults.ItbisPayable, itbis, 0, 2),
                new(CxcAccountingDefaults.Receivable, 0, line.Amount, 3)
            }
            : [
                new(CxcAccountingDefaults.Receivable, line.Amount, 0, 1),
                new(CxcAccountingDefaults.OtherIncome, 0, Round(taxed + exempt), 2),
                new(CxcAccountingDefaults.ItbisPayable, 0, itbis, 3)
            ];
        return (new CxcProcessPreview(line.Amount, 0, 0, itbis, exempt, taxed, 0, 0, line.Amount,
            CxcAccountingDefaults.EntryType(CxcDocumentKinds.Notes, command.Type),
            accounting.Where(item => item.Debit + item.Credit > 0).Select((item, index) => item with { Order = index + 1 }).ToArray(),
            command.Type == 1 ? ["La codificación de notas de débito no tiene histórico en duke: revise las cuentas propuestas."] : []), null);
    }

    public static (decimal Itbis, decimal Exempt, decimal Taxed) NoteSplit(decimal amount, CxcPendingInvoice invoice, bool affectsItbis)
    {
        if (!affectsItbis || invoice.Total <= 0) return (0, amount, 0);
        var itbis = Round(amount * invoice.Itbis / invoice.Total);
        var exempt = Round(amount * invoice.Exempt / invoice.Total);
        return (itbis, exempt, Round(amount - itbis - exempt));
    }

    /// <summary>Tipo de NCF de la nota según la familia del NCF de la factura (E→33/34, B→03/04).</summary>
    public static string NoteNcfType(string invoiceNcf, int noteType)
    {
        var value = invoiceNcf.Trim();
        if (value.StartsWith('E')) return noteType == 1 ? "33" : "34";
        if (value.StartsWith('B') || value.StartsWith('A')) return noteType == 1 ? "03" : "04";
        return string.Empty;
    }

    /// <summary>Registro de factura: importe = cantidad × precio − descuento; ITBIS 18 % sólo sobre conceptos gravados.</summary>
    public static (CxcProcessPreview Preview, Error? Error) InvoiceRecord(CxcInvoiceRecordCommand command)
    {
        if (command.Lines.Count == 0) return (Empty, CxcProcessErrors.Invalid("Agregue al menos un concepto a la factura."));
        decimal taxed = 0, exempt = 0, itbis = 0, discount = 0;
        foreach (var line in command.Lines)
        {
            var textError = ValidateText(line.Description, 4000, "La descripción del concepto", required: true);
            if (textError is not null) return (Empty, textError);
            if (line.Quantity <= 0 || line.Price < 0 || !IsMoney(line.Discount) || line.Quantity > 1_000_000_000m)
                return (Empty, CxcProcessErrors.Invalid("Cantidad, precio y descuento del concepto no son válidos."));
            var gross = Round(line.Quantity * line.Price);
            if (line.Discount > gross) return (Empty, CxcProcessErrors.Invalid("El descuento no puede superar el importe del concepto."));
            var amount = Round(gross - line.Discount);
            discount += line.Discount;
            if (line.Taxable) { taxed += amount; itbis += LineItbis(amount); }
            else exempt += amount;
        }

        var total = Round(taxed + exempt + itbis);
        if (total <= 0) return (Empty, CxcProcessErrors.Invalid("El total de la factura debe ser mayor que cero."));
        return (new CxcProcessPreview(Round(taxed + exempt), Round(discount), 0, Round(itbis), Round(exempt), Round(taxed), 0, 0,
            total, CxcAccountingDefaults.EntryType(CxcDocumentKinds.InvoiceRecords), [],
            ["El registro de facturas no tiene codificación histórica en duke; agregue las cuentas si su empresa la usa."]), null);
    }

    public static decimal LineItbis(decimal amount) => Round(amount * ItbisRate / 100m);

    public static (CxcProcessPreview Preview, Error? Error) OtherIncome(CxcOtherIncomeCommand command)
    {
        var error = ValidatePayment(command.Payment);
        var total = Round(command.Payment.Total);
        return (new CxcProcessPreview(total, 0, 0, 0, 0, 0, 0, 0, total, CxcAccountingDefaults.EntryType(CxcDocumentKinds.OtherIncome),
            total > 0 ? [new(CxcAccountingDefaults.Cash, total, 0, 1), new(CxcAccountingDefaults.SalesDiscount, 0, total, 2)] : [],
            []), error);
    }

    /// <summary>Cheque devuelto: total = cheque + cargo; débito a CxC, crédito al banco de la cuenta y cargo a otros ingresos (4/4 históricos).</summary>
    public static (CxcProcessPreview Preview, Error? Error) ReturnedCheck(CxcReturnedCheckCommand command, CxcBankAccountOption? account)
    {
        if (!IsMoney(command.CheckAmount) || command.CheckAmount <= 0 || !IsMoney(command.Charge))
            return (Empty, CxcProcessErrors.Invalid("El monto del cheque y el cargo deben ser positivos con hasta dos decimales."));
        var total = Round(command.CheckAmount + command.Charge);
        var lines = new List<CxcAccountingLine> { new(CxcAccountingDefaults.Receivable, total, 0, 1) };
        if (account is not null && !string.IsNullOrWhiteSpace(account.LedgerAccount))
            lines.Add(new(account.LedgerAccount.Trim(), 0, command.CheckAmount, 2));
        if (command.Charge > 0) lines.Add(new(CxcAccountingDefaults.OtherIncome, 0, command.Charge, lines.Count + 1));
        var warnings = account is not null && string.IsNullOrWhiteSpace(account.LedgerAccount)
            ? new[] { "La cuenta bancaria no tiene cuenta contable (cuecon): complete la codificación." } : [];
        return (new CxcProcessPreview(command.CheckAmount, 0, command.Charge, 0, 0, 0, 0, 0, total,
            CxcAccountingDefaults.EntryType(CxcDocumentKinds.ReturnedChecks), lines, warnings), null);
    }

    /// <summary>Cheque futuro: no puede comprometer más que el balance menos los cheques futuros ya asociados (<c>pagfut</c>).</summary>
    public static (CxcProcessPreview Preview, Error? Error) FutureCheck(CxcFutureCheckCommand command, IReadOnlyList<CxcPendingInvoice> pending)
    {
        if (command.Applications.Count == 0) return (Empty, CxcProcessErrors.Invalid("Seleccione al menos una factura."));
        if (command.Applications.Select(line => line.InvoiceNumber.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != command.Applications.Count)
            return (Empty, CxcProcessErrors.Invalid("Una factura aparece más de una vez en el cheque futuro."));
        decimal total = 0;
        foreach (var line in command.Applications)
        {
            var invoice = Find(pending, line.InvoiceNumber);
            if (invoice is null) return (Empty, CxcProcessErrors.InvoiceNotAvailable(line.InvoiceNumber));
            if (!IsMoney(line.Amount) || line.Amount <= 0) return (Empty, CxcProcessErrors.Invalid("Los montos deben ser mayores que cero."));
            if (line.Amount > invoice.Balance - invoice.FutureCheck) return (Empty, CxcProcessErrors.ExceedsBalance(invoice.Number));
            total += line.Amount;
        }

        return (new CxcProcessPreview(Round(total), 0, 0, 0, 0, 0, 0, 0, Round(total), string.Empty, [], []), null);
    }

    public static (CxcProcessPreview Preview, Error? Error) Advance(CxcAdvanceCommand command)
    {
        var error = ValidatePayment(command.Payment);
        var total = Round(command.Payment.Total);
        return (new CxcProcessPreview(total, 0, 0, 0, 0, 0, 0, 0, total, CxcAccountingDefaults.EntryType(CxcDocumentKinds.Advances), [],
            ["Los cobros por adelantado de duke no tienen asiento contable; agregue la codificación sólo si su empresa la usa."]), error);
    }

    /// <summary>Aplicación de anticipos: lo aplicado no supera el balance del anticipo ni el de la factura.</summary>
    public static (decimal Total, decimal RemainingAdvance, Error? Error) AdvanceApplication(CxcAdvanceApplicationCommand command,
        IReadOnlyList<CxcPendingInvoice> pending, IReadOnlyList<CxcOpenAdvance> advances)
    {
        if (command.Lines.Count == 0) return (0, 0, CxcProcessErrors.Invalid("Agregue al menos una aplicación."));
        if (command.Lines.Any(line => !IsMoney(line.Amount) || line.Amount <= 0))
            return (0, 0, CxcProcessErrors.Invalid("Los montos aplicados deben ser mayores que cero."));
        int? currency = null;
        foreach (var group in command.Lines.GroupBy(line => line.AdvanceNumber.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var advance = advances.FirstOrDefault(item => string.Equals(item.Number.Trim(), group.Key, StringComparison.OrdinalIgnoreCase));
            if (advance is null) return (0, 0, CxcProcessErrors.InvoiceNotAvailable(group.Key));
            if (group.Sum(line => line.Amount) > advance.Balance) return (0, 0, CxcProcessErrors.ExceedsBalance(advance.Number));
            if (currency is not null && currency != advance.Currency)
                return (0, 0, CxcProcessErrors.Invalid("Los anticipos aplicados deben ser de la misma moneda."));
            currency = advance.Currency;
        }

        foreach (var group in command.Lines.GroupBy(line => line.InvoiceNumber.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var invoice = Find(pending, group.Key);
            if (invoice is null || invoice.Currency != currency) return (0, 0, CxcProcessErrors.InvoiceNotAvailable(group.Key));
            if (group.Sum(line => line.Amount) > invoice.Balance) return (0, 0, CxcProcessErrors.ExceedsBalance(invoice.Number));
        }

        var total = Round(command.Lines.Sum(line => line.Amount));
        var used = command.Lines.Select(line => line.AdvanceNumber.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var remaining = advances.Where(item => used.Contains(item.Number.Trim(), StringComparer.OrdinalIgnoreCase)).Sum(item => item.Balance) - total;
        return (total, Round(remaining), null);
    }

    /// <summary>Codificación capturada: cuadrada, por el total del documento, sin débito y crédito en la misma línea.</summary>
    public static Error? ValidateAccounting(IReadOnlyList<CxcAccountingLine> lines, decimal total)
    {
        if (lines.Count == 0) return null;
        if (lines.Count > 50 || lines.Any(line => string.IsNullOrWhiteSpace(line.Account) || line.Account.Trim().Length > 25 ||
                !IsMoney(line.Debit) || !IsMoney(line.Credit) || (line.Debit > 0 && line.Credit > 0) || line.Debit + line.Credit <= 0))
            return CxcProcessErrors.AccountingNotBalanced;
        var debit = Round(lines.Sum(line => line.Debit));
        var credit = Round(lines.Sum(line => line.Credit));
        return debit != credit || debit != Round(total) ? CxcProcessErrors.AccountingNotBalanced : null;
    }

    public static IReadOnlyList<CxcAccountingLine> Renumber(IReadOnlyList<CxcAccountingLine> lines) =>
        lines.Select((line, index) => line with { Account = line.Account.Trim(), Order = index + 1 }).ToArray();

    private static CxcPendingInvoice? Find(IReadOnlyList<CxcPendingInvoice> pending, string number) =>
        pending.FirstOrDefault(item => string.Equals(item.Number.Trim(), number?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static readonly CxcProcessPreview Empty = new(0, 0, 0, 0, 0, 0, 0, 0, 0, string.Empty, [], []);
}
