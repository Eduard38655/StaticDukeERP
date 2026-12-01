using System.Globalization;
using System.Xml.Linq;
using DukeERP.Application.Modules.Cxc;

namespace DukeERP.Infrastructure.Modules.Cxc;

/// <summary>
/// XML que esperan los procedimientos CxC legacy (leídos con OBJECT_DEFINITION). Se emiten todos los campos que el
/// procedimiento lee: un elemento numérico vacío haría fallar la conversión <c>value('.','Numeric(18,2)')</c>.
/// </summary>
public static class CxcProcessXml
{
    public static XElement Collection(CxcPreparedDocument document)
    {
        var command = (CxcCollectionCommand)document.Command;
        var customer = document.Customer!;
        var header = new XElement("Encabezado",
            E("Feccob", Date(command.Date)), E("Nomcli", customer.Name), E("Notpag", PaymentNote(command)),
            E("Chefut", command.FutureCheck.Trim()), E("Codcli", customer.Code), E("Codven", document.SellerId),
            E("Codusu", document.UserId), E("Sucursal", document.Branch), E("Moneda", command.Currency),
            E("Totcob", Money(document.Totals.Total)), E("Tasa", Money(command.Rate)),
            E("Totretisr", Money(document.Totals.IsrRetention)), E("Totretitb", Money(document.Totals.ItbisRetention)),
            E("Totdes", Money(document.Totals.Discount)), E("Totcar", Money(document.Totals.Charge)),
            E("Refcob", command.Reference.Trim()), E("Totefe", Money(command.Payment.Cash)), E("Totche", Money(command.Payment.Check)),
            E("Tottar", Money(command.Payment.Card)), E("Tottra", Money(command.Payment.Transfer)), E("Codtra", string.Empty),
            E("Notcob", string.Empty), E("Comcob", command.Comment.Trim()), E("Chedev", 0), E("Desban", command.BankName.Trim()),
            E("Numche", string.IsNullOrWhiteSpace(command.CheckNumber) ? "0" : command.CheckNumber.Trim()), E("Numreg", 0),
            E("Totdep", Money(0)), E("Numacu", 0), E("Notcob2", string.Empty), E("Faccer", 0), E("Totcom", Money(0)));
        foreach (var line in command.Applications)
        {
            var invoice = Invoice(document, line.InvoiceNumber);
            var net = CxcProcessCalculator.Round(line.Amount - line.Discount - line.IsrRetention - line.ItbisRetention + line.Charge);
            header.Add(new XElement("Detalle",
                E("Numreg", invoice.Number.Trim()), E("Moncob", Money(line.Amount)), E("Mondes", Money(line.Discount)),
                E("Fecreg", Date(invoice.Date)), E("Balreg", Money(invoice.Balance - line.Amount)), E("Monnet", Money(net)),
                E("Moncar", Money(line.Charge)), E("Preemp", 0), E("Moncom", Money(0)),
                E("Monretisr", Money(line.IsrRetention)), E("Monretitb", Money(line.ItbisRetention))));
        }
        return header;
    }

    public static XElement Note(CxcPreparedDocument document)
    {
        var command = (CxcNoteCommand)document.Command;
        var customer = document.Customer!;
        var line = command.Applications[0];
        var invoice = Invoice(document, line.InvoiceNumber);
        var totals = document.Totals;
        return new XElement("Encabezado",
            E("Fecreg", Date(command.Date)), E("Nomcli", customer.Name), E("Notpag", string.Empty), E("Tipo_ncf", document.NcfType),
            E("Conreg", command.Concept.Trim()), E("Codcli", customer.Code), E("Codven", document.SellerId), E("Codusu", document.UserId),
            E("Sucursal", document.Branch), E("Moneda", invoice.Currency > 0 ? invoice.Currency : 1), E("Tipreg", command.Type),
            E("Totreg", Money(totals.Total)), E("Tasa", Money(1)), E("Numfac", invoice.Number.Trim()), E("Refreg", command.Reference.Trim()),
            E("Totitb", Money(totals.Itbis)), E("Ncffac", invoice.Ncf.Trim()), E("Tipcre", 1), E("Monimp", Money(totals.Taxed)),
            E("Totgra", Money(totals.Taxed)), E("Totexe", Money(totals.Exempt)), E("Tipdoc", 1), E("Rnccli", customer.Rnc.Trim()),
            new XElement("Detalle", E("Numfac", invoice.Number.Trim()), E("Monreg", Money(totals.Total)), E("Monitb", Money(totals.Itbis)),
                E("Mongra", Money(totals.Taxed)), E("Monexe", Money(totals.Exempt))));
    }

