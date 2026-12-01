import { z } from "zod";
import { solicitar } from "@/lib/http";
import type {
  CxpConcepto,
  CxpCompraCompleta,
  CxpFactura,
  CxcBeneficiario,
  CxpGasto,
  CxpRegistro,
  CxpRespuesta,
  PaginaCxpSolicitudes,
  CxpUnionRegister,
  CxpRetencion,
  PaginaCxp,
  PaginaCxpEgresos,
} from "@/Types/cxp";

const cxpRespuestaSchema = z.object({
  message: z.string(),
  success: z.boolean(),
});

const cxpDetalleSchema = z.object({
  registro: z
    .object({
      numreg: z.string(),
      fecreg: z.string(),
      refreg: z.string(),
      codsup: z.number(),
      totreg: z.number(),
      balreg: z.number(),
      ncfreg: z.string(),
      codgas: z.number(),
      totitb: z.number(),
      fecven: z.string().optional(),
      totretisr: z.number().nullable().optional(),
      totretitb: z.number().nullable().optional(),
      codcon: z.number(),
      nulo: z.number(),
    })
    .passthrough(),
  datos: z.object({
    codcon: z.number(),
    descon: z.string().nullable(),
    estadoConcepto: z.number(),
    codusu: z.number(),
    nomemp: z.string().nullable(),
    coditb: z.number(),
    codtip: z.number(),
    destip: z.string().nullable(),
    estadoRetenciones: z.number(),
    tasa1: z.string().nullable(),
    tasa2: z.string().nullable(),
    codgas: z.number(),
    desgas: z.string().nullable(),
    desmon: z.string().nullable(),
    abrmon: z.string().nullable(),
    codalm: z.number().nullable(),
    nomsup: z.string().nullable(),
    dessuc: z.string().nullable(),
    usucan: z.number(),
    usuarioCancelacionNombre: z.string().nullable(),
  }),
  calculo: z.object({
    suplidoresSaldo: z.number(),
    vencer: z.number(),
    vencido: z.number(),
    totalPagar: z.number(),
  }),
});

const pagedCxpSchema = z.object({
  items: z.array(z.any()),
  page: z.number(),
  pageSize: z.number(),
  totalItems: z.number(),
  totalPages: z.number(),
});

const solicitudSchema = z.object({
  numsol: z.string(),
  fecsol: z.string(),
  codsup: z.number(),
  horsol: z.string().nullable(),
  totsol: z.number(),
  codtra: z.string().nullable(),
  codusu: z.number(),
  nulo: z.number(),
  codcue: z.number(),
  feccan: z.string().nullable(),
  usucan: z.number().nullable(),
  notcan: z.string().nullable(),
  consol: z.string().nullable(),
  nomben: z.string().nullable(),
  numche: z.number().nullable(),
  numreg: z.number(),
  totretisr: z.number(),
  totretitb: z.number(),
  tipsol: z.number().nullable(),
  sucursal: z.number().nullable(),
});

const pagedCxpSolicitudesSchema = z.object({
  items: z.array(solicitudSchema),
  page: z.number(),
  pageSize: z.number(),
  totalItems: z.number(),
  totalPages: z.number(),
});

const beneficiarioSchema = z.object({
  codben: z.number(),
  nomben: z.string(),
  nulo: z.number(),
});

const cxpCompraSchema = z.object({
  compra: z.object({
    numfac: z.string(),
    fecfac: z.string(),
    reffac: z.string(),
    totfac: z.number(),
    totdes: z.number(),
    codsup: z.number(),
    totitb: z.number(),
    totfle: z.number(),
    ncffac: z.string(),
    subtot: z.number(),
    refreg: z.string(),
  }).passthrough(),
  detalles: z.array(z.object({
    numfac: z.string(),
    codpro: z.number(),
    cancom: z.number().nullable(),
    precom: z.number().nullable(),
    mondes: z.number(),
    coduni: z.number(),
    monitb: z.number(),
    moncos: z.number(),
    monimp: z.number(),
    numord: z.number(),
    pordes: z.number(),
    despro: z.string().nullable(),
    desuni: z.string().nullable(),
  }).passthrough()),
});

const cxpEgresosCalculosSchema = z.object({
  totalEgreso: z.number(),
  totalEfectivo: z.number(),
  totalCheque: z.number(),
  totalTarjeta: z.number(),
  totalTransferencia: z.number(),
  totalOtros: z.number(),
  balancePendiente: z.number(),
});

const pagedCxpEgresosSchema = z.object({
  items: z.array(z.any()),
  page: z.number(),
  pageSize: z.number(),
  totalItems: z.number(),
  totalPages: z.number(),
  calculos: cxpEgresosCalculosSchema,
});

export type CxpRegistroInput = Omit<
  CxpRegistro,
  "desgas" | "descon" | "desmon" | "nomemp" | "nomsup" | "dessuc"
>;

export const getCxpRegistros = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaCxp> =>
  solicitar(
    {
      method: "GET",
      url: "/api/cxp/registros",
      params: { search, page, pageSize },
      signal,
    },
    pagedCxpSchema,
  );

