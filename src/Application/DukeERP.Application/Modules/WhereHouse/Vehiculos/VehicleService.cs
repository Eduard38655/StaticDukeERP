using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.PreInvoices;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.WhereHouse.Vehiculos;

public sealed record VehicleServiceProduct(int ProductCode, string Description, decimal Quantity, decimal Price);

/// <summary>Servicio = factura activa con la placa del vehículo (invdbfventas.numpla = vehdbfvehiculos.plaveh).</summary>
public sealed record VehicleServiceRecord(string Invoice, DateTime Date, decimal Total, decimal NextChangeMileage, DateTime? NextChangeDate,
    string VehicleDescription, IReadOnlyList<VehicleServiceProduct> Products);

public sealed record VehicleHistory(int VehicleId, string Plate, string Description, string Customer, int ServiceCount,
    IReadOnlyList<VehicleServiceRecord> Services);

/// <summary>Producto usado en vehículos de un modelo y año (view_veh_historial_Uso agrupada por producto).</summary>
public sealed record ModelUsageRow(int ProductCode, string Description, int DepartmentCode, string Department, int Uses, decimal Stock);

/// <summary>Último servicio registrado de un vehículo activo, leído para calcular su alerta.</summary>
public sealed record LastVehicleService(int VehicleId, string Plate, string Vehicle, int CustomerId, string Customer, string Phone,
    int VehicleTimeCode, string LastInvoice, DateTime LastServiceDate, decimal NextChangeMileage, DateTime? NextChangeDate);

public sealed record ChangeCycle(int Code, string Description, int Kilometers, int Months);

public enum MaintenanceAlertCriterion
{
    /// <summary>Fecha del próximo cambio guardada en la última factura (invdbfventas.tiecam). Confirmada.</summary>
    FechaRegistrada = 0,

    /// <summary>Último servicio + «Tiempo» del vehículo (código 1..6 → 1, 2, 3, 6, 8, 10 meses; 30 días por mes). Confirmada (pre-factura).</summary>
    TiempoVehiculo = 1,

    /// <summary>Último servicio + meses del ciclo de cambio elegido (vehdbfcambios.tiecam). Inferida.</summary>
    CicloCambio = 2,
}

public sealed record MaintenanceAlert(int VehicleId, string Plate, string Vehicle, int CustomerId, string Customer, string Phone,
    string LastInvoice, DateTime LastServiceDate, decimal NextChangeMileage, DateTime DueDate, int DaysRemaining, string Status,
    MaintenanceAlertCriterion Criterion, string CriterionDetail);

public sealed record MaintenanceAlertQuery(int DaysAhead, int OverdueDays, int? CycleId, string? Search, int Page, int PageSize);

public sealed record MaintenanceAlertPage(DateOnly Today, int DaysAhead, int OverdueDays, ChangeCycle? Cycle, int Overdue, int Upcoming,
    PagedResult<MaintenanceAlert> Alerts);

public interface IVehicleServiceStore
{
    Task<(LastVehicleService? Vehicle, int Matches)> GetVehicleAsync(int vehicleId, CancellationToken cancellationToken = default);