    public static XElement InvoiceRecord(CxcPreparedDocument document)
    {
        var command = (CxcInvoiceRecordCommand)document.Command;
        var customer = document.Customer!;
        var totals = document.Totals;
        var due = command.DueDate ?? command.Date.AddDays(Math.Max(customer.ConditionDays, 0));
        var header = new XElement("Encabezado",
            E("Fecreg", Date(command.Date)), E("Tipo_ncf", document.NcfType), E("Nomcli", customer.Name), E("Notpag", string.Empty),
            E("Proceso", "INSERTAR"), E("Conreg", Truncate(command.Concept, 20)), E("Codtra", string.Empty), E("Ncfreg", string.Empty),
            E("Codusu", document.UserId), E("Sucursal", document.Branch), E("Moneda", command.Currency), E("Totreg", Money(totals.Total)),
            E("Tasa", Money(command.Rate)), E("Refreg", command.Reference.Trim()), E("Codcli", customer.Code), E("Codcon", customer.ConditionId),
            E("Totitb", Money(totals.Itbis)), E("Fecven", Date(due)), E("Codven", document.SellerId), E("Notre1", Truncate(command.Concept, 100)),
            E("Notre2", string.Empty), E("Notre3", string.Empty), E("Totche", Money(0)), E("Totcar", Money(0)), E("Tipreg", 1),
            E("Regfut", string.Empty), E("Ultpag", string.Empty), E("Pagfut", Money(0)), E("Regban", 0), E("Codcue", 0), E("Codban", 0),
            E("Intpag", Money(0)), E("Monexc", Money(totals.Exempt)), E("Totcom", Money(0)), E("Totdes", Money(totals.Discount)),
            E("Totgra", Money(totals.Taxed)), E("Totgraesp", Money(0)), E("Periodo", Date(command.Date)), E("Dejado", 0), E("Codanu", 0));
        var order = 0;
        foreach (var line in command.Lines)
        {
            order++;
            var gross = CxcProcessCalculator.Round(line.Quantity * line.Price);
            var amount = CxcProcessCalculator.Round(gross - line.Discount);
            var percent = gross > 0 ? CxcProcessCalculator.Round(line.Discount * 100m / gross) : 0;
            header.Add(new XElement("Detalle",
                E("Codigo", 0), E("Despro", line.Description.Trim()), E("Canven", Qty(line.Quantity)), E("Preven", Qty(line.Price)),
                E("Mondes", Money(line.Discount)), E("Pordes", Money(percent)),
                E("Monitb", Money(line.Taxable ? CxcProcessCalculator.LineItbis(amount) : 0)), E("Importe", Money(amount)),
                E("Registro", order), E("Itbpro", line.Taxable ? 1 : 0), E("Mongraesp", Money(0)),
                E("Tasa_itbis", Money(line.Taxable ? CxcProcessCalculator.ItbisRate : 0))));
        }
        return header;
    }

    public static XElement OtherIncome(CxcPreparedDocument document)
    {
        var command = (CxcOtherIncomeCommand)document.Command;
        return new XElement("Encabezado",
            E("Fecreg", Date(command.Date)), E("Nomcli", command.ReceivedFrom.Trim()), E("Notpag", Forms(command.Payment)),
            E("Proceso", "INSERTAR"), E("Conreg", command.Concept.Trim()), E("Codtra", string.Empty), E("Codusu", document.UserId),
            E("Idtipo", command.TypeId), E("Sucursal", document.Branch), E("Moneda", command.Currency), E("Totreg", Money(document.Totals.Total)),
            E("Tasa", Money(command.Rate)), E("Refreg", command.Reference.Trim()), E("Tipreg", 0), E("Faccer", 0),
            E("Totefe", Money(command.Payment.Cash)), E("Totche", Money(command.Payment.Check)), E("Tottar", Money(command.Payment.Card)),
            E("Tottra", Money(command.Payment.Transfer)), E("Totcom", Money(0)));
    }

