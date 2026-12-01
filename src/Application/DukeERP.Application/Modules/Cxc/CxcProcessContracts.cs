using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Cxc;

/// <summary>
/// Procesos de cuentas por cobrar (menú legacy «Ctas por Cobrar → Procesos»): 45 registros de facturas,
/// 46 recibos de ingresos, 47 notas de débito/crédito, 48 otros ingresos, 49 cheques devueltos,
/// 104 cheques futuros y 106 cobros por adelantado. Cada tipo se graba con su procedimiento legacy.
/// </summary>
public static class CxcDocumentKinds
{
    public const string InvoiceRecords = "invoice-records";
    public const string Collections = "collections";
    public const string Notes = "notes";
    public const string OtherIncome = "other-income";
    public const string ReturnedChecks = "returned-checks";
    public const string FutureChecks = "future-checks";
    public const string Advances = "advances";

    public static readonly IReadOnlyList<string> All =
        [InvoiceRecords, Collections, Notes, OtherIncome, ReturnedChecks, FutureChecks, Advances];

    public static bool IsValid(string? kind) => kind is not null && All.Contains(kind);
}

/// <summary>Línea contable propuesta o capturada para el XML de <c>pa_con_registros</c>.</summary>
public sealed record CxcAccountingLine(string Account, decimal Debit, decimal Credit, int Order, string Description = "");

/// <summary>Formas de cobro (columnas Totefe/Totche/Tottar/Tottra de los documentos legacy).</summary>
public sealed record CxcPaymentForms
{
    public decimal Cash { get; init; }
    public decimal Check { get; init; }
    public decimal Card { get; init; }
    public decimal Transfer { get; init; }
    public decimal Total => Cash + Check + Card + Transfer;
}

public sealed record CxcInvoiceRecordLineInput
{
    public string Description { get; init; } = string.Empty;
    public decimal Quantity { get; init; } = 1;
    public decimal Price { get; init; }
    public decimal Discount { get; init; }
    public bool Taxable { get; init; } = true;
}

/// <summary>Registro de factura CxC (proceso 45, <c>pa_cxc_registros_detalles</c>).</summary>
public sealed record CxcInvoiceRecordCommand
{
    public DateOnly Date { get; init; }
    public DateOnly? DueDate { get; init; }
    public int CustomerId { get; init; }
    public int? SellerId { get; init; }
    public string Reference { get; init; } = string.Empty;
    public string NcfType { get; init; } = string.Empty;
    public string Concept { get; init; } = string.Empty;
    public int Currency { get; init; } = 1;
    public decimal Rate { get; init; } = 1;
    public IReadOnlyList<CxcInvoiceRecordLineInput> Lines { get; init; } = [];
    /// <summary>Null usa la codificación propuesta; lista vacía graba sin asiento.</summary>
    public IReadOnlyList<CxcAccountingLine>? Accounting { get; init; }
}

public sealed record CxcCollectionApplicationInput
{
    public string InvoiceNumber { get; init; } = string.Empty;
    /// <summary>Monto aplicado al balance de la factura (<c>moncob</c>): incluye descuento y retenciones.</summary>
    public decimal Amount { get; init; }
    public decimal Discount { get; init; }
    public decimal Charge { get; init; }
    public decimal IsrRetention { get; init; }
    public decimal ItbisRetention { get; init; }
}

