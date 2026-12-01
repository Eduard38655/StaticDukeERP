using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Cxc;

// Tipos de registro de cxcdbfregistros.tipreg (comentario de pro_cxc_balance_Fecha): 1=registro CxC, 2=venta, 5=cheque devuelto.
public static class CxcTiposRegistro
{
    public const int RegistroCxc = 1;
    public const int Venta = 2;
    public const int ChequeDevuelto = 5;

    public static string Describir(int tipo) => tipo switch
    {
        RegistroCxc => "Registro CxC",
        Venta => "Venta",
        ChequeDevuelto => "Cheque devuelto",
        _ => $"Tipo {tipo}"
    };
}

public sealed record CxcOpcion(int Code, string Description);

public sealed record CxcCatalogos(IReadOnlyList<CxcOpcion> TiposCliente, IReadOnlyList<CxcOpcion> Vendedores,
    IReadOnlyList<CxcOpcion> Ciudades, IReadOnlyList<CxcOpcion> Rutas, IReadOnlyList<CxcOpcion> Sectores,
    IReadOnlyList<CxcOpcion> Monedas, IReadOnlyList<CxcOpcion> TiposIngreso, IReadOnlyList<CxcOpcion> CuentasBanco,
    IReadOnlyList<CxcOpcion> Condiciones, IReadOnlyList<CxcOpcion> TiposNcf);

public sealed record CxcClienteOpcion(int Code, string Name, string Rnc, int RawStatus);

/// <summary>Filtros comunes de clasificación de clientes que repiten las pantallas de reportes del legacy.</summary>
public abstract record CxcFiltroClientes
{
    public int? CustomerId { get; init; }
    public int? CustomerTypeId { get; init; }
    public int? SellerId { get; init; }
    public int? CityId { get; init; }
    public int? RouteId { get; init; }
    public int? SectorId { get; init; }
    /// <summary>all | yes | no (cueinc del cliente).</summary>
    public string Uncollectible { get; init; } = "all";
    public int Currency { get; init; } = 1;

    protected bool ClientesValidos(bool includeCurrency = true) => CustomerId is null or > 0 && CustomerTypeId is null or > 0
        && SellerId is null or > 0 && CityId is null or > 0 && RouteId is null or > 0 && SectorId is null or > 0
        && Uncollectible is "all" or "yes" or "no" && (!includeCurrency || Currency is > 0 and < 1000);
}

public sealed record CxcCustomerDirectoryFilter : CxcFiltroClientes
{
    public int? CodeFrom { get; init; }
    public int? CodeTo { get; init; }
    public DateOnly? JoinedFrom { get; init; }
    public DateOnly? JoinedTo { get; init; }
    public string? Name { get; init; }
    public int? ConditionId { get; init; }
    public int? NcfTypeId { get; init; }
    /// <summary>all | active | cancelled (nulo).</summary>
    public string Status { get; init; } = "active";
    /// <summary>all | yes | no: cobra ITBIS cuando noitbi = 0.</summary>
    public string Itbis { get; init; } = "all";
    /// <summary>all | with | without: existencia de registros CxC activos en la empresa consultada.</summary>
    public string Movement { get; init; } = "all";
    /// <summary>none | city | type | seller | route | priceLevel (código tippre).</summary>
    public string GroupBy { get; init; } = "none";
    public string OrderBy { get; init; } = "name";

    public Error? Validate() => !ClientesValidos(includeCurrency: false) || CodeFrom is <= 0 || CodeTo is <= 0
        || CodeFrom > CodeTo || JoinedFrom < new DateOnly(1753, 1, 1) || JoinedTo >= DateOnly.MaxValue
        || JoinedTo < new DateOnly(1753, 1, 1) || JoinedFrom >= DateOnly.MaxValue || JoinedFrom > JoinedTo
        || Name?.Trim().Length > 100 || ConditionId is <= 0 || NcfTypeId is <= 0
        || Status is not ("all" or "active" or "cancelled") || Itbis is not ("all" or "yes" or "no")
        || Movement is not ("all" or "with" or "without")
        || GroupBy is not ("none" or "city" or "type" or "seller" or "route" or "priceLevel")
        || OrderBy is not ("name" or "code")
        ? Error.Validation("Cxc.InvalidFilter", "Revise los códigos, fechas de ingreso y filtros de clientes.") : null;
}

