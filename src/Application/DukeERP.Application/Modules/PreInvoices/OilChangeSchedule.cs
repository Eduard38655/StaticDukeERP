namespace DukeERP.Application.Modules.PreInvoices;

/// <summary>
/// Listas «Cambios cada» y «Tiempo» de la pantalla legacy de Pre Factura. El legacy guarda en
/// <c>vehdbfvehiculos.kmscam</c>/<c>tiecam</c> el código (posición 1..n en la lista), no los km ni los meses;
/// en <c>invdbfprefactura</c> guarda <c>kms_anterior</c> = KMS/MILLAS, <c>kmscam</c> = KMS + intervalo y
/// <c>tiecam</c> = fecha + días (30 por mes).
/// </summary>
public static class OilChangeSchedule
{
    public static readonly IReadOnlyList<int> IntervalKms =
        [2000, 2500, 3000, 3500, 4000, 5000, 6000, 7000, 8000, 9000, 10000];

    public static readonly IReadOnlyList<int> TimeMonths = [1, 2, 3, 6, 8, 10];

    public static bool IsValidIntervalCode(int code) => code >= 1 && code <= IntervalKms.Count;

    public static bool IsValidTimeCode(int code) => code >= 1 && code <= TimeMonths.Count;

    /// <summary>Km del próximo cambio (kmscam); 0 si no hay lectura, igual que el legacy.</summary>
    public static decimal NextChangeMileage(decimal currentMileage, int intervalCode) =>
        currentMileage > 0 && IsValidIntervalCode(intervalCode) ? currentMileage + IntervalKms[intervalCode - 1] : 0m;

    /// <summary>Fecha del próximo cambio (tiecam): fecha del documento + 30 días por mes.</summary>
    public static DateTime NextChangeDate(DateTime baseDate, int timeCode) =>
        baseDate.Date.AddDays(30 * TimeMonths[timeCode - 1]);

    /// <summary>Código de «Cambios cada» para un intervalo en km; 0 si no está en la lista.</summary>
    public static int IntervalCodeFor(decimal intervalKm)
    {
        for (var index = 0; index < IntervalKms.Count; index++)
        {
            if (IntervalKms[index] == intervalKm) return index + 1;
        }

        return 0;
    }

    /// <summary>Código de «Tiempo» para una diferencia en días; 0 si no está en la lista.</summary>
    public static int TimeCodeFor(int days)
    {
        for (var index = 0; index < TimeMonths.Count; index++)
        {
            if (TimeMonths[index] * 30 == days) return index + 1;
        }

        return 0;
    }
}