    public static XElement ReturnedCheck(CxcPreparedDocument document)
    {
        var command = (CxcReturnedCheckCommand)document.Command;
        var customer = document.Customer!;
        var total = document.Totals.Total;
        return new XElement("Encabezado",
            E("Fecreg", Date(command.Date)), E("Nomcli", customer.Name), E("Proceso", "INSERTAR"), E("Notre1", command.Concept.Trim()),
            E("Codtra", string.Empty), E("Refreg", command.CheckNumber.Trim()), E("Codcue", command.AccountId), E("Codusu", document.UserId),
            E("Tipreg", 5), E("Sucursal", document.Branch), E("Moneda", command.Currency), E("Totreg", Money(total)), E("Tasa", Money(command.Rate)),
            E("Totche", Money(command.CheckAmount)), E("Notre2", string.Empty), E("Notre3", string.Empty), E("Codcli", customer.Code),
            E("Codcon", customer.ConditionId), E("Balreg", Money(total)), E("Totitb", Money(0)), E("Fecven", Date(command.Date)),
            E("Codven", document.SellerId), E("Ncfreg", string.Empty), E("Totcar", Money(command.Charge)), E("Regfut", string.Empty),
            E("Ultpag", string.Empty), E("Pagfut", Money(0)), E("Codban", command.BankId), E("Intpag", Money(0)), E("Dejado", 0),
            E("Monexc", Money(0)), E("Totcom", Money(0)), E("Codanu", 0), E("Totdes", Money(0)), E("Totgra", Money(0)),
            E("Totgraesp", Money(0)), E("Periodo", Date(command.Date)), E("Fec_ven_ncf", string.Empty));
    }

    public static XElement FutureCheck(CxcPreparedDocument document)
    {
        var command = (CxcFutureCheckCommand)document.Command;
        var customer = document.Customer!;
        var header = new XElement("Encabezado",
            E("Feccob", Date(command.Date)), E("Fecdep", Date(command.DepositDate)), E("Codusu", document.UserId), E("Codban", command.BankId),
            E("Numche", command.CheckNumber), E("Sucursal", document.Branch), E("Moneda", command.Currency),
            E("Totcob", Money(document.Totals.Total)), E("Tasa", Money(command.Rate)), E("Codcli", customer.Code),
            E("Codven", document.SellerId), E("Refcob", command.Reference.Trim()));
        foreach (var line in command.Applications)
        {
            var invoice = Invoice(document, line.InvoiceNumber);
            header.Add(new XElement("Detalle", E("Numreg", invoice.Number.Trim()), E("Moncob", Money(line.Amount)),
                E("Fecreg", Date(invoice.Date)), E("Balreg", Money(invoice.Balance)), E("Monnet", Money(line.Amount))));
        }
        return header;
    }

    public static XElement Advance(CxcPreparedDocument document)
    {
        var command = (CxcAdvanceCommand)document.Command;
        var customer = document.Customer!;
        return new XElement("Encabezado",
            E("Fecreg", Date(command.Date)), E("Nomcli", customer.Name), E("Notpag", Forms(command.Payment)), E("Proceso", "INSERTAR"),
            E("Conreg", command.Concept.Trim()), E("Codtra", string.Empty), E("Codusu", document.UserId), E("Sucursal", document.Branch),
            E("Moneda", command.Currency), E("Totreg", Money(document.Totals.Total)), E("Tasa", Money(command.Rate)),
            E("Refreg", command.Reference.Trim()), E("Codcli", customer.Code), E("Tipreg", 0), E("Faccer", 0),
            E("Totefe", Money(command.Payment.Cash)), E("Totche", Money(command.Payment.Check)), E("Tottar", Money(command.Payment.Card)),
            E("Tottra", Money(command.Payment.Transfer)), E("Totcom", Money(0)));
    }

