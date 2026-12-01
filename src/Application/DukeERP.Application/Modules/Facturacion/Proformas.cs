using System.Globalization;
using System.Xml.Linq;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.InventoryProcesses;
using DukeERP.Application.Modules.Platform;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Facturacion;

public sealed record ProformaSummary(int Number, DateTime Date, string Reference, int CustomerId, string CustomerName, string SellerName,
    decimal Total, bool IsCanceled, string InvoiceNumber);

public sealed record ProformaLine(int Order, int ConceptId, string Description, decimal Quantity, decimal Price, decimal DiscountPercent,
    decimal Discount, decimal Amount, decimal Itbis, bool Taxable);

public sealed record ProformaDetail
{
    public int Number { get; init; }
    public DateTime Date { get; init; }
    public DateTime DueDate { get; init; }
    public string Reference { get; init; } = string.Empty;
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerTaxId { get; init; } = string.Empty;
    public string CustomerAddress { get; init; } = string.Empty;
    public int SellerId { get; init; }
    public string SellerName { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    public int Currency { get; init; } = 1;
    public decimal Rate { get; init; } = 1;
    public decimal Taxed { get; init; }
    public decimal Exempt { get; init; }
    public decimal Discount { get; init; }
    public decimal Itbis { get; init; }
    public decimal Total { get; init; }
    public bool IsCanceled { get; init; }
    public string CancellationReason { get; init; } = string.Empty;
    public string InvoiceNumber { get; init; } = string.Empty;
    public DateTime RegisteredAt { get; init; }
    public bool IsEditable => !IsCanceled && string.IsNullOrWhiteSpace(InvoiceNumber);
    public IReadOnlyList<ProformaLine> Lines { get; init; } = [];
}

public sealed record ProformaLineInput
{
    public int ConceptId { get; init; }
    public string Description { get; init; } = string.Empty;
    public decimal Quantity { get; init; } = 1;
    public decimal Price { get; init; }
    public decimal DiscountPercent { get; init; }
    public bool Taxable { get; init; }
}

public sealed record SaveProformaCommand
{
    public DateOnly Date { get; init; }
    public DateOnly? DueDate { get; init; }
    public int CustomerId { get; init; }
    public int? SellerId { get; init; }
    public string Reference { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    public IReadOnlyList<ProformaLineInput> Lines { get; init; } = [];
}

public sealed record ProformaConcept(int Id, string Name, bool Taxable);

public sealed record ProformaCustomer(int Code, string Name, int ConditionId, int ConditionDays, int SellerId);

public sealed record ProformaTotals(decimal Taxed, decimal Exempt, decimal Discount, decimal Itbis, decimal Total,
    IReadOnlyList<ProformaLine> Lines);

public interface IProformaStore
{
    Task<PagedResult<ProformaSummary>> ListAsync(string? search, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken cancellationToken);
    Task<ProformaDetail?> GetAsync(int number, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProformaConcept>> ConceptsAsync(CancellationToken cancellationToken);
    Task<ProformaCustomer?> CustomerAsync(int customerId, CancellationToken cancellationToken);
    Task<bool> SellerExistsAsync(int sellerId, CancellationToken cancellationToken);
    Task<(int Count, int Canceled, string InvoiceNumber, DateTime RegisteredAt)> StateAsync(int number, CancellationToken cancellationToken);
}

public static class ProformaErrors
{
    public static readonly Error NotFound = Error.NotFound("Proformas.NotFound", "La proforma no existe.");
    public static readonly Error NotEditable = Error.Conflict("Proformas.NotEditable", "La proforma está anulada o ya fue facturada.");
    public static Error Invalid(string message) => Error.Validation("Proformas.Invalid", message);
}

/// <summary>
/// ProFormas de CxC (cxcdbfproforma). Alta y modificación con dbo.pa_cxc_proforma y anulación con
/// dbo.pa_cxc_proforma_cancelacion, ambos tal cual (defectos en specs/migration/facturacion-precios-spec.md).
/// </summary>
public sealed class ProformaService(IProformaStore store, IProcedureExecutor executor, IOperationalContextAccessor context)
{
    public const decimal ItbisRate = 18m;
    private const string Prefix = "Proformas";
    private const string LockResource = "DukeERP:cxcdbfproforma:write";
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public Task<PagedResult<ProformaSummary>> ListAsync(string? search, DateOnly? from, DateOnly? to, int page, int pageSize,
        CancellationToken cancellationToken = default) =>
        store.ListAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim(), from, to, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken);

