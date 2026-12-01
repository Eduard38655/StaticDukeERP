namespace DukeERP.Application.Modules.Invoices;

/// <summary>Forma de pago de una línea de pago: "Efectivo", "Tarjeta" o "Cheque".</summary>
public sealed record InvoicePaymentInput
{
    public string Method { get; init; } = string.Empty;
    public decimal Amount { get; init; }
}

public sealed record CreateInvoiceCommand
{
    /// <summary>Número de la pre-factura (invdbfprefactura.numfac) a convertir.</summary>
    public int PreInvoiceNumber { get; init; }

    /// <summary>Cliente al que se facturará; si se omite, se usa el registrado en la pre-factura.</summary>
    public int? CustomerId { get; init; }

    /// <summary>Tipo de e-NCF a asignar (p. ej. "31" Crédito Fiscal, "32" Consumo).</summary>
    public string NcfType { get; init; } = string.Empty;

    /// <summary>0 = contado, 1 = crédito (Tipfac).</summary>
    public int InvoiceKind { get; init; }

    /// <summary>Empleado vendedor asignado a la factura (Codven).</summary>
    public int SalespersonId { get; init; }

    /// <summary>Fecha de vencimiento, requerida solo para factura a crédito.</summary>
    public DateTime? DueDate { get; init; }

    public IReadOnlyList<InvoicePaymentInput> Payments { get; init; } = [];
}

public sealed record InvoiceCreatedDto
{
    public bool DetailsPending { get; init; }
    public bool OwnerAssignmentPending { get; init; }
    public string Number { get; init; } = string.Empty;
    public string Ncf { get; init; } = string.Empty;
    public DateTime? NcfDueDate { get; init; }
    public decimal Total { get; init; }
    public decimal CreditAmount { get; init; }
    public decimal PaidAmount { get; init; }
}

/// <summary>Línea de producto para facturar directamente (sin partir de una pre-factura).</summary>
public sealed record CreateInvoiceLineInput
{
    public int ProductId { get; init; }
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal DiscountPercent { get; init; }
}

/// <summary>Venta general por cliente. NcfType vacío significa explícitamente sin comprobante.</summary>
public sealed record CreateGeneralInvoiceCommand
{
    public int CustomerId { get; init; }
    public required string NcfType { get; init; }
    public int InvoiceKind { get; init; }
    public int SalespersonId { get; init; }
    public string? Rnc { get; init; }
    public DateTime? DueDate { get; init; }
    public string Comment { get; init; } = string.Empty;
    public IReadOnlyList<InvoicePaymentInput> Payments { get; init; } = [];
    public IReadOnlyList<CreateInvoiceLineInput> Lines { get; init; } = [];
}

/// <summary>
/// Comando para facturar directamente desde la pantalla de Facturación: arma la factura
/// (vehículo, cliente, líneas) desde cero, opcionalmente referenciando una pre-factura
/// (<see cref="PreInvoiceNumber"/> &gt; 0) para que el procedimiento legacy la marque como
/// procesada al mismo tiempo que crea la factura.
/// </summary>
public sealed record CreateInvoiceDirectCommand
{
    /// <summary>Vehículo (dbo.vehdbfvehiculos) del que se toma el cliente, placa y descripción.</summary>
    public int VehicleId { get; init; }

    /// <summary>Cliente a facturar; si se omite se usa el cliente asignado al vehículo.</summary>
    public int? CustomerId { get; init; }

    /// <summary>Tipo de e-NCF a asignar (p. ej. "31" Crédito Fiscal, "32" Consumo).</summary>
    public string NcfType { get; init; } = string.Empty;

    /// <summary>0 = contado, 1 = crédito (Tipfac).</summary>
    public int InvoiceKind { get; init; }

    /// <summary>Empleado vendedor asignado a la factura (Codven).</summary>
    public int SalespersonId { get; init; }

    /// <summary>RNC/Cédula a facturar; si se omite se usa el del cliente del vehículo.</summary>
    public string? Rnc { get; init; }

    /// <summary>Fecha de vencimiento, requerida solo para factura a crédito.</summary>
    public DateTime? DueDate { get; init; }

