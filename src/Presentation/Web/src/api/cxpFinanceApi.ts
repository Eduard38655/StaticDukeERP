import { solicitar } from "@/lib/http";
import { z } from "zod";

const paginaSchema = <T extends z.ZodType>(itemSchema: T) =>
  z.object({
    items: z.array(itemSchema),
    page: z.number(),
    pageSize: z.number(),
    totalItems: z.number(),
    totalPages: z.number(),
  });

const notaCxpSchema = z.object({
  numreg: z.string(),
  fecreg: z.string(),
  codsup: z.number(),
  totreg: z.number(),
  ncf: z.string().nullable().optional(),
  tipreg: z.number(),
  refreg: z.string().nullable().optional(),
  totitb: z.number(),
  moneda: z.number().nullable().optional(),
  nulo: z.number(),
  conreg: z.string().nullable().optional(),
  debcom: z.number(),
  totimp: z.number(),
  nomsup: z.string().nullable().optional(),
}).passthrough();

const notaDetalleSchema = z.object({
  numreg: z.string(),
  numfac: z.string(),
  monreg: z.number(),
  monitb: z.number(),
  monimp: z.number(),
  monbalreg: z.number().nullable().optional(),
}).passthrough();

const pagoAdelantadoSchema = z.object({
  numpag: z.string(),
  fecpag: z.string(),
  refpag: z.string().nullable().optional(),
  codsup: z.number(),
  totpag: z.number(),
  totdep: z.number().nullable().optional(),
  balsup: z.number(),
  moneda: z.number(),
  nulo: z.number(),
  nomsuplidor: z.string().nullable().optional(),
  totalAplicado: z.number().nullable().optional(),
  cantidadDocs: z.number().nullable().optional(),
}).passthrough();

const pagoAdelantadoDetalleSchema = z.object({
  numpag: z.string(),
  numreg: z.string(),
  numpagade: z.string(),
  monpag: z.number(),
  mondes: z.number(),
  moncar: z.number(),
  balreg: z.number(),
  monretitb: z.number(),
  monretisr: z.number(),
}).passthrough();

export type PaginaCxpFinanciera<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
};

export type NotaCxp = z.infer<typeof notaCxpSchema>;
export type NotaCxpDetalle = z.infer<typeof notaDetalleSchema>;
export type PagoCxpAdelantado = z.infer<typeof pagoAdelantadoSchema>;
export type PagoCxpAdelantadoDetalle = z.infer<typeof pagoAdelantadoDetalleSchema>;

export const getCxpNotas = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaCxpFinanciera<NotaCxp>> =>
  solicitar(
    { method: "GET", url: "/api/cxp/notas-debito-credito", params: { search, page, pageSize }, signal },
    paginaSchema(notaCxpSchema),
  );

export const getCxpNotaDetalles = (
  numreg: string,
  signal?: AbortSignal,
): Promise<NotaCxpDetalle[]> =>
  solicitar(
    { method: "GET", url: `/api/cxp/notas-debito-credito/${encodeURIComponent(numreg)}/detalles`, signal },
    z.array(notaDetalleSchema),
  );

export const getCxpPagosAdelantados = (
  search: string,
  page: number,
  pageSize: number,
  signal?: AbortSignal,
): Promise<PaginaCxpFinanciera<PagoCxpAdelantado>> =>
  solicitar(
    { method: "GET", url: "/api/cxp/pagos-adelantados", params: { search, page, pageSize }, signal },
    paginaSchema(pagoAdelantadoSchema),
  );

export const getCxpPagoAdelantadoDetalles = (
  numpag: string,
  signal?: AbortSignal,
): Promise<PagoCxpAdelantadoDetalle[]> =>
  solicitar(
    { method: "GET", url: `/api/cxp/pagos-adelantados/${encodeURIComponent(numpag)}/detalles`, signal },
    z.array(pagoAdelantadoDetalleSchema),
  );