export const getCxpRegistrosPorSuplidor = (
  supcod: number,
  signal?: AbortSignal,
): Promise<CxpRegistro[]> =>
  solicitar(
    {
      method: "GET",
      url: `/api/cxp/cxpregistrosbysupli/${supcod}`,
      signal,
    },
    z.array(
      z.object({
        numreg: z.string(),
        fecreg: z.string(),
        refreg: z.string(),
        codsup: z.number(),
        totreg: z.number(),
        balreg: z.number(),
        ncfreg: z.string(),
        codgas: z.number(),
        totitb: z.number(),
        fecven: z.string().optional(),
        totretisr: z.number().nullable().optional(),
        totretitb: z.number().nullable().optional(),
        codcon: z.number(),
        nulo: z.number(),
      }),
    ),
  );

export const getCxpSolicitudes = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaCxpSolicitudes> =>
  solicitar(
    {
      method: "GET",
      url: "/api/cxp/solicitudes",
      params: { search, page, pageSize },
      signal,
    },
    pagedCxpSolicitudesSchema,
  );

export const getCxpBeneficiarios = (
  signal?: AbortSignal,
): Promise<CxcBeneficiario[]> =>
  solicitar(
    { method: "GET", url: "/api/cxp/beneficiarios", signal },
    z.array(beneficiarioSchema),
  );

export const getCxpCompra = (
  numfac: string,
  signal?: AbortSignal,
): Promise<CxpCompraCompleta> =>
  solicitar(
    {
      method: "GET",
      url: `/api/cxp/compras-by-ids/${encodeURIComponent(numfac)}`,
      signal,
    },
    cxpCompraSchema,
  );

export const getCxpCompraPorRegistro = (
  numreg: string,
  signal?: AbortSignal,
): Promise<CxpCompraCompleta> =>
  solicitar(
    {
      method: "GET",
      url: `/api/cxp/compras-by-registro/${encodeURIComponent(numreg)}`,
      signal,
    },
    cxpCompraSchema,
  );

export const getCxpDetalle = (
  numreg: string,
  signal?: AbortSignal,
): Promise<CxpUnionRegister> =>
  solicitar(
    {
      method: "GET",
      url: `/api/cxp/get-registros-by-id/${encodeURIComponent(numreg)}`,
      signal,
    },
    cxpDetalleSchema,
  );

export const getCxpRegistroById = (id: string): Promise<CxpUnionRegister> =>
  getCxpDetalle(id);

export const getCxpGastos = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<{
  items: CxpGasto[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}> =>
  solicitar(
    {
      method: "GET",
      url: "/api/cxp/gastos",
      params: { search, page, pageSize },
      signal,
    },
    pagedCxpSchema,
  );

export const createCxpGasto = (data: CxpGasto): Promise<CxpRespuesta> =>
  solicitar(
    { method: "POST", url: "/api/cxp/gastos", data },
    cxpRespuestaSchema,
  );

export const updateCxpGasto = (
  id: number,
  data: Partial<CxpGasto>,
): Promise<CxpRespuesta> =>
  solicitar(
    { method: "PUT", url: `/api/cxp/gastos/${id}`, data },
    cxpRespuestaSchema,
  );

export const deleteCxpGasto = (id: number): Promise<CxpRespuesta> =>
  solicitar(
    { method: "DELETE", url: `/api/cxp/gastos/${id}` },
    cxpRespuestaSchema,
  );

export const getCxpConceptos = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<{
  items: CxpConcepto[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}> =>
  solicitar(
    {
      method: "GET",
      url: "/api/cxp/conceptos",
      params: { search, page, pageSize },
      signal,
    },
    pagedCxpSchema,
  );

export const createCxpConcepto = (data: CxpConcepto): Promise<CxpRespuesta> =>
  solicitar(
    { method: "POST", url: "/api/cxp/conceptos", data },
    cxpRespuestaSchema,
  );

export const updateCxpConcepto = (
  id: number,
  data: Partial<CxpConcepto>,
): Promise<CxpRespuesta> =>
  solicitar(
    { method: "PUT", url: `/api/cxp/conceptos/${id}`, data },
    cxpRespuestaSchema,
  );

export const deleteCxpConcepto = (id: number): Promise<CxpRespuesta> =>
  solicitar(
    { method: "DELETE", url: `/api/cxp/conceptos/${id}` },
    cxpRespuestaSchema,
  );

export const getCxpRetenciones = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<{
  items: CxpRetencion[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}> =>
  solicitar(
    {
      method: "GET",
      url: "/api/cxp/retenciones",
      params: { search, page, pageSize },
      signal,
    },
    pagedCxpSchema,
  );

export const createCxpRetencion = (data: CxpRetencion): Promise<CxpRespuesta> =>
  solicitar(
    { method: "POST", url: "/api/cxp/retenciones", data },
    cxpRespuestaSchema,
  );

export const updateCxpRetencion = (
  id: number,
  data: Partial<CxpRetencion>,
): Promise<CxpRespuesta> =>
  solicitar(
    { method: "PUT", url: `/api/cxp/retenciones/${id}`, data },
    cxpRespuestaSchema,
  );

export const deleteCxpRetencion = (id: number): Promise<CxpRespuesta> =>
  solicitar(
    { method: "DELETE", url: `/api/cxp/retenciones/${id}` },
    cxpRespuestaSchema,
  );

export const getCxpEgresos = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaCxpEgresos> =>
  solicitar(
    {
      method: "GET",
      url: "/api/cxp/egresos",
      params: { search, page, pageSize },
      signal,
    },
    pagedCxpEgresosSchema,
  );

export const getCxpFacturas = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<{
  items: CxpFactura[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}> =>
  solicitar(
    {
      method: "GET",
      url: "/api/cxp/facturas",
      params: { search, page, pageSize },
      signal,
    },
    pagedCxpSchema,
  );

