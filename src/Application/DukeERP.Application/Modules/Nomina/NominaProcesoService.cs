using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Nomina;

/// <summary>525 crear/modificar y 528 cierre: orquesta insumos → cálculo puro → procedimientos legacy.</summary>
public sealed class NominaProcesoService(INominaStore store, INominaCatalogos catalogos)
{
    public async Task<Result<NominaCalculada>> CalcularAsync(CalcularNominaRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.FechaInicial.Date > request.FechaFinal.Date)
        {
            return Result<NominaCalculada>.Failure(NominaErrors.PeriodoInvalido);
        }

        if (!NominaCalculator.TipoPagoValido(request.TipoPago))
        {
            return Result<NominaCalculada>.Failure(NominaErrors.TipoPagoInvalido);
        }

        var datos = await store.CargarDatosCalculoAsync(request, cancellationToken);
        return NominaCalculator.Calcular(request, datos);
    }

    /// <summary>Recalcula siempre en el servidor: nunca confía en totales enviados por el cliente.</summary>
    public async Task<Result<int>> GuardarAsync(int? numero, CalcularNominaRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if ((request.Nota ?? string.Empty).Trim().Length > 200)
        {
            return Result<int>.Failure(NominaErrors.Validacion("La nota de la nómina no puede exceder 200 caracteres."));
        }

        if (numero is not null)
        {
            var existente = await store.ObtenerAsync(numero.Value, cancellationToken);
            if (existente is null) return Result<int>.Failure(NominaErrors.NoEncontrada(numero.Value));
            if (!EsModificable(existente.Encabezado)) return Result<int>.Failure(NominaErrors.NoModificable(numero.Value));
        }

        var calculo = await CalcularAsync(request, cancellationToken);
        if (calculo.IsFailure) return Result<int>.Failure(calculo.Error);
        return await store.GuardarAsync(numero, calculo.Value!, (request.Nota ?? string.Empty).Trim(), cancellationToken);
    }

    public async Task<Result<CierreNominaPreview>> PrevisualizarCierreAsync(int numero, string? cuentaPago, CancellationToken cancellationToken = default)
    {
        var nomina = await store.ObtenerAsync(numero, cancellationToken);
        if (nomina is null) return Result<CierreNominaPreview>.Failure(NominaErrors.NoEncontrada(numero));
        var (lineas, faltantes) = await ConstruirAsientoAsync(nomina, cuentaPago, cancellationToken);
        return Result<CierreNominaPreview>.Success(new CierreNominaPreview(
            nomina.Encabezado, lineas, NominaContabilidad.PrestamosDescontados(nomina), faltantes));
    }

    public async Task<Result<CierreNominaResultado>> CerrarAsync(int numero, CerrarNominaCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.FormaPago is < 1 or > 3)
        {
            return Result<CierreNominaResultado>.Failure(NominaErrors.FormaPagoInvalida);
        }

        var nomina = await store.ObtenerAsync(numero, cancellationToken);
        if (nomina is null) return Result<CierreNominaResultado>.Failure(NominaErrors.NoEncontrada(numero));
        if (!EsModificable(nomina.Encabezado)) return Result<CierreNominaResultado>.Failure(NominaErrors.NoModificable(numero));

        IReadOnlyList<AsientoNominaLinea>? asiento = null;
        if (command.GenerarAsiento)
        {
            var (lineas, faltantes) = await ConstruirAsientoAsync(nomina, command.CuentaPago, cancellationToken);
            if (faltantes.Count > 0) return Result<CierreNominaResultado>.Failure(NominaErrors.CuentasFaltantes(faltantes));
            asiento = lineas;
        }

        return await store.CerrarAsync(nomina, command, asiento, NominaContabilidad.PrestamosDescontados(nomina), cancellationToken);
    }

    public static bool EsModificable(NominaResumen nomina)
    {
        ArgumentNullException.ThrowIfNull(nomina);
        return nomina.Estado == 0 && nomina.Nulo == 0;
    }

    private async Task<(IReadOnlyList<AsientoNominaLinea> Lineas, IReadOnlyList<string> Faltantes)> ConstruirAsientoAsync(
        NominaDetalle nomina, string? cuentaPago, CancellationToken cancellationToken)
    {
        var tipos = await catalogos.ListarTiposAsync(cancellationToken);
        var cuentas = tipos.Select(tipo => tipo.CuentaContable.Trim())
            .Append((cuentaPago ?? string.Empty).Trim())
            .Where(cuenta => cuenta.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var validas = await store.CuentasValidasAsync(cuentas, cancellationToken);
        return NominaContabilidad.ConstruirAsiento(nomina, tipos, cuentaPago, validas);
    }
}