    public async Task<Result<ProformaDetail>> GetAsync(int number, CancellationToken cancellationToken = default)
    {
        var detail = number > 0 ? await store.GetAsync(number, cancellationToken) : null;
        return detail is null ? Result<ProformaDetail>.Failure(ProformaErrors.NotFound) : Result<ProformaDetail>.Success(detail);
    }

    public Task<IReadOnlyList<ProformaConcept>> ConceptsAsync(CancellationToken cancellationToken = default) => store.ConceptsAsync(cancellationToken);

    public static Result<ProformaTotals> Calculate(SaveProformaCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Lines is null || command.Lines.Count is 0 or > 200) return Result<ProformaTotals>.Failure(ProformaErrors.Invalid("Agregue entre 1 y 200 conceptos."));
        decimal taxed = 0, exempt = 0, discount = 0, itbis = 0;
        var lines = new List<ProformaLine>();
        foreach (var line in command.Lines)
        {
            if (line is null || line.ConceptId <= 0 || !ProcessRules.ValidText(line.Description, 210, required: true))
                return Result<ProformaTotals>.Failure(ProformaErrors.Invalid("Cada línea requiere concepto y descripción (máximo 210 caracteres)."));
            if (line.Quantity is <= 0 or > 99_999_999m || line.Price is < 0 or > 999_999_999m || line.DiscountPercent is < 0 or > 100
                || !ProcessRules.HasScale(line.Quantity, 2) || !ProcessRules.HasScale(line.Price, 2) || !ProcessRules.HasScale(line.DiscountPercent, 2))
                return Result<ProformaTotals>.Failure(ProformaErrors.Invalid("Cantidad, precio y descuento deben ser positivos y con dos decimales."));
            // Igual que el registro de facturas CxC: importe = cantidad × precio − descuento; ITBIS 18 % sumado a conceptos gravados.
            var gross = ProcessRules.Round(line.Quantity * line.Price);
            var lineDiscount = ProcessRules.Round(gross * line.DiscountPercent / 100m);
            var amount = ProcessRules.Round(gross - lineDiscount);
            var lineItbis = line.Taxable ? ProcessRules.Round(amount * ItbisRate / 100m) : 0m;
            if (line.Taxable) taxed += amount; else exempt += amount;
            discount += lineDiscount;
            itbis += lineItbis;
            lines.Add(new ProformaLine(lines.Count + 1, line.ConceptId, line.Description.Trim(), line.Quantity, line.Price,
                line.DiscountPercent, lineDiscount, amount, lineItbis, line.Taxable));
        }

        var total = ProcessRules.Round(taxed + exempt + itbis);
        if (total is <= 0 or > ProcessRules.MaximumAmount) return Result<ProformaTotals>.Failure(ProformaErrors.Invalid("El total debe ser mayor que cero."));
        return Result<ProformaTotals>.Success(new ProformaTotals(taxed, exempt, discount, itbis, total, lines));
    }

    public Task<Result<string>> CreateAsync(SaveProformaCommand command, CancellationToken cancellationToken = default) =>
        SaveAsync(null, command, cancellationToken);

    public async Task<Result<string>> UpdateAsync(int number, SaveProformaCommand command, CancellationToken cancellationToken = default)
    {
        if (number <= 0) return Result<string>.Failure(ProformaErrors.NotFound);
        return await SaveAsync(number, command, cancellationToken);
    }