    public static XElement AdvanceApplication(CxcPreparedDocument document)
    {
        var command = (CxcAdvanceApplicationCommand)document.Command;
        var customer = document.Customer!;
        var currency = document.Advances.FirstOrDefault(item =>
            string.Equals(item.Number.Trim(), command.Lines[0].AdvanceNumber.Trim(), StringComparison.OrdinalIgnoreCase))?.Currency ?? 1;
        var header = new XElement("Encabezado",
            E("Feccob", Date(command.Date)), E("Nomcli", customer.Name), E("Notpag", command.Note.Trim()), E("Codcli", customer.Code),
            E("Codven", document.SellerId), E("Codusu", document.UserId), E("Sucursal", document.Branch), E("Moneda", currency > 0 ? currency : 1),
            E("Totcob", Money(document.Totals.Total)), E("Tasa", Money(1)), E("Refcob", command.Lines[0].AdvanceNumber.Trim()),
            E("Totdes", Money(0)), E("Totcar", Money(0)), E("Comcob", string.Empty),
            // Inferido: Totdep guarda el balance restante de los anticipos (T000000001 aplicó todo y quedó en 0).
            E("Balance_deposito", Money(document.Totals.Taxed)));
        foreach (var line in command.Lines)
            header.Add(new XElement("Detalle", E("Numfac", line.InvoiceNumber.Trim().ToUpperInvariant()), E("Monto", Money(line.Amount)),
                E("Refcob", line.AdvanceNumber.Trim().ToUpperInvariant())));
        return header;
    }

    /// <summary>XML de <c>pa_con_registros</c>; sin líneas sólo lleva <c>Codtip</c> vacío y el procedimiento omite el asiento.</summary>
    public static XElement Accounting(string entryType, IReadOnlyList<CxcAccountingLine> lines, int userId)
    {
        if (lines.Count == 0) return new XElement("Encabezado", E("Codtip", string.Empty), E("Numreg", string.Empty));
        var header = new XElement("Encabezado", E("Codtip", entryType), E("Numreg", string.Empty), E("Codusu", userId),
            E("Retorno", 0), E("Totdeb", Money(lines.Sum(line => line.Debit))), E("Totcre", Money(lines.Sum(line => line.Credit))));
        foreach (var line in lines.OrderBy(line => line.Order))
            header.Add(new XElement("Detalle", E("Codcue", line.Account.Trim()), E("Mondeb", Money(line.Debit)),
                E("Moncre", Money(line.Credit)), E("Orden", line.Order)));
        return header;
    }

    public static string PaymentNote(CxcCollectionCommand command) =>
        string.IsNullOrWhiteSpace(command.Note) ? Forms(command.Payment) : command.Note.Trim();

    /// <summary>Descripción de las formas de pago como la guarda el legacy en <c>Notpag</c> («Efectivo», «CK: …»).</summary>
    public static string Forms(CxcPaymentForms payment)
    {
        var parts = new List<string>();
        if (payment.Cash > 0) parts.Add("Efectivo");
        if (payment.Check > 0) parts.Add("Cheque");
        if (payment.Card > 0) parts.Add("Tarjeta");
        if (payment.Transfer > 0) parts.Add("Transferencia");
        return string.Join(", ", parts);
    }

    private static CxcPendingInvoice Invoice(CxcPreparedDocument document, string number) =>
        document.Invoices.First(item => string.Equals(item.Number.Trim(), number.Trim(), StringComparison.OrdinalIgnoreCase));

    private static XElement E(string name, object value) => new(name, value);
    private static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Date(DateTime value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Money(decimal value) => CxcProcessCalculator.Round(value).ToString("0.00", CultureInfo.InvariantCulture);
    private static string Qty(decimal value) => value.ToString("0.000000", CultureInfo.InvariantCulture);
    private static string Truncate(string value, int max) { var text = value.Trim(); return text.Length <= max ? text : text[..max]; }
}
