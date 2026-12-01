using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.NCF;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.NCF;

/// <summary>
/// 825/826/827 (generación), 875/876/877 (consulta), 850/852/853 (reporte/TXT) y 851 (notas de crédito).
/// El guardado llama pa_ncf_606/607/608 tal cual con el XML que esperan (Encabezado + Detalle); estos SP calculan
/// numreg = MAX+1 sin bloqueo, por lo que la llamada se serializa con un bloqueo de aplicación de sesión.
/// </summary>
public sealed class FiscalPeriodStore(ISqlConnectionFactory connectionFactory) : IFiscalPeriodStore
{
    public async Task<FiscalCompany> GetCompanyAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var row = (await connection.QueryAsync(new CommandDefinition("""
            SELECT TOP (1) RTRIM(rncemp) AS Rnc, RTRIM(nomemp) AS Name
            FROM Duke_Comun.dbo.invdbfempresas WHERE codemp = 1 AND nulo = 0;
            """, cancellationToken: cancellationToken))).Cast<IDictionary<string, object>>().FirstOrDefault();
        return row is null ? new FiscalCompany("", "") : new FiscalCompany(Text(row["Rnc"]), Text(row["Name"]));
    }

    public async Task<IReadOnlyList<FiscalRow>> ReadSourceAsync(int format, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        var sql = format switch
        {
            606 => FiscalGenerationSql.Sql606,
            607 => FiscalGenerationSql.Sql607,
            608 => FiscalGenerationSql.Sql608,
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync(new CommandDefinition(sql, new
        {
            Desde = from.ToDateTime(TimeOnly.MinValue), Hasta = to.ToDateTime(TimeOnly.MinValue)
        }, commandTimeout: 120, cancellationToken: cancellationToken));
        return rows.Cast<IDictionary<string, object>>().Select(ToRow).ToArray();
    }

    public async Task<IReadOnlyList<StoredFiscalHeader>> GetStoredHeadersAsync(int format, string period, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await HeadersAsync(connection, format, period, cancellationToken);
    }

    public async Task<IReadOnlyList<FiscalRow>> ReadStoredAsync(int format, int numreg, CancellationToken cancellationToken = default)
    {
        var table = format switch { 606 => "ncfdbfdet606", 607 => "ncfdbfdet607", 608 => "ncfdbfdet608", _ => throw new ArgumentOutOfRangeException(nameof(format)) };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync(new CommandDefinition($"SELECT * FROM dbo.{table} WHERE numreg = @Numreg ORDER BY ordreg;",
            new { Numreg = numreg }, commandTimeout: 60, cancellationToken: cancellationToken));
        return rows.Cast<IDictionary<string, object>>().Select(ToRow).ToArray();
    }

    public async Task<Result<int>> SaveAsync(int format, string period, FiscalCompany company, IReadOnlyList<FiscalRow> rows, int user,
        Func<IReadOnlyList<StoredFiscalHeader>, Result<int>> decide, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(decide);
        var resource = $"DukeERP:ncfdbf{format}:write";
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await SqlApplicationLock.AcquireSessionAsync(connection, resource, cancellationToken);
        try
        {
            var decision = decide(await HeadersAsync(connection, format, period, cancellationToken));
            if (decision.IsFailure) return decision;
            var xml = BuildXml(format, period, company, rows, user, decision.Value);
            var result = (await connection.QueryAsync(new CommandDefinition($"dbo.pa_ncf_{format}",
                new { cDetalle_xml = xml.ToString(SaveOptions.DisableFormatting) }, commandType: CommandType.StoredProcedure,
                commandTimeout: 300, cancellationToken: cancellationToken))).Cast<IDictionary<string, object>>().ToArray();
            if (result.Length == 1 && !result[0].ContainsKey("cErrorMessage")
                && int.TryParse(Text(result[0]["Retorno"]), NumberStyles.Integer, CultureInfo.InvariantCulture, out var numreg) && numreg > 0)
            {
                return Result<int>.Success(numreg);
            }

            var message = result.Select(row => row.TryGetValue("cErrorMessage", out var error) ? Text(error) : "")
                .FirstOrDefault(text => text.Length > 0);
            return Result<int>.Failure(Error.Failure("Fiscal.GenerationFailed", message ?? $"El procedimiento del {format} no confirmó el guardado."));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, resource, CancellationToken.None);
        }
    }

    public async Task<IReadOnlyList<CreditNoteRow>> GetCreditNotesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        // View_ncf_Creditos: devoluciones (tipcre=1) y notas de crédito CxC (tipcre=2) con NCF; solo existe en duke.
        const string sql = """
            SELECT fecreg AS Date, RTRIM(numreg) AS Number, RTRIM(numfac) AS Invoice, RTRIM(nomcli) AS Customer, RTRIM(rnccli) AS Rnc,
                RTRIM(ncfreg) AS Ncf, RTRIM(ncffac) AS ModifiedNcf,
                ROUND(totimp * CASE WHEN ISNULL(tasa, 0) = 0 THEN 1 ELSE tasa END, 2) AS Amount,
                ROUND(totitb * CASE WHEN ISNULL(tasa, 0) = 0 THEN 1 ELSE tasa END, 2) AS Itbis,
                ROUND(totreg * CASE WHEN ISNULL(tasa, 0) = 0 THEN 1 ELSE tasa END, 2) AS Total, tipcre AS Kind
            FROM dbo.View_ncf_Creditos
            WHERE fecreg >= @From AND fecreg < @ToExclusive
            ORDER BY fecreg, ncfreg;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync(new CommandDefinition(sql, new
        {
            From = from.ToDateTime(TimeOnly.MinValue), ToExclusive = to.AddDays(1).ToDateTime(TimeOnly.MinValue)
        }, commandTimeout: 60, cancellationToken: cancellationToken));
        return rows.Cast<IDictionary<string, object>>().Select(row => new CreditNoteRow(
            Convert.ToDateTime(row["Date"], CultureInfo.InvariantCulture), Text(row["Number"]), Text(row["Invoice"]), Text(row["Customer"]),
            Text(row["Rnc"]), Text(row["Ncf"]), Text(row["ModifiedNcf"]), Dec(row["Amount"]), Dec(row["Itbis"]), Dec(row["Total"]),
            row["Kind"] is null or DBNull ? 0 : Convert.ToInt32(row["Kind"], CultureInfo.InvariantCulture))).ToArray();
    }

    /// <summary>XML de pa_ncf_60x: elementos con la primera letra en mayúscula y el resto en minúscula (p. ej. Tipo_ingreso, Codtip).</summary>
    internal static XElement BuildXml(int format, string period, FiscalCompany company, IReadOnlyList<FiscalRow> rows, int user, int numreg)
    {
        var header = new XElement("Encabezado",
            new XElement("Numreg", numreg),
            new XElement("Proceso", numreg == 0 ? "INSERTAR" : "MODIFICAR"),
            new XElement("Rncemp", company.Rnc),
            new XElement("Fecreg", DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new XElement("Perenv", period),
            new XElement("Canreg", rows.Count),
            new XElement("Nomemp", company.Name),
            new XElement("Totreg", Amount(rows.Sum(row => FiscalPeriodServiceAccess.Dec(row, "monfac")))),
            new XElement("Totitb", Amount(rows.Sum(row => FiscalPeriodServiceAccess.Dec(row, "monitb")))),
            new XElement("Codusu", user));
        if (format == 606)
        {
            header.Add(new XElement("Totretitb", Amount(rows.Sum(row => FiscalPeriodServiceAccess.Dec(row, "itbret")))),
                new XElement("Totretisr", Amount(rows.Sum(row => FiscalPeriodServiceAccess.Dec(row, "isrret")))));
        }

        foreach (var row in rows)
        {
            header.Add(new XElement("Detalle", row.Where(pair => !pair.Key.Equals("numreg", StringComparison.OrdinalIgnoreCase))
                .Select(pair => new XElement(ElementName(pair.Key), XmlValue(pair.Value)))));
        }

        return header;
    }

    internal static string ElementName(string column) =>
        column.Length == 0 ? column : char.ToUpperInvariant(column[0]) + column[1..].ToLowerInvariant();

    private static string XmlValue(object? value) => value switch
    {
        null or DBNull => "",
        bool flag => flag ? "1" : "0",
        DateTime date => date.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
        // Sin ceros sobrantes: columnas legacy numeric (p. ej. tipreg = 1.00) alimentan nodos que pa_ncf_606 lee como Int.
        decimal number => number.ToString("0.############################", CultureInfo.InvariantCulture),
        double number => number.ToString(CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim() ?? ""
    };

    private static string Amount(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static async Task<IReadOnlyList<StoredFiscalHeader>> HeadersAsync(DbConnection connection, int format, string period, CancellationToken cancellationToken)
    {
        var sql = format switch
        {
            606 => "SELECT numreg, fecreg, RTRIM(perenv) AS perenv, canreg, totreg, totitb, codusu FROM dbo.ncfdbf606 WHERE RTRIM(perenv) = @Period;",
            607 => "SELECT numreg, fecreg, RTRIM(perenv) AS perenv, canreg, totreg, totitb, codusu FROM dbo.ncfdbf607 WHERE RTRIM(perenv) = @Period;",
            608 => "SELECT numreg, fecreg, RTRIM(perenv) AS perenv, canreg, CAST(0 AS numeric(18,2)) AS totreg, CAST(0 AS numeric(18,2)) AS totitb, codusu FROM dbo.ncfdbf608 WHERE RTRIM(perenv) = @Period;",
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        var rows = await connection.QueryAsync(new CommandDefinition(sql, new { Period = period }, cancellationToken: cancellationToken));
        return rows.Cast<IDictionary<string, object>>().Select(row => new StoredFiscalHeader(
            Convert.ToInt32(row["numreg"], CultureInfo.InvariantCulture), Convert.ToDateTime(row["fecreg"], CultureInfo.InvariantCulture),
            Text(row["perenv"]), Convert.ToInt32(row["canreg"], CultureInfo.InvariantCulture), Dec(row["totreg"]), Dec(row["totitb"]),
            Convert.ToInt32(row["codusu"], CultureInfo.InvariantCulture))).ToArray();
    }

    private static FiscalRow ToRow(IDictionary<string, object> source)
    {
        var row = new FiscalRow();
        foreach (var pair in source)
        {
            row[pair.Key.ToLowerInvariant()] = pair.Value is DBNull ? null : pair.Value is string text ? text.TrimEnd() : pair.Value;
        }

        return row;
    }

    private static string Text(object? value) => value is null or DBNull ? "" : Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim() ?? "";
    private static decimal Dec(object? value) => value is null or DBNull ? 0m : Convert.ToDecimal(value, CultureInfo.InvariantCulture);
}

internal static class FiscalPeriodServiceAccess
{
    public static decimal Dec(FiscalRow row, string key) =>
        row.TryGetValue(key, out var value) && value is not null and not DBNull ? Convert.ToDecimal(value, CultureInfo.InvariantCulture) : 0m;
}