public sealed record CxcPaymentAgreementsFilter
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public int? CustomerId { get; init; }
    public string? Name { get; init; }
    public string Status { get; init; } = "active";
    /// <summary>Solo all: el significado de estacu está pendiente de confirmar.</summary>
    public string Situation { get; init; } = "all";
    public string OrderBy { get; init; } = "date";

    public Error? Validate() => !CxcInvoiceRecordsFilter.RangoValido(From, To) || CustomerId is <= 0
        || Name?.Trim().Length > 100 || Status is not ("all" or "active" or "cancelled")
        || Situation != "all" || OrderBy is not ("date" or "customer")
        ? Error.Validation("Cxc.InvalidFilter", "Revise el rango (máximo 366 días) y los filtros de acuerdos. La situación disponible es Todos.") : null;
}

public sealed record CxcBalanceFilter : CxcFiltroClientes
{
    public DateOnly AsOf { get; init; }
    public DateOnly? DueFrom { get; init; }
    public DateOnly? DueTo { get; init; }
    public bool IncludeCxcRecords { get; init; } = true;
    public bool IncludeSales { get; init; } = true;
    public bool IncludeReturnedChecks { get; init; } = true;
    /// <summary>all | overdue | current, comparando la fecha de vencimiento con la fecha de corte.</summary>
    public string Maturity { get; init; } = "all";
    /// <summary>all | positive | negative | zero | nonzero, evaluado sobre el balance total del cliente.</summary>
    public string Balance { get; init; } = "nonzero";
    /// <summary>name | code.</summary>
    public string OrderBy { get; init; } = "name";

    public Error? Validate() => AsOf < new DateOnly(1753, 1, 1) || AsOf >= DateOnly.MaxValue || !ClientesValidos()
        || DueFrom > DueTo || !(IncludeCxcRecords || IncludeSales || IncludeReturnedChecks)
        || Maturity is not ("all" or "overdue" or "current")
        || Balance is not ("all" or "positive" or "negative" or "zero" or "nonzero")
        || OrderBy is not ("name" or "code")
        ? Error.Validation("Cxc.InvalidFilter", "Revise la fecha de corte, el rango de vencimiento, los tipos de registro y los filtros del reporte.")
        : null;
}

public sealed record CxcStatementFilter
{
    public int CustomerId { get; init; }
    public int Currency { get; init; } = 1;

    public Error? Validate() => CustomerId <= 0 || Currency is <= 0 or >= 1000
        ? Error.Validation("Cxc.InvalidFilter", "Seleccione el cliente y la moneda del estado de cuenta.") : null;
}

public sealed record CxcMovementsFilter
{
    public int CustomerId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly To { get; init; }
    public int Currency { get; init; } = 1;

    public Error? Validate() => CustomerId <= 0 || Currency is <= 0 or >= 1000 || To < new DateOnly(1753, 1, 1)
        || To >= DateOnly.MaxValue || From < new DateOnly(1753, 1, 1) || From > To
        ? Error.Validation("Cxc.InvalidFilter", "Seleccione el cliente y un rango de fechas válido.") : null;
}

public sealed record CxcInvoiceRecordsFilter : CxcFiltroClientes
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public bool IncludeCxcRecords { get; init; } = true;
    public bool IncludeSales { get; init; } = true;
    public bool IncludeReturnedChecks { get; init; } = true;
    /// <summary>all | active | cancelled (cxcdbfregistros.nulo).</summary>
    public string Status { get; init; } = "active";
    /// <summary>all | with | without.</summary>
    public string Ncf { get; init; } = "all";
    /// <summary>all | greater | less | equal, comparado con el monto total del registro.</summary>
    public string AmountOperator { get; init; } = "all";
    public decimal? Amount { get; init; }
    /// <summary>date | document | customer.</summary>
    public string OrderBy { get; init; } = "date";

    public Error? Validate() => !RangoValido(From, To) || !ClientesValidos()
        || !(IncludeCxcRecords || IncludeSales || IncludeReturnedChecks)
        || Status is not ("all" or "active" or "cancelled") || Ncf is not ("all" or "with" or "without")
        || AmountOperator is not ("all" or "greater" or "less" or "equal")
        || (AmountOperator != "all" && Amount is null) || Amount is < 0 or > 999_999_999_999m
        || OrderBy is not ("date" or "document" or "customer")
        ? Error.Validation("Cxc.InvalidFilter", "Revise el rango (máximo 366 días), los tipos de registro, el monto y los filtros del reporte.")
        : null;

    internal static bool RangoValido(DateOnly from, DateOnly to) => from >= new DateOnly(1753, 1, 1)
        && to < DateOnly.MaxValue && from <= to && to.DayNumber - from.DayNumber <= 365;
}

