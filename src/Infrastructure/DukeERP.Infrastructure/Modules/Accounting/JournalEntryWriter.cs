using System.Data;
using System.Globalization;
using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Accounting;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Accounting;

public sealed class JournalEntryWriter : IJournalEntryWriter
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public JournalEntryWriter(ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public async Task<Result<string>> ExecuteAsync(
        CreateJournalEntryCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var totalDebitos = command.Lineas.Sum(linea => linea.Debito);
        var totalCreditos = command.Lineas.Sum(linea => linea.Credito);
        var detalleXml = BuildDetalleXml(command, totalDebitos, totalCreditos);

        var parameters = new DynamicParameters();
        parameters.Add("cDetalle_xml", detalleXml.ToString(), DbType.Xml);
        parameters.Add("cproceso", "INSERTAR", DbType.String, size: 15);
        parameters.Add("Numero_entrada", "", DbType.String, ParameterDirection.InputOutput, size: 10);
        parameters.Add("Fecha", command.Fecha, DbType.DateTime);
        parameters.Add("Referencia", command.Referencia, DbType.String, size: 20);
        parameters.Add("Tipo_entrada", command.TipoEntrada, DbType.String, size: 2);
        parameters.Add("Concepto", command.Concepto, DbType.String, size: 100);
        parameters.Add("numero_ncf", command.NumeroNcf ?? "", DbType.String, size: 19);
        parameters.Add("Concepto2", command.Concepto2 ?? "", DbType.String, size: 100);
        parameters.Add("Concepto3", command.Concepto3 ?? "", DbType.String, size: 100);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var storedProcedure = new CommandDefinition(
            "dbo.pa_con_registros",
            parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        var resultRows = (await connection.QueryAsync<LegacyProcResult>(storedProcedure)).ToList();
        var result = resultRows.FirstOrDefault();
        var numeroEntrada = result?.Retorno?.Trim();

        if (!string.IsNullOrWhiteSpace(numeroEntrada))
        {
            return Result<string>.Success(numeroEntrada);
        }

        var mensaje = string.IsNullOrWhiteSpace(result?.CErrorMessage)
            ? "No se pudo registrar el asiento contable."
            : result!.CErrorMessage!;

        return Result<string>.Failure(Error.Failure("Accounting.JournalEntryWriteFailed", mensaje));
    }

    private static XElement BuildDetalleXml(CreateJournalEntryCommand command, decimal totalDebitos, decimal totalCreditos)
    {
        var encabezado = new XElement(
            "Encabezado",
            new XElement("Codusu", command.CodigoUsuario),
            new XElement("Retorno", 1),
            new XElement("Totdeb", totalDebitos.ToString("0.00", CultureInfo.InvariantCulture)),
            new XElement("Totcre", totalCreditos.ToString("0.00", CultureInfo.InvariantCulture)));

        foreach (var linea in command.Lineas)
        {
            encabezado.Add(new XElement(
                "Detalle",
                new XElement("Codcue", linea.Cuenta),
                new XElement("Mondeb", linea.Debito.ToString("0.00", CultureInfo.InvariantCulture)),
                new XElement("Moncre", linea.Credito.ToString("0.00", CultureInfo.InvariantCulture)),
                new XElement("Orden", linea.Orden)));
        }

        return encabezado;
    }
}