/// <summary>Recibo de ingreso / cobro (proceso 46, <c>pa_cxc_cobros</c>).</summary>
public sealed record CxcCollectionCommand
{
    public DateOnly Date { get; init; }
    public int CustomerId { get; init; }
    public int? SellerId { get; init; }
    public string Reference { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
    public string Comment { get; init; } = string.Empty;
    public int Currency { get; init; } = 1;
    public decimal Rate { get; init; } = 1;
    public CxcPaymentForms Payment { get; init; } = new();
    public string CheckNumber { get; init; } = string.Empty;
    public string BankName { get; init; } = string.Empty;
    /// <summary>Cheque futuro que este cobro marca como procesado (<c>Chefut</c>).</summary>
    public string FutureCheck { get; init; } = string.Empty;
    public IReadOnlyList<CxcCollectionApplicationInput> Applications { get; init; } = [];
}

public sealed record CxcNoteApplicationInput
{
    public string InvoiceNumber { get; init; } = string.Empty;
    public decimal Amount { get; init; }
}

/// <summary>Nota de débito (1) o crédito (2) CxC (proceso 47, <c>pa_cxc_debcre</c>).</summary>
public sealed record CxcNoteCommand
{
    public DateOnly Date { get; init; }
    public int Type { get; init; } = 2;
    public int CustomerId { get; init; }
    public int? SellerId { get; init; }
    public string Reference { get; init; } = string.Empty;
    public string Concept { get; init; } = string.Empty;
    /// <summary>Si la nota rebaja/aumenta ITBIS proporcional a la factura; si no, todo el monto es exento.</summary>
    public bool AffectsItbis { get; init; } = true;
    public bool GenerateNcf { get; init; } = true;
    public IReadOnlyList<CxcNoteApplicationInput> Applications { get; init; } = [];
    public IReadOnlyList<CxcAccountingLine>? Accounting { get; init; }
}

/// <summary>Otros ingresos (proceso 48, <c>pa_cxc_otros_ingresos</c>).</summary>
public sealed record CxcOtherIncomeCommand
{
    public DateOnly Date { get; init; }
    public string ReceivedFrom { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public string Concept { get; init; } = string.Empty;
    public int TypeId { get; init; } = 1;
    public int Currency { get; init; } = 1;
    public decimal Rate { get; init; } = 1;
    public CxcPaymentForms Payment { get; init; } = new();
    public IReadOnlyList<CxcAccountingLine>? Accounting { get; init; }
}

/// <summary>Cheque devuelto (proceso 49, <c>pa_cxc_cheques_devueltos</c>).</summary>
public sealed record CxcReturnedCheckCommand
{
    public DateOnly Date { get; init; }
    public int CustomerId { get; init; }
    public int? SellerId { get; init; }
    /// <summary>Cuenta bancaria propia donde se había depositado el cheque (<c>codcue</c>).</summary>
    public int AccountId { get; init; }
    /// <summary>Banco emisor del cheque (<c>codban</c>).</summary>
    public int BankId { get; init; }
    public string CheckNumber { get; init; } = string.Empty;
    public decimal CheckAmount { get; init; }
    public decimal Charge { get; init; }
    public string Concept { get; init; } = string.Empty;
    public int Currency { get; init; } = 1;
    public decimal Rate { get; init; } = 1;
    public IReadOnlyList<CxcAccountingLine>? Accounting { get; init; }
}

/// <summary>Cheque futuro (proceso 104, <c>pa_cxc_chequesfuturos</c>).</summary>
public sealed record CxcFutureCheckCommand
{
    public DateOnly Date { get; init; }
    public DateOnly DepositDate { get; init; }
    public int CustomerId { get; init; }
    public int? SellerId { get; init; }
    public int BankId { get; init; }
    public long CheckNumber { get; init; }
    public string Reference { get; init; } = string.Empty;
    public int Currency { get; init; } = 1;
    public decimal Rate { get; init; } = 1;
    public IReadOnlyList<CxcNoteApplicationInput> Applications { get; init; } = [];
}

/// <summary>Cobro por adelantado (proceso 106, <c>pa_cxc_cobros_adelantado</c>).</summary>
public sealed record CxcAdvanceCommand
{
    public DateOnly Date { get; init; }
    public int CustomerId { get; init; }
    public string Reference { get; init; } = string.Empty;
    public string Concept { get; init; } = string.Empty;
    public int Currency { get; init; } = 1;
    public decimal Rate { get; init; } = 1;
    public CxcPaymentForms Payment { get; init; } = new();
    public IReadOnlyList<CxcAccountingLine>? Accounting { get; init; }
}

public sealed record CxcAdvanceApplicationInput
{
    public string AdvanceNumber { get; init; } = string.Empty;
    public string InvoiceNumber { get; init; } = string.Empty;
    public decimal Amount { get; init; }
}

/// <summary>Aplicar cobros por adelantado a facturas (proceso 106, <c>pa_cxc_aplicar_depositos</c>).</summary>
public sealed record CxcAdvanceApplicationCommand
{
    public DateOnly Date { get; init; }
    public int CustomerId { get; init; }
    public int? SellerId { get; init; }
    public string Note { get; init; } = string.Empty;
    public IReadOnlyList<CxcAdvanceApplicationInput> Lines { get; init; } = [];
}

public sealed record CxcCancelCommand
{
    public DateOnly Date { get; init; }
    public string Reason { get; init; } = string.Empty;
}

/// <summary>Datos del cliente necesarios para grabar (maestro compartido <c>Duke_Comun.dbo.cxcdbfclientes</c>).</summary>
public sealed record CxcCustomerSnapshot(int Code, string Name, string Rnc, string Address, string Phone, int SellerId, int ConditionId,
    int ConditionDays, int RawStatus);

/// <summary>Documento CxC abierto (<c>cxcdbfregistros</c>) al que se puede aplicar un cobro o nota.</summary>
public sealed record CxcPendingInvoice(string Number, DateTime Date, DateTime? DueDate, string Reference, string Ncf,
    int RecordType, int Currency, int SellerId, decimal Total, decimal Itbis, decimal Exempt, decimal Balance,
    decimal FutureCheck);

/// <summary>Cobro por adelantado con balance disponible (<c>cxcdbfingresos</c>, secuencia 37).</summary>
public sealed record CxcOpenAdvance(string Number, DateTime Date, string Reference, string Concept, int Currency,
    decimal Total, decimal Balance);

public sealed record CxcOption(string Code, string Description);

public sealed record CxcBankAccountOption(int Code, string Number, string BankName, string LedgerAccount, int Currency);

public sealed record CxcProcessCatalogs(IReadOnlyList<CxcOption> Banks, IReadOnlyList<CxcBankAccountOption> BankAccounts,
    IReadOnlyList<CxcOption> InvoiceNcfTypes, IReadOnlyList<CxcOption> IncomeTypes, IReadOnlyList<CxcOption> Currencies,
    IReadOnlyList<CxcOption> Sellers);

public sealed record CxcProcessPreview(decimal Subtotal, decimal Discount, decimal Charge, decimal Itbis, decimal Exempt,
    decimal Taxed, decimal IsrRetention, decimal ItbisRetention, decimal Total, string AccountingType,
    IReadOnlyList<CxcAccountingLine> Accounting, IReadOnlyList<string> Warnings);

public sealed record CxcProcessResult(string Kind, string Number, string Ncf, decimal Total);

public sealed record CxcDocumentLine(string Document, DateTime? Date, string Description, decimal Quantity, decimal Price,
    decimal Amount, decimal Discount, decimal Charge, decimal IsrRetention, decimal ItbisRetention, decimal Itbis,
    decimal Net, decimal Balance);

/// <summary>Detalle genérico de un documento CxC para consulta e impresión.</summary>
public sealed record CxcDocumentDetail
{
    public string Kind { get; init; } = string.Empty;
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public DateTime? DueDate { get; init; }
    public DateTime? DepositDate { get; init; }
    public string Time { get; init; } = string.Empty;
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerRnc { get; init; } = string.Empty;
    public string CustomerAddress { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public string SellerName { get; init; } = string.Empty;
    public string UserName { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public string Ncf { get; init; } = string.Empty;
    public string ModifiedNcf { get; init; } = string.Empty;
    public string Concept { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
    public int Type { get; init; }
    public string TypeDescription { get; init; } = string.Empty;
    public string CurrencyAbbreviation { get; init; } = string.Empty;
    public string CurrencyName { get; init; } = string.Empty;
    public decimal Rate { get; init; } = 1;
    public decimal Subtotal { get; init; }
    public decimal Discount { get; init; }
    public decimal Charge { get; init; }
    public decimal Taxed { get; init; }
    public decimal Exempt { get; init; }
    public decimal Itbis { get; init; }
    public decimal IsrRetention { get; init; }
    public decimal ItbisRetention { get; init; }
    public decimal Total { get; init; }
    public decimal Balance { get; init; }
    public decimal Cash { get; init; }
    public decimal Check { get; init; }
    public decimal Card { get; init; }
    public decimal Transfer { get; init; }
    public string CheckNumber { get; init; } = string.Empty;
    public string BankName { get; init; } = string.Empty;
    public string AccountName { get; init; } = string.Empty;
    public decimal? CustomerBalanceAfter { get; init; }
    public decimal? CustomerBalanceBefore { get; init; }
    public string AccountingEntry { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public bool Cancelled { get; init; }
    public DateTime? CancelDate { get; init; }
    public string CancelReason { get; init; } = string.Empty;
    public IReadOnlyList<CxcDocumentLine> Lines { get; init; } = [];
    public IReadOnlyList<CxcAccountingLine> AccountingLines { get; init; } = [];
}

/// <summary>Documento listo para grabar: el XML lo arma Infraestructura a partir de estos valores ya calculados.</summary>
public sealed record CxcPreparedDocument(string Kind, CxcCustomerSnapshot? Customer, int SellerId, int UserId, int Branch,
    object Command, CxcProcessPreview Totals, IReadOnlyList<CxcPendingInvoice> Invoices, CxcBankAccountOption? Account,
    string NcfType, IReadOnlyList<CxcOpenAdvance> Advances);

public sealed record CxcCancellation(string Kind, string Number, DateOnly Date, string Reason, int UserId, int Branch);

public static class CxcProcessErrors
{
    public static Error Invalid(string description) => Error.Validation("Cxc.InvalidDocument", description);
    public static Error InvalidContext { get; } = Error.Validation("Cxc.InvalidContext",
        "La sesión no tiene un usuario o sucursal operativa válida para grabar.");
    public static Error CustomerNotFound(int id) => Error.NotFound("Cxc.CustomerNotFound", $"El cliente {id} no existe.");
    public static Error DocumentNotFound(string number) => Error.NotFound("Cxc.DocumentNotFound", $"El documento {number} no existe.");
    public static Error InvoiceNotAvailable(string number) => Error.Conflict("Cxc.InvoiceNotAvailable",
        $"La factura {number} no está pendiente para este cliente y moneda.");
    public static Error ExceedsBalance(string number) => Error.Conflict("Cxc.ExceedsBalance",
        $"El monto aplicado a {number} supera su balance pendiente.");
    public static Error AccountingNotBalanced { get; } = Error.Validation("Cxc.AccountingNotBalanced",
        "La codificación contable debe cuadrar débitos con créditos y por el total del documento.");
    public static Error AccountingAccountInvalid { get; } = Error.Validation("Cxc.AccountingAccountInvalid",
        "Una cuenta de la codificación no existe o está anulada en el catálogo.");
    public static Error CannotCancel(string description) => Error.Conflict("Cxc.CannotCancel", description);
    public static Error ProcedureFailed(string description) => Error.Failure("Cxc.ProcedureFailed", description);
}

/// <summary>Puerto de lectura/escritura de los procesos CxC (implementación Dapper en Infraestructura).</summary>
public interface ICxcProcessStore
{
    Task<Result<CxcProcessCatalogs>> GetCatalogsAsync(CancellationToken cancellationToken = default);
    Task<CxcCustomerSnapshot?> GetCustomerAsync(int customerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CxcPendingInvoice>> GetPendingInvoicesAsync(int customerId, int? currency, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CxcOpenAdvance>> GetOpenAdvancesAsync(int customerId, CancellationToken cancellationToken = default);
    Task<CxcBankAccountOption?> GetBankAccountAsync(int accountId, CancellationToken cancellationToken = default);
    Task<bool> BankExistsAsync(int bankId, CancellationToken cancellationToken = default);
    Task<bool> AccountsAreActiveAsync(IReadOnlyCollection<string> accounts, CancellationToken cancellationToken = default);
    Task<decimal> GetRncThresholdAsync(CancellationToken cancellationToken = default);
    Task<Result<CxcProcessResult>> CreateAsync(CxcPreparedDocument document, CancellationToken cancellationToken = default);
    Task<Result<CxcProcessResult>> ApplyAdvancesAsync(CxcPreparedDocument document, CancellationToken cancellationToken = default);
    Task<Result<CxcProcessResult>> CancelAsync(CxcCancellation cancellation, CancellationToken cancellationToken = default);
    Task<CxcDocumentDetail?> GetDocumentAsync(string kind, string number, CancellationToken cancellationToken = default);
}

public interface ICxcProcesses
{
    Task<Result<CxcProcessCatalogs>> GetCatalogsAsync(CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcPendingInvoice>>> GetPendingInvoicesAsync(int customerId, int? currency, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcOpenAdvance>>> GetOpenAdvancesAsync(int customerId, CancellationToken cancellationToken = default);
    Task<Result<CxcProcessPreview>> PreviewAsync(string kind, object command, CancellationToken cancellationToken = default);
    Task<Result<CxcProcessResult>> CreateAsync(string kind, object command, CancellationToken cancellationToken = default);
    Task<Result<CxcProcessResult>> ApplyAdvancesAsync(CxcAdvanceApplicationCommand command, CancellationToken cancellationToken = default);
    Task<Result<CxcProcessResult>> CancelAsync(string kind, string number, CxcCancelCommand command, CancellationToken cancellationToken = default);
    Task<Result<CxcDocumentDetail>> GetDocumentAsync(string kind, string number, CancellationToken cancellationToken = default);
}