public sealed record CxcCollectionsFilter : CxcFiltroClientes
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    /// <summary>all | active | cancelled (cxcdbfcobros.nulo).</summary>
    public string Status { get; init; } = "all";
    /// <summary>all | yes | no (cxcdbfcobros.chedev).</summary>
    public string ReturnedCheck { get; init; } = "all";
    public bool OnlyCash { get; init; }
    public bool OnlyChecks { get; init; }
    public bool OnlyTransfers { get; init; }
    public bool OnlyCards { get; init; }
    /// <summary>date | document | customer.</summary>
    public string OrderBy { get; init; } = "date";

    public Error? Validate() => !CxcInvoiceRecordsFilter.RangoValido(From, To) || !ClientesValidos()
        || Status is not ("all" or "active" or "cancelled") || ReturnedCheck is not ("all" or "yes" or "no")
        || OrderBy is not ("date" or "document" or "customer")
        ? Error.Validation("Cxc.InvalidFilter", "Revise el rango (máximo 366 días) y los filtros del reporte.")
        : null;
}

public sealed record CxcNotesFilter : CxcFiltroClientes
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    /// <summary>credit | debit (cxcdbfdebcre.TipReg 2 | 1).</summary>
    public string NoteType { get; init; } = "credit";
    /// <summary>Incluye las notas generadas por devoluciones de ventas (tipcre = 0).</summary>
    public bool IncludeReturns { get; init; } = true;
    /// <summary>all | upTo30 | over30: días entre la factura afectada y la nota.</summary>
    public string Days { get; init; } = "all";
    /// <summary>all | with | without.</summary>
    public string Ncf { get; init; } = "all";
    /// <summary>all | active | cancelled (nulo).</summary>
    public string Status { get; init; } = "all";
    /// <summary>date | document | customer.</summary>
    public string OrderBy { get; init; } = "date";

    public Error? Validate() => !CxcInvoiceRecordsFilter.RangoValido(From, To) || !ClientesValidos()
        || NoteType is not ("credit" or "debit") || Days is not ("all" or "upTo30" or "over30")
        || Ncf is not ("all" or "with" or "without") || Status is not ("all" or "active" or "cancelled")
        || OrderBy is not ("date" or "document" or "customer")
        ? Error.Validation("Cxc.InvalidFilter", "Revise el rango (máximo 366 días) y los filtros del reporte.")
        : null;
}

public sealed record CxcOtherIncomeFilter
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    /// <summary>Texto contenido en «A nombre de» (cxcdbfingresos.nomcli).</summary>
    public string? Name { get; init; }
    public int? IncomeTypeId { get; init; }
    /// <summary>all | active | cancelled (nulo).</summary>
    public string Status { get; init; } = "all";
    public int Currency { get; init; } = 1;
    /// <summary>date | document | name.</summary>
    public string OrderBy { get; init; } = "date";

    public Error? Validate() => !CxcInvoiceRecordsFilter.RangoValido(From, To) || Name?.Trim().Length > 60
        || IncomeTypeId is <= 0 || Status is not ("all" or "active" or "cancelled") || Currency is <= 0 or >= 1000
        || OrderBy is not ("date" or "document" or "name")
        ? Error.Validation("Cxc.InvalidFilter", "Revise el rango (máximo 366 días) y los filtros del reporte.")
        : null;
}

public sealed record CxcReturnedChecksFilter : CxcFiltroClientes
{
    /// <summary>Opcional: la pantalla legacy la deja vacía para listar desde el inicio.</summary>
    public DateOnly? From { get; init; }
    public DateOnly To { get; init; }
    /// <summary>all | active | cancelled (nulo).</summary>
    public string Status { get; init; } = "active";
    /// <summary>date | document | customer.</summary>
    public string OrderBy { get; init; } = "date";

    public Error? Validate() => To < new DateOnly(1753, 1, 1) || To >= DateOnly.MaxValue
        || From < new DateOnly(1753, 1, 1) || From > To || !ClientesValidos()
        || Status is not ("all" or "active" or "cancelled") || OrderBy is not ("date" or "document" or "customer")
        ? Error.Validation("Cxc.InvalidFilter", "Revise las fechas y los filtros del reporte.")
        : null;
}

