namespace DukeERP.Application.Modules.PreInvoices;

/// <summary>
/// Filtros del historial de facturas (F5 en Prefactura). Se exige al menos uno: sin placa,
/// cliente ni modelo no se consulta nada, igual que la pantalla legacy.
/// </summary>
public sealed record PreInvoiceHistoryQuery
{
    public string? Plate { get; init; }
    public string? Client { get; init; }
    public string? Model { get; init; }
    public int? Year { get; init; }

    public bool HasFilters =>
        !string.IsNullOrWhiteSpace(Plate) ||
        !string.IsNullOrWhiteSpace(Client) ||
        !string.IsNullOrWhiteSpace(Model);
}

public sealed record PreInvoiceHistorySummaryDto
{
    public string InvoiceNumber { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Ncf { get; init; } = string.Empty;
    public int ClientId { get; init; }
    public string ClientName { get; init; } = string.Empty;
    public string Plate { get; init; } = string.Empty;
    public string VehicleDescription { get; init; } = string.Empty;
    public decimal Mileage { get; init; }
    public decimal Total { get; init; }
}

public sealed record PreInvoiceHistoryDto
{
    public string InvoiceNumber { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public string Ncf { get; init; } = string.Empty;
    public int ClientId { get; init; }
    public string ClientName { get; init; } = string.Empty;
    public string Plate { get; init; } = string.Empty;
    public string VehicleDescription { get; init; } = string.Empty;
    public decimal Mileage { get; init; }
    public DateTime? NextChangeDate { get; init; }
    public string Comment { get; init; } = string.Empty;
    public decimal Subtotal { get; init; }
    public decimal Discount { get; init; }
    public decimal Tax { get; init; }
    public decimal Total { get; init; }
    public IReadOnlyList<int> EmployeeIds { get; init; } = [];
    public PreInvoiceVehicleSheetDto? Vehicle { get; init; }
    public IReadOnlyList<PreInvoiceHistoryLineDto> Lines { get; init; } = [];
    public IReadOnlyList<PreInvoiceRequirementDto> Requirements { get; init; } = [];
}

/// <summary>Ficha técnica del vehículo de la factura, resuelto por placa en <c>vehdbfvehiculos</c>.</summary>
public sealed record PreInvoiceVehicleSheetDto
{
    public int VehicleId { get; init; }
    public string Plate { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public int ModelId { get; init; }
    public string Make { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
    public string Color { get; init; } = string.Empty;
    public int Year { get; init; }
    public int ChangeEvery { get; init; }
    public int ChangeMonths { get; init; }
    public int ClientId { get; init; }
    public string ClientName { get; init; } = string.Empty;
    public bool IsActive { get; init; }
}

public sealed record PreInvoiceHistoryLineDto
{
    public int Order { get; init; }
    public int ProductId { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal DiscountPercent { get; init; }
    public decimal Amount { get; init; }
}

/// <summary>Requerimiento (aceite, filtros...) configurado en <c>vehdbfaceites</c> para el modelo y año del vehículo.</summary>
public sealed record PreInvoiceRequirementDto
{
    public int ProductId { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Department { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal Stock { get; init; }
}
