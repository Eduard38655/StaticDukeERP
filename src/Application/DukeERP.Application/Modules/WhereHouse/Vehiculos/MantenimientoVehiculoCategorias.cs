namespace DukeERP.Application.Modules.WhereHouse.Vehiculos;

/// <summary>
/// Las tres pantallas legacy comparten dbo.vehdbfaceites y se distinguen por el departamento del producto
/// (mismo criterio que MantenimientoVehiculoQueries): 1 aceite (121 vehmanaceites), 2 filtro de aceite
/// (123 vehmanfiltroACEITE) y 3, 4, 5, 21, 22, 26, 27, 29 filtro de aire (122 vehmanfiltroaire).
/// </summary>
public static class MantenimientoVehiculoCategorias
{
    public const string Aceite = "aceite";
    public const string FiltroAceite = "filtro-aceite";
    public const string FiltroAire = "filtros";

    private static readonly int[] DepartamentosFiltroAire = [3, 4, 5, 21, 22, 26, 27, 29];

    public static string? DesdeDepartamento(int departamento) => departamento switch
    {
        1 => Aceite,
        2 => FiltroAceite,
        _ when DepartamentosFiltroAire.Contains(departamento) => FiltroAire,
        _ => null
    };

    public static bool Pertenece(string categoria, int departamento) =>
        string.Equals(DesdeDepartamento(departamento), categoria, StringComparison.Ordinal);
}