    /// <summary>KMS / MILLAS: lectura actual del odómetro.</summary>
    public decimal CurrentMileage { get; init; }

    /// <summary>
    /// Códigos de «Cambios cada» y «Tiempo» (ver PreInvoices.OilChangeSchedule); con ellos se calculan
    /// invdbfventas.kmscam (KMS + intervalo) y tiecam (fecha + días).
    /// </summary>
    public int ChangeIntervalCode { get; init; }

    public int ChangeTimeCode { get; init; }

    /// <summary>Empleados que atendieron el vehículo (máx. 3, Emp001-Emp003).</summary>
    public IReadOnlyList<int> EmployeeIds { get; init; } = [];

    public string Comment { get; init; } = string.Empty;

    /// <summary>Número de pre-factura a marcar como procesada; 0 si se factura desde cero.</summary>
    public int PreInvoiceNumber { get; init; }

    public IReadOnlyList<InvoicePaymentInput> Payments { get; init; } = [];
    public IReadOnlyList<CreateInvoiceLineInput> Lines { get; init; } = [];
}

/// <summary>Fila resumida de factura para el listado/búsqueda de facturas emitidas.</summary>
public sealed record InvoiceSummaryDto
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Ncf { get; init; } = string.Empty;
    public string ClientName { get; init; } = string.Empty;
    public string ClientTaxId { get; init; } = string.Empty;
    public string Plate { get; init; } = string.Empty;

    /// <summary>0 = contado, 1 = crédito.</summary>
    public int InvoiceKind { get; init; }

    public decimal Total { get; init; }
}

public sealed record InvoicePrintLineDto
{
    /// <summary>Código del producto (columna «Código» de INVREPVENTAS01).</summary>
    public int ProductCode { get; init; }
    public string Description { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public string Unit { get; init; } = string.Empty;
    public decimal UnitPrice { get; init; }
    public decimal DiscountPercent { get; init; }
    public decimal Discount { get; init; }
    public decimal Tax { get; init; }
    public decimal Amount { get; init; }
}

public sealed record InvoicePrintDto
{
    public InvoiceIssuerDto? Company { get; init; }
    public bool IsWorkshop { get; init; }
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Ncf { get; init; } = string.Empty;
    public DateTime? NcfDueDate { get; init; }

    /// <summary>0 = contado, 1 = crédito.</summary>
    public int InvoiceKind { get; init; }

    public string ClientName { get; init; } = string.Empty;
    public string ClientTaxId { get; init; } = string.Empty;
    public string ClientAddress { get; init; } = string.Empty;
    public string SalespersonName { get; init; } = string.Empty;

    public string Plate { get; init; } = string.Empty;
    public string VehicleDescription { get; init; } = string.Empty;
    public decimal Mileage { get; init; }
    public DateTime? NextChangeDate { get; init; }
    public string Comment { get; init; } = string.Empty;

    public decimal Subtotal { get; init; }
    public decimal Discount { get; init; }
    public decimal Tax { get; init; }
    public decimal Total { get; init; }

    public decimal CashAmount { get; init; }
    public decimal CardAmount { get; init; }
    public decimal CheckAmount { get; init; }

    public IReadOnlyList<InvoicePrintLineDto> Lines { get; init; } = [];

    /// <summary>Campos del formato INVREPVENTAS01 (factura 1/2 página con e-NCF); null si la factura no se pudo leer.</summary>
    public InvoicePrintLegacyDto? Legacy { get; init; }
}

/// <summary>
/// INVREPVENTAS01: hora, vencimiento (crédito), «Orden No.» (reffac), teléfono, moneda/tasa, CANCELADO (nulo),
/// gravado/exento, código de seguridad y fecha de firma del e-CF y «Facturado por» (usuario).
/// </summary>
public sealed record InvoicePrintLegacyDto(string Time, DateTime? DueDate, string OrderReference, string ClientPhone,
    string CurrencyName, string CurrencyAbbreviation, decimal ExchangeRate, bool Cancelled, decimal Taxed, decimal Exempt,
    string SecurityCode, DateTime? SignedAt, string UserName);

public sealed record InvoiceIssuerDto(string Name, string TaxId, string Address, string Phone);