    public async Task<Result<DocumentCanceled>> CancelAsync(int number, CancelDocumentCommand command, CancellationToken cancellationToken = default)
    {
        var text = number.ToString(Invariant);
        if (number <= 0 || !ProcessRules.ValidCancellation(text, command))
            return Result<DocumentCanceled>.Failure(ProformaErrors.Invalid("Revise número, fecha y motivo obligatorio (máximo 100 caracteres)."));
        var actor = ProcessRules.ResolveActor(context);
        if (!actor.IsSuccess) return Result<DocumentCanceled>.Failure(actor.Error);
        var state = await store.StateAsync(number, cancellationToken);
        if (state.Count == 0) return Result<DocumentCanceled>.Failure(ProformaErrors.NotFound);
        if (state.Canceled != 0 || !string.IsNullOrWhiteSpace(state.InvoiceNumber)) return Result<DocumentCanceled>.Failure(ProformaErrors.NotEditable);
        // El SP valida existencia/anulación contra cxcdbfregistros (no contra cxcdbfproforma): suele rechazar con su mensaje.
        var outcome = await executor.ExecuteAsync(new ProcedureCall("dbo.pa_cxc_proforma_cancelacion",
        [
            ProcedureParameter.Text("Numreg", text, 10), ProcedureParameter.Text("Notcan", command.Reason.Trim(), 100),
            ProcedureParameter.Date("Feccan", command.Date), ProcedureParameter.WholeNumber("Usucan", actor.Value!.UserId),
            ProcedureParameter.TinyInt("Sucursal", actor.Value.Branch),
        ], LockResource, "SELECT COUNT(*) FROM dbo.cxcdbfproforma WHERE numreg = CONVERT(int, @Number) AND nulo = 1;"), cancellationToken);
        var result = ProcessRules.Interpret(outcome, Prefix, text);
        return result.IsSuccess
            ? Result<DocumentCanceled>.Success(new DocumentCanceled(text, command.Date, command.Reason.Trim()))
            : Result<DocumentCanceled>.Failure(result.Error);
    }

    private async Task<Result<string>> SaveAsync(int? number, SaveProformaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Date < new DateOnly(1990, 1, 1) || command.DueDate is { } due && due < command.Date)
            return Result<string>.Failure(ProformaErrors.Invalid("Revise la fecha y el vencimiento."));
        if (!ProcessRules.ValidText(command.Reference, 15) || !ProcessRules.ValidText(command.Notes, 300))
            return Result<string>.Failure(ProformaErrors.Invalid("La referencia admite 15 caracteres y la nota 300."));
        var totals = Calculate(command);
        if (!totals.IsSuccess) return Result<string>.Failure(totals.Error);
        var actor = ProcessRules.ResolveActor(context);
        if (!actor.IsSuccess) return Result<string>.Failure(actor.Error);
        var customer = await store.CustomerAsync(command.CustomerId, cancellationToken);
        if (customer is null) return Result<string>.Failure(ProformaErrors.Invalid("El cliente no existe o está inactivo."));
        var seller = command.SellerId is > 0 ? command.SellerId.Value : customer.SellerId;
        if (seller <= 0 || !await store.SellerExistsAsync(seller, cancellationToken))
            return Result<string>.Failure(ProformaErrors.Invalid("Seleccione un vendedor activo."));
        var concepts = (await store.ConceptsAsync(cancellationToken)).Select(concept => concept.Id).ToHashSet();
        if (command.Lines.Any(line => !concepts.Contains(line.ConceptId)))
            return Result<string>.Failure(ProformaErrors.Invalid("Uno de los conceptos no existe o está inactivo."));
        var registeredAt = DateTime.Now;
        if (number is not null)
        {
            var state = await store.StateAsync(number.Value, cancellationToken);
            if (state.Count == 0) return Result<string>.Failure(ProformaErrors.NotFound);
            if (state.Canceled != 0 || !string.IsNullOrWhiteSpace(state.InvoiceNumber)) return Result<string>.Failure(ProformaErrors.NotEditable);
            registeredAt = state.RegisteredAt;
        }

