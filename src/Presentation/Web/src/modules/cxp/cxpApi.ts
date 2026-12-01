import type { CxpRegistroInput } from "@/Types/cxp";

export type { CxpRegistroInput };
export {
  createCxpConcepto,
  createCxpGasto,
  createCxpRetencion,
  deleteCxpConcepto,
  deleteCxpGasto,
  deleteCxpRetencion,
  getCxpConceptos,
  getCxpDetalle,
  getCxpEgresos,
  getCxpFacturas,
  getCxpGastos,
  getCxpBeneficiarios,
  getCxpCompra,
  getCxpCompraPorRegistro,
  getCxpRegistros,
  getCxpRegistrosPorSuplidor,
  getCxpSolicitudes,
  getCxpRetenciones,
  updateCxpConcepto,
  updateCxpGasto,
  updateCxpRetencion,
} from "@/api/cxpApi";
