using System.Globalization;
using DukeERP.Application.Modules.PreInvoices;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

/// <summary>
/// Fija las listas «Cambios cada» / «Tiempo» de la Pre Factura legacy contra filas reales de
/// invdbfprefactura (kms_anterior → kmscam, fecfac → tiecam) y el código guardado en el vehículo.
/// </summary>
public sealed class OilChangeScheduleTests
{
    [Theory]
    [InlineData(123100, 11, 133100)] // AA28107 #59001: +10000
    [InlineData(146650, 6, 151650)]  // AA28107 #69273 (vehículo kmscam = 6): +5000
    [InlineData(138800, 3, 141800)]  // G434724 #58997 (vehículo kmscam = 3): +3000
    [InlineData(220200, 9, 228200)]  // P830447 #58999 (vehículo kmscam = 9): +8000
    [InlineData(0, 3, 0)]            // Sin lectura el legacy guarda kmscam = 0.
    public void NextChangeMileageMatchesLegacy(decimal current, int code, decimal expected) =>
        Assert.Equal(expected, OilChangeSchedule.NextChangeMileage(current, code));

    [Theory]
    [InlineData("2026-07-21", 2, "2026-09-19")] // AA28107 (vehículo tiecam = 2): 60 días
    [InlineData("2026-01-10", 3, "2026-04-10")] // G434724 (vehículo tiecam = 3): 90 días
    [InlineData("2026-01-10", 4, "2026-07-09")] // P830447 (vehículo tiecam = 4): 180 días
    [InlineData("2026-04-18", 6, "2027-02-12")] // LEANDRO (vehículo tiecam = 6): 300 días
    public void NextChangeDateMatchesLegacy(string baseDate, int code, string expected) =>
        Assert.Equal(
            DateTime.Parse(expected, CultureInfo.InvariantCulture),
            OilChangeSchedule.NextChangeDate(DateTime.Parse(baseDate, CultureInfo.InvariantCulture), code));

    [Fact]
    public void CodesAreRecoveredFromStoredValues()
    {
        Assert.Equal(6, OilChangeSchedule.IntervalCodeFor(5000));
        Assert.Equal(0, OilChangeSchedule.IntervalCodeFor(4321));
        Assert.Equal(4, OilChangeSchedule.TimeCodeFor(180));
        Assert.Equal(0, OilChangeSchedule.TimeCodeFor(306));
        Assert.False(OilChangeSchedule.IsValidIntervalCode(12));
        Assert.False(OilChangeSchedule.IsValidTimeCode(7));
    }
}