        var xml = BuildXml(number, command, customer, seller, actor.Value!, totals.Value!, registeredAt);
        var expected = number?.ToString(Invariant);
        var verification = number is null
            ? "SELECT COUNT(*) FROM dbo.cxcdbfproforma WHERE numreg = CONVERT(int, @Number) AND nulo = 0;"
            : "SELECT COUNT(*) FROM dbo.cxcdbfproforma WHERE numreg = CONVERT(int, @Number) AND nulo = 0 AND totreg = @Total;";
        var outcome = await executor.ExecuteAsync(new ProcedureCall("dbo.pa_cxc_proforma",
            [ProcedureParameter.Xml("cDetalle_xml", xml.ToString(SaveOptions.DisableFormatting))], LockResource, verification,
            new { totals.Value!.Total }), cancellationToken);
        return ProcessRules.Interpret(outcome, Prefix, expected);
    }

    /// <summary>XML que lee dbo.pa_cxc_proforma (nodos enteros sin decimales; importes con dos decimales).</summary>
    public static XElement BuildXml(int? number, SaveProformaCommand command, ProformaCustomer customer, int sellerId, ProcessActor actor,
        ProformaTotals totals, DateTime registeredAt)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(totals);
        static string Money(decimal value) => value.ToString("0.00", Invariant);
        static XElement E(string name, object value) => new(name, Convert.ToString(value, Invariant));
        var due = command.DueDate ?? command.Date.AddDays(Math.Max(customer.ConditionDays, 0));
        var notes = command.Notes.Trim();
        string Part(int index) => notes.Length > index * 100 ? notes.Substring(index * 100, Math.Min(100, notes.Length - index * 100)) : string.Empty;
        var header = new XElement("Encabezado",
            E("Numreg", number ?? 0), E("Fecreg", ProcessRules.Date(command.Date)), E("Nomcli", customer.Name),
            E("Conreg", string.Empty), E("Proceso", number is null ? "INSERTAR" : "MODIFICAR"), E("Codcli", customer.Code),
            E("Codven", sellerId), E("Codusu", actor.UserId), E("Sucursal", actor.Branch), E("Moneda", 1),
            E("Totreg", Money(totals.Total)), E("Tasa", Money(1m)), E("Refreg", command.Reference.Trim()), E("Codcon", customer.ConditionId),
            E("Balreg", Money(totals.Total)), E("Totitb", Money(totals.Itbis)), E("Fecven", ProcessRules.Date(due)),
            E("Codtra", string.Empty), E("Ncfreg", string.Empty), E("Notre1", Part(0)), E("Notre2", Part(1)), E("Notre3", Part(2)),
            E("Totche", Money(0)), E("Totcar", Money(0)), E("Tipreg", 1), E("Regfut", string.Empty), E("Dejado", 0),
            E("Monexc", Money(totals.Exempt)), E("Totcom", Money(0)), E("Codanu", 0), E("Totdes", Money(totals.Discount)),
            E("Totgra", Money(totals.Taxed)), E("Totgraesp", Money(0)), E("Periodo", ProcessRules.Date(command.Date)),
            E("Numfac", string.Empty), E("Fecha_registro", registeredAt.ToString("yyyy-MM-ddTHH:mm:ss", Invariant)));
        foreach (var line in totals.Lines)
        {
            header.Add(new XElement("Detalle",
                E("Codconc", line.ConceptId), E("Desconc", line.Description), E("Canven", Money(line.Quantity)),
                E("Preven", Money(line.Price)), E("Mondes", Money(line.Discount)), E("Pordes", Money(line.DiscountPercent)),
                E("Monitb", Money(line.Itbis)), E("Monimp", Money(line.Amount)), E("Orden", line.Order), E("Itbpro", line.Taxable ? 1 : 0),
                E("Mongra", Money(line.Taxable ? line.Amount : 0)), E("Monexe", Money(line.Taxable ? 0 : line.Amount)),
                E("Mongraesp", Money(0)), E("Tasa", Money(line.Taxable ? ItbisRate : 0))));
        }

        return header;
    }
}