public sealed record CxcAdvancesFilter
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public int? CustomerId { get; init; }
    /// <summary>all | active | cancelled (nulo).</summary>
    public string Status { get; init; } = "all";
    public int Currency { get; init; } = 1;
    /// <summary>Solo anticipos con balance pendiente de aplicar.</summary>
    public bool OnlyWithBalance { get; init; }
    /// <summary>date | document | customer.</summary>
    public string OrderBy { get; init; } = "date";

    public Error? Validate() => !CxcInvoiceRecordsFilter.RangoValido(From, To) || CustomerId is <= 0
        || Status is not ("all" or "active" or "cancelled") || Currency is <= 0 or >= 1000
        || OrderBy is not ("date" or "document" or "customer")
        ? Error.Validation("Cxc.InvalidFilter", "Revise el rango (máximo 366 días) y los filtros del reporte.")
        : null;
}

public sealed record CxcDepositsFilter
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public int? AccountId { get; init; }
    /// <summary>0 = todas las monedas.</summary>
    public int Currency { get; init; }
    /// <summary>all | active | cancelled (nulo).</summary>
    public string Status { get; init; } = "active";
    /// <summary>date | document.</summary>
    public string OrderBy { get; init; } = "date";

    public Error? Validate() => !CxcInvoiceRecordsFilter.RangoValido(From, To) || AccountId is <= 0
        || Currency is < 0 or >= 1000 || Status is not ("all" or "active" or "cancelled")
        || OrderBy is not ("date" or "document")
        ? Error.Validation("Cxc.InvalidFilter", "Revise el rango (máximo 366 días) y los filtros del reporte.")
        : null;
}

public sealed record CxcFutureChecksFilter : CxcFiltroClientes
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    /// <summary>registered | deposit: rango sobre la fecha de registro o la fecha a depositar.</summary>
    public string DateField { get; init; } = "registered";
    /// <summary>all | pending | cashed (estcob vacío o con el cobro que lo aplicó).</summary>
    public string State { get; init; } = "all";
    /// <summary>all | active | cancelled (nulo).</summary>
    public string Status { get; init; } = "active";
    /// <summary>date | deposit | customer.</summary>
    public string OrderBy { get; init; } = "deposit";

    public Error? Validate() => !CxcInvoiceRecordsFilter.RangoValido(From, To) || !ClientesValidos()
        || DateField is not ("registered" or "deposit") || State is not ("all" or "pending" or "cashed")
        || Status is not ("all" or "active" or "cancelled") || OrderBy is not ("date" or "deposit" or "customer")
        ? Error.Validation("Cxc.InvalidFilter", "Revise el rango (máximo 366 días) y los filtros del reporte.")
        : null;
}

/// <summary>Una fila de pro_cxc_balance_Fecha: documento con balance distinto de cero a la fecha de corte.</summary>
public sealed record CxcBalanceRow(string Document, DateTime Date, DateTime? DueDate, string Reference, string Ncf,
    int RecordType, int Days, decimal Balance, decimal Total, decimal FutureCheck, int CustomerId, string CustomerName,
    string Phone, string Cellphone, string Address, string Rnc, int Uncollectible, string LastPaymentNumber,
    DateTime? LastPaymentDate, decimal LastPaymentAmount, string SellerName, string RouteName, string CurrencyAbbreviation,
    int SellerId = 0, int RouteId = 0);

public sealed record CxcMovementRow(string Document, DateTime Date, int Kind, int? RecordType, string Reference,
    decimal Debit, decimal Credit, decimal Pending, decimal FutureCheck, decimal Cash, decimal Check, decimal Card,
    decimal Transfer);

public sealed record CxcInvoiceRecordRow(string Document, DateTime Date, string Reference, string Ncf, int CustomerId,
    string CustomerName, int RecordType, decimal Exempt, decimal Taxed, decimal Itbis, decimal Total, decimal Balance,
    int RawStatus, string SellerName, string CurrencyAbbreviation, DateTime? DueDate = null);