    Task<(int Total, IReadOnlyList<VehicleServiceRecord> Services)> GetServicesAsync(string plate, int maximum, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ModelUsageRow>> GetModelUsageAsync(int modelId, int year, int? departmentId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChangeCycle>> GetCyclesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LastVehicleService>> GetLastServicesAsync(DateTime since, string? search, CancellationToken cancellationToken = default);
}

public interface IVehicleServices
{
    Task<Result<VehicleHistory>> GetHistoryAsync(int vehicleId, int maximum, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<ModelUsageRow>>> GetModelUsageAsync(int modelId, int year, int? departmentId, CancellationToken cancellationToken = default);

    Task<Result<MaintenanceAlertPage>> GetAlertsAsync(MaintenanceAlertQuery query, DateOnly today, CancellationToken cancellationToken = default);
}

/// <summary>SPEC 15: historial de uso por vehículo y por modelo/año, y alertas de cambio de aceite según ciclos.</summary>
public sealed class VehicleServices(IVehicleServiceStore store) : IVehicleServices
{
    public async Task<Result<VehicleHistory>> GetHistoryAsync(int vehicleId, int maximum, CancellationToken cancellationToken = default)
    {
        if (vehicleId <= 0) return Result<VehicleHistory>.Failure(VehiculoErrors.NotFound(vehicleId));
        var (vehicle, matches) = await store.GetVehicleAsync(vehicleId, cancellationToken);
        if (vehicle is null || matches == 0) return Result<VehicleHistory>.Failure(VehiculoErrors.NotFound(vehicleId));
        if (matches > 1)
            return Result<VehicleHistory>.Failure(Error.Conflict("Vehiculos.AmbiguousIdentity", "El código de vehículo está repetido."));
        var (total, services) = await store.GetServicesAsync(vehicle.Plate, Math.Clamp(maximum, 1, 200), cancellationToken);
        return Result<VehicleHistory>.Success(new VehicleHistory(vehicle.VehicleId, vehicle.Plate, vehicle.Vehicle, vehicle.Customer, total, services));
    }

    public async Task<Result<IReadOnlyList<ModelUsageRow>>> GetModelUsageAsync(int modelId, int year, int? departmentId,
        CancellationToken cancellationToken = default)
    {
        if (modelId <= 0 || year is < 1900 or > 2100 || departmentId is <= 0)
            return Result<IReadOnlyList<ModelUsageRow>>.Failure(Error.Validation("Vehiculos.InvalidFilter", "Indique un modelo y un año válidos."));
        return Result<IReadOnlyList<ModelUsageRow>>.Success(await store.GetModelUsageAsync(modelId, year, departmentId, cancellationToken));
    }

    public async Task<Result<MaintenanceAlertPage>> GetAlertsAsync(MaintenanceAlertQuery query, DateOnly today, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.DaysAhead is < 0 or > 365 || query.OverdueDays is < 0 or > 730 || query.Search?.Trim().Length > 40)
        {
            return Result<MaintenanceAlertPage>.Failure(Error.Validation("Vehiculos.InvalidFilter",
                "Los días de anticipación (0–365), de atraso (0–730) o la búsqueda no son válidos."));
        }

        var cycles = await store.GetCyclesAsync(cancellationToken);
        ChangeCycle? cycle = null;
        if (query.CycleId is { } cycleId)
        {
            cycle = cycles.FirstOrDefault(item => item.Code == cycleId);
            if (cycle is null) return Result<MaintenanceAlertPage>.Failure(Error.NotFound("Vehiculos.CycleNotFound", "El ciclo de cambio no existe o está anulado."));
        }
        else
        {
            cycle = cycles.Where(item => item.Months > 0).OrderBy(item => item.Code).FirstOrDefault();
        }

        // El ciclo más largo del legacy es 10 meses: basta con leer los servicios de ese lapso más la ventana de atraso.
        var since = today.AddDays(-(query.OverdueDays + 31 * Math.Max(10, cycle?.Months ?? 0) + 31)).ToDateTime(TimeOnly.MinValue);
        var services = await store.GetLastServicesAsync(since, string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(), cancellationToken);
        var alerts = services.Select(service => Evaluate(service, cycle, today))
            .Where(alert => alert is not null && alert.DaysRemaining <= query.DaysAhead && alert.DaysRemaining >= -query.OverdueDays)
            .Select(alert => alert!)
            .OrderBy(alert => alert.DueDate).ThenBy(alert => alert.Plate, StringComparer.Ordinal).ToArray();
        var page = Math.Max(query.Page, 1);
        var size = Math.Clamp(query.PageSize, 1, 100);
        var items = alerts.Skip((page - 1) * size).Take(size).ToArray();
        var totalPages = alerts.Length == 0 ? 0 : (int)Math.Ceiling(alerts.Length / (double)size);
        return Result<MaintenanceAlertPage>.Success(new MaintenanceAlertPage(today, query.DaysAhead, query.OverdueDays, cycle,
            alerts.Count(alert => alert.DaysRemaining < 0), alerts.Count(alert => alert.DaysRemaining >= 0),
            new PagedResult<MaintenanceAlert>(items, page, size, alerts.Length, totalPages)));
    }

    /// <summary>Calcula la fecha del próximo cambio y el criterio que la produjo; null si no hay ningún criterio aplicable.</summary>
    public static MaintenanceAlert? Evaluate(LastVehicleService service, ChangeCycle? cycle, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(service);
        var last = service.LastServiceDate.Date;
        DateTime due;
        MaintenanceAlertCriterion criterion;
        string detail;
        if (service.NextChangeDate is { } registered && registered.Year > 1900 && registered.Date >= last)
        {
            due = registered.Date;
            criterion = MaintenanceAlertCriterion.FechaRegistrada;
            detail = $"Próximo cambio registrado en la factura {service.LastInvoice}.";
        }
        else if (OilChangeSchedule.IsValidTimeCode(service.VehicleTimeCode))
        {
            var months = OilChangeSchedule.TimeMonths[service.VehicleTimeCode - 1];
            due = OilChangeSchedule.NextChangeDate(last, service.VehicleTimeCode);
            criterion = MaintenanceAlertCriterion.TiempoVehiculo;
            detail = $"Último servicio + {months} {(months == 1 ? "mes" : "meses")} (tiempo configurado en el vehículo, 30 días por mes).";
        }
        else if (cycle is { Months: > 0 })
        {
            due = last.AddDays(30 * cycle.Months);
            criterion = MaintenanceAlertCriterion.CicloCambio;
            detail = $"Último servicio + {cycle.Months} meses del ciclo «{cycle.Description.Trim()}» (inferido).";
        }
        else
        {
            return null;
        }

        var days = DateOnly.FromDateTime(due).DayNumber - today.DayNumber;
        return new MaintenanceAlert(service.VehicleId, service.Plate, service.Vehicle, service.CustomerId, service.Customer, service.Phone,
            service.LastInvoice, last, service.NextChangeMileage, due, days, days < 0 ? "Vencido" : "Próximo", criterion, detail);
    }
}
