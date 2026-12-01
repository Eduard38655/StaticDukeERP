using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Cxp;

public interface ICxpQueries
{
    /*Modulo CXP*/

    /*Paginacion*/
    Task<PagedResult<CxpUnionRegister>> GetAllCxpAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<CxpUnionRegister?> GetCxpByIdAsync(string numreg, CancellationToken cancellationToken = default);

    /*Agregar*/

    /*Eliminar*/

    /*Update */

    /// ///////////////////////////////////////////////////////////////////////////////////////////////////////////

    /*Modulo Gastos*/

    /*Obtener todos los gastos*/
    Task<PagedResult<CxpdbfgastosDto>> GetCxpGastosAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);

    /*Actualizar Gastos*/
    Task<(string Message, bool Success)> UpdateCxpGastosAsync(int id, CxpdbfgastosDto gasto, CancellationToken cancellationToken = default);

    /*Eliminar Gastos*/
    Task<(string Message, bool Success)> DeleteCxpGastosAsync(int id, CancellationToken cancellationToken = default);

    /*Agregar Gastos*/
    Task<(string Message, bool Success)> AddCxpGastosAsync(CxpdbfgastosDto gasto, CancellationToken cancellationToken = default);



    /// ///////////////////////////////////////////////////////////////////////////////////////////////////////////




    /*Modulo Conceptops*/

    /*Paginar Conceptops*/
    Task<PagedResult<CxpdbfconceptosDto>> GetCxpConceptosAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);

    /*Actualizar Conceptops*/
    Task<(string Message, bool Success)> UpdateCxpConceptosAsync(int id, CxpdbfconceptosDto concepto, CancellationToken cancellationToken = default);

    /*Eliminar Conceptops*/
    Task<(string Message, bool Success)> DeleteCxpConceptosAsync(int id, CancellationToken cancellationToken = default);
    /*Agregar Conceptops*/
    Task<(string Message, bool Success)> AddCxpConceptosAsync(CxpdbfconceptosDto concepto, CancellationToken cancellationToken = default);



    /// ///////////////////////////////////////////////////////////////////////////////////////////////////////////

    /*Modulo Retenciones*/

    /*Paginar Retenciones*/
    Task<PagedResult<NcfdbftiposretencionDto>> GetCxpRetencionesAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);

    /*Actualizar Retenciones*/
    Task<(string Message, bool Success)> UpdateCxpRetencionesAsync(int id, NcfdbftiposretencionDto retencion, CancellationToken cancellationToken = default);

    /*Eliminar Retenciones*/
    Task<(string Message, bool Success)> DeleteCxpRetencionesAsync(int id, CancellationToken cancellationToken = default);

    /*Agregar Retenciones*/
    Task<(string Message, bool Success)> AddCxpRetencionesAsync(NcfdbftiposretencionDto retencion, CancellationToken cancellationToken = default);


    /// ///////////////////////////////////////////////////////////////////////////////////////////////////////////

    /*Modulos Egresos*/

    /*Paginar Egresos*/
    Task<CxpEgresosPagina> GetCxpEgresosAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);

    /*Actualizar*/
    /*Delete Egresos*/

    /*Agregar Egresos*/

    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /*Modulo Pagos de registros*/

    /*Paginar Pagos de registros*/

    Task<PagedResult<CxpRegistrosFacturasDto>> GetCxpPagosRegistrosAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);

    /*Eliminar Pagos de registros*/

    /*Agregar Pagos de registros*/

    /*Update*/

    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /*Modulo de sucursale*/

    /*Paginar sucursales*/
    Task<PagedResult<InvdbfsucursalDto>> GetCxpSucursalesAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);

    /*Actualizar sucursales*/
    Task<(string Message, bool Success)> UpdateCxpSucursalesAsync(int id, InvdbfsucursalDto sucursal, CancellationToken cancellationToken = default);

    /*Eliminar sucursales*/
    Task<(string Message, bool Success)> DeleteCxpSucursalesAsync(int id, CancellationToken cancellationToken = default);

    /*Agregar sucursales*/
    Task<(string Message, bool Success)> AddCxpSucursalesAsync(InvdbfsucursalDto sucursal, CancellationToken cancellationToken = default);

    ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    /*Solicitud de Cheques*/
    ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    Task<PagedResult<BandbfSolicitudDto>> GetCxpSolicitudesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CxcdbfBeneficiarioDto>> GetCxpBeneficiariosAsync(
        CancellationToken cancellationToken = default);

    //Obtener el suplidor por id

    /*Mostar los registros por suplidor*/
    Task<List<CxpdbfregistrosDto>> GetCxpBySupId(int supcod, CancellationToken cancellationToken = default);

    /*Compras*/
    Task<PagedResult<InvdbfComprasDto>> GetCxpComprasAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<InvdbfCompraCompletaDto?> GetCxpComprasByIdsAsync(
        string numfac,
        CancellationToken cancellationToken = default);
    Task<InvdbfCompraCompletaDto?> GetCxpCompraByRegistroAsync(
        string numreg,
        CancellationToken cancellationToken = default);
    Task<(string Message, bool Success)> AddCxpComprasAsync(
        InvdbfCompraCompletaDto compra,
        CancellationToken cancellationToken = default);
    Task<(string Message, bool Success)> UpdateCxpComprasAsync(
        string numfac,
        InvdbfCompraCompletaDto compra,
        CancellationToken cancellationToken = default);
    Task<(string Message, bool Success)> DeleteCxpComprasAsync(
        string numfac,
        CancellationToken cancellationToken = default);

    /*Notas de credito /debito*/

    Task<PagedResult<CxpdbfdebcreDto>> GetCxpDebCreAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);


    Task<IReadOnlyList<CxpdbfdetdebcreDto>> GetCxpNotaDetallesAsync(
        string numreg,
        CancellationToken cancellationToken = default);



    /*Pagos adelantados*/
    Task<PagedResult<CxpdbfpagosDepositosDto>> GetCxpPagosDepositosAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CxpdbfdetpagosDepositosDto>> GetCxpPagoDepositoDetallesAsync(
        string numpag,
        CancellationToken cancellationToken = default);

}

//tarea00277588


//egresos: total, efectivo, cheque,transactione