public sealed record CxcCollectionRow(string Document, DateTime Date, string Reference, int CustomerId,
    string CustomerName, int SellerId, string SellerName, string CurrencyAbbreviation, decimal Subtotal,
    decimal Discount, decimal IsrRetention, decimal ItbisRetention, decimal Net, decimal Cash, decimal Check,
    decimal Card, decimal Transfer, int ReturnedCheck, int RawStatus, string PaymentNote = "", decimal Charge = 0m);

public sealed record CxcNoteRow(string Document, DateTime Date, string InvoiceNumber, DateTime? InvoiceDate, int Days,
    int CustomerId, string CustomerName, string Rnc, string Ncf, string ModifiedNcf, string Concept, decimal Taxed,
    decimal Exempt, decimal Itbis, decimal Total, bool IsReturn, int RawStatus, string SellerName, string CurrencyAbbreviation);

public sealed record CxcOtherIncomeRow(string Document, DateTime Date, string Reference, string Name, string Concept,
    int TypeId, string TypeDescription, decimal Cash, decimal Check, decimal Card, decimal Transfer, decimal Total,
    int RawStatus, string CurrencyAbbreviation);

public sealed record CxcReturnedCheckRow(string Document, DateTime Date, string CheckNumber, int CustomerId,
    string CustomerName, string BankName, string AccountNumber, string Concept, decimal CheckAmount, decimal Charge,
    decimal Total, decimal Balance, int RawStatus, string CurrencyAbbreviation);

public sealed record CxcAdvanceRow(string Document, DateTime Date, string Reference, int CustomerId, string Name,
    string Concept, decimal Cash, decimal Check, decimal Card, decimal Transfer, decimal Total, decimal Balance,
    int RawStatus, string CurrencyAbbreviation);

public sealed record CxcAdvanceApplicationRow(string AdvanceDocument, string Document, DateTime Date, string InvoiceNumber,
    decimal Amount);

public sealed record CxcDepositRow(int Number, DateTime Date, string AccountNumber, string BankName, int Count,
    decimal Cash, decimal Check, decimal Total, int RawStatus, string CurrencyAbbreviation);

public sealed record CxcFutureCheckRow(string Document, DateTime Date, DateTime DepositDate, int CustomerId,
    string CustomerName, string CheckNumber, string BankName, string CashedBy, decimal Total, int RawStatus,
    string CurrencyAbbreviation);

public sealed record CxcCustomerDirectoryRow(int CustomerId, string Name, string Rnc, string Address, string Phone,
    string Cellphone, string Email, string CustomerType, string City, string Route, string Sector, string Condition,
    string SellerName, decimal CreditLimit, DateTime JoinedDate, int PriceLevel, int NcfTypeId, int NoItbis,
    int Uncollectible, int RawStatus, DateTime? LastInvoiceDate);

public sealed record CxcPaymentAgreementRow(int Number, int CustomerId, string CustomerName, DateTime Date,
    string Note, int Shift, decimal Amount, int RawStatus, int? RawSituation);

public interface ICxcReportQueries
{
    Task<Result<CxcCatalogos>> GetCatalogsAsync(CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcClienteOpcion>>> SearchCustomersAsync(string? search, CancellationToken cancellationToken = default);
    Task<Result<CxcClienteOpcion>> GetCustomerAsync(int customerId, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcBalanceRow>>> GetBalanceAsync(CxcBalanceFilter filter, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcMovementRow>>> GetMovementsAsync(CxcMovementsFilter filter, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcInvoiceRecordRow>>> GetInvoiceRecordsAsync(CxcInvoiceRecordsFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcCollectionRow>>> GetCollectionsAsync(CxcCollectionsFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcNoteRow>>> GetNotesAsync(CxcNotesFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcOtherIncomeRow>>> GetOtherIncomeAsync(CxcOtherIncomeFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcReturnedCheckRow>>> GetReturnedChecksAsync(CxcReturnedChecksFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcAdvanceRow>>> GetAdvancesAsync(CxcAdvancesFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcAdvanceApplicationRow>>> GetAdvanceApplicationsAsync(IReadOnlyList<string> advances, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcDepositRow>>> GetDepositsAsync(CxcDepositsFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcFutureCheckRow>>> GetFutureChecksAsync(CxcFutureChecksFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcCustomerDirectoryRow>>> GetCustomerDirectoryAsync(CxcCustomerDirectoryFilter filter, int limit, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<CxcPaymentAgreementRow>>> GetPaymentAgreementsAsync(CxcPaymentAgreementsFilter filter, int limit, CancellationToken cancellationToken = default);
}
