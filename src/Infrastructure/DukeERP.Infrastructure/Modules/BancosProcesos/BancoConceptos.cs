using System.Data.Common;
using Dapper;

namespace DukeERP.Infrastructure.Modules.BancosProcesos;

/// <summary>
/// Conceptos impresos en el cheque (dbo.bandbfchequesConceptos). Evidencia: 2,185 cheques con 1 a 3 líneas
/// (orden 1..3), conceptos de hasta 100 caracteres y monto siempre 0. No existe procedimiento; el legacy las
/// escribe desde el cliente.
/// </summary>
public static class BancoConceptos
{
    public const int MaximoLineas = 3;
    public const int LargoLinea = 100;

    public static IReadOnlyList<string> Partir(string? concepto) => Partir([concepto ?? string.Empty]);

    public static IReadOnlyList<string> Partir(IEnumerable<string> conceptos)
    {
        var lineas = new List<string>();
        foreach (var texto in conceptos.SelectMany(c => (c ?? string.Empty).Split('\n')).Select(c => c.Trim()).Where(c => c.Length > 0))
        {
            var resto = texto;
            while (resto.Length > 0 && lineas.Count < MaximoLineas)
            {
                if (resto.Length <= LargoLinea)
                {
                    lineas.Add(resto);
                    break;
                }

                var corte = resto.LastIndexOf(' ', LargoLinea);
                if (corte <= 0) corte = LargoLinea;
                lineas.Add(resto[..corte].Trim());
                resto = resto[corte..].Trim();
            }

            if (lineas.Count >= MaximoLineas) break;
        }

        return lineas;
    }

    public static async Task InsertarAsync(
        DbConnection connection,
        DbTransaction transaction,
        int registroBanco,
        IReadOnlyList<string> lineas,
        string numeroSolicitud,
        DateTime fecha,
        CancellationToken cancellationToken)
    {
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM dbo.bandbfchequesConceptos WHERE numreg = @Registro;",
            new { Registro = registroBanco }, transaction, cancellationToken: cancellationToken));
        var orden = 1;
        foreach (var linea in lineas)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO dbo.bandbfchequesConceptos (numero, numreg, orden, fecha, concepto, monto, numsol)
                SELECT ISNULL(MAX(numero), 0) + 1, @Registro, @Orden, @Fecha, @Concepto, 0, @Solicitud
                  FROM dbo.bandbfchequesConceptos;
                """,
                new { Registro = registroBanco, Orden = orden++, Fecha = fecha.Date, Concepto = linea, Solicitud = (numeroSolicitud ?? string.Empty).Trim() },
                transaction, cancellationToken: cancellationToken));
        }
    }
}
