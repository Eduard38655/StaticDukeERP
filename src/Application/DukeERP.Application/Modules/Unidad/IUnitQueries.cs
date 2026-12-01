using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Marca;
using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Unidad;

public interface IUnitQueries
{

    Task<PagedResult<UnidadDto>> GetAllUnitAsync(string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
   Task<(bool Success, string Message)> UpdateUnitAsync(int UnitId, UnidadDto Unit, CancellationToken cancellationToken = default);



    Task<(bool Success, string Message)> DeleteItemAsync(int UnitId, CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)>InsertUnitAsync(
           UnidadDto Unit,
           CancellationToken cancellationToken = default);



}
