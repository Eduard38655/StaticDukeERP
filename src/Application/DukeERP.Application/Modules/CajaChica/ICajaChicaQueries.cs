namespace DukeERP.Application.Modules.CajaChica;

using DukeERP.Application.Modules.Common;

public interface ICajaChicaQueries
{
	Task<PagedResult<GastoCajaChica>> GetGastosAsync(
		string? search,
		int page,
		int pageSize,
		CancellationToken cancellationToken = default);

	Task<PagedResult<GastoElegibleCajaChica>> GetGastosElegiblesAsync(
		string? search,
		int page,
		int pageSize,
		CancellationToken cancellationToken = default);

	Task<PagedResult<ReposicionCajaChica>> GetReposicionesAsync(
		string? search,
		int page,
		int pageSize,
		CancellationToken cancellationToken = default);

	Task<(string Message, bool Success)> CrearGastoAsync(
		GastoCajaChicaCommand gasto,
		CancellationToken cancellationToken = default);

	Task<(string Message, bool Success)> ActualizarGastoAsync(
		string numero,
		GastoCajaChicaCommand gasto,
		CancellationToken cancellationToken = default);

	Task<(string Message, bool Success)> CancelarGastoAsync(
		string numero,
		int usuario,
		string motivo,
		CancellationToken cancellationToken = default);

	Task<(string Message, bool Success)> CrearReposicionAsync(
		ReposicionCajaChicaCommand reposicion,
		CancellationToken cancellationToken = default);
}
