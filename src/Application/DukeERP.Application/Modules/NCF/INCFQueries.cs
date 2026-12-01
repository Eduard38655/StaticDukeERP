using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Entities;

namespace DukeERP.Application.Modules.NCF;

public interface INCFQueries
{
    Task<PagedResult<NcfEncfSecuenciaDto>> GetAllData(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<(NcfEncfSecuenciaDto, bool Success, string Message)> CreateDataAsync(
        NcfEncfSecuenciaDto dto,
        CancellationToken cancellationToken = default);

    Task<PagedResult<GendbfNcfSaltosDto>> GetAllDataSaltos(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<GendbfNcfSaltosDto?> GetDataSalstosByIdAsync(
        string id,
        CancellationToken cancellationToken = default);

    Task<(GendbfNcfSaltosDto, bool Success, string Message)> CreateDataSaltosAsync(
        GendbfNcfSaltosDto dto,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> UpdateDataSaltosAsync(
        GendbfNcfSaltosDto dto,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> DeleteDataSaltosAsync(
        string id,
        CancellationToken cancellationToken = default);

    Task<PagedResult<NcfEncfTiposDto>> GetAllDataTipos(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<NcfEncfTiposDto?> GetDataTiposByIdAsync(
        string id,
        CancellationToken cancellationToken = default);

    Task<(NcfEncfTiposDto, bool Success, string Message)> CreateDataTiposAsync(
        NcfEncfTiposDto dto,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> UpdateDataTiposAsync(
        NcfEncfTiposDto dto,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> DeleteDataTiposAsync(
        string id,
        CancellationToken cancellationToken = default);

    Task<PagedResult<NcfTiposRetencionDto>> GetAllDataRetencion(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<NcfTiposRetencionDto?> GetDataRetencionByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<(NcfTiposRetencionDto, bool Success, string Message)> CreateDataRetencionAsync(
        NcfTiposRetencionDto dto,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> UpdateDataRetencionAsync(
        NcfTiposRetencionDto dto,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> DeleteDataRetencionAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<PagedResult<GendbfNcfDto>> GetAllDataNcf(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<GendbfNcfDto?> GetDataNcfByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<(GendbfNcfDto, bool Success, string Message)> CreateDataNcfAsync(
        GendbfNcfDto dto,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> UpdateDataNcfAsync(
        GendbfNcfDto dto,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> DeleteDataNcfAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<PagedResult<(Ncf606Dto Header, NcfDet606Dto Detail)>> GetAllNcf606(
        string period,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<PagedResult<(Ncf607Dto Header, NcfDet607Dto Detail)>> GetAllNcf607(
        string period,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<PagedResult<(Ncf608Dto Header, NcfDet608Dto Detail)>> GetAllNcf608(
        string period,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<PagedResult<ElectronicFiscalDocumentDto>> GetElectronicFiscalDocumentsAsync(
        DateTime? startDate,
        DateTime? endDate,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ElectronicFiscalDocumentDto?> GetElectronicFiscalDocumentByTrackIdAsync(
        string trackId,
        CancellationToken cancellationToken = default);
}
