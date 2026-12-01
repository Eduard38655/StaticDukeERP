namespace DukeERP.Application.Modules.PreInvoices;

public sealed record PreInvoiceEmployeeDto(int Code, string Name);

public sealed record CreatePreInvoiceCommand
{
    public int VehicleId { get; init; }

    /// <summary>KMS / MILLAS: lectura actual del odómetro (invdbfprefactura.kms_anterior).</summary>
    public decimal CurrentMileage { get; init; }

    /// <summary>Código de «Cambios cada» (ver <see cref="OilChangeSchedule.IntervalKms"/>).</summary>
    public int ChangeIntervalCode { get; init; }

    /// <summary>Código de «Tiempo» (ver <see cref="OilChangeSchedule.TimeMonths"/>).</summary>
    public int ChangeTimeCode { get; init; }

    /// <summary>Fecha del próximo cambio seleccionada manualmente; si es nula se calcula desde la fecha de la pre-factura.</summary>
    public DateTime? NextChangeDate { get; init; }

    public string ServiceBay { get; init; } = string.Empty;
    public IReadOnlyList<int> EmployeeIds { get; init; } = [];
    public string Comment { get; init; } = string.Empty;
    public bool PrintSticker { get; init; }
    public IReadOnlyList<CreatePreInvoiceLineCommand> Lines { get; init; } = [];
}

public sealed record CreatePreInvoiceLineCommand
{
    public int ProductId { get; init; }
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal DiscountPercent { get; init; }
}

public sealed record PreInvoiceDto
{
    public int Number { get; init; }
    public int VehicleId { get; init; }
    public DateTime Date { get; init; }
    public int ClientId { get; init; }
    public string ClientName { get; init; } = string.Empty;
    public string Plate { get; init; } = string.Empty;
    public string VehicleDescription { get; init; } = string.Empty;
    public string ServiceBay { get; init; } = string.Empty;
    public decimal CurrentMileage { get; init; }
    public decimal NextChangeMileage { get; init; }
    public DateTime? NextChangeDate { get; init; }

    /// <summary>Código de «Cambios cada» deducido de kmscam − kms_anterior; 0 si no corresponde a la lista.</summary>
    public int ChangeIntervalCode { get; init; }

    /// <summary>Código de «Tiempo» deducido de tiecam − fecfac; 0 si no corresponde a la lista.</summary>
    public int ChangeTimeCode { get; init; }

    public string Comment { get; init; } = string.Empty;
    public decimal Subtotal { get; init; }
    public decimal Discount { get; init; }
    public decimal Tax { get; init; }
    public decimal Total { get; init; }
    public bool PrintSticker { get; init; }
    public bool IsEditable { get; init; }
    public bool CanInvoice { get; init; } = true;
    public string Status { get; init; } = "open";
    public string InvoiceNumber { get; init; } = string.Empty;
    public IReadOnlyList<int> EmployeeIds { get; init; } = [];
    public IReadOnlyList<PreInvoiceLineDto> Lines { get; init; } = [];
}

public sealed record PreInvoiceLineDto
{
    public int Order { get; init; }
    public int ProductId { get; init; }
    public string Description { get; init; } = string.Empty;
    public int UnitId { get; init; }
    public string Unit { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal DiscountPercent { get; init; }
    public decimal Discount { get; init; }
    public decimal Tax { get; init; }
    public decimal Amount { get; init; }
}

public sealed record PreInvoiceSummaryDto
{
    public int Number { get; init; }
    public DateTime Date { get; init; }
    public string Plate { get; init; } = string.Empty;
    public string VehicleDescription { get; init; } = string.Empty;
    public string ClientName { get; init; } = string.Empty;
    public decimal Total { get; init; }
    public bool IsEditable { get; init; }
    public bool CanInvoice { get; init; } = true;
    public string Status { get; init; } = "open";
    public string InvoiceNumber { get; init; } = string.Empty;
}
