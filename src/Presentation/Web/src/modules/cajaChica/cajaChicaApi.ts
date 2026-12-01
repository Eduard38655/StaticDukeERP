import { z } from "zod";
import { solicitar } from "@/lib/http";

const paginaSchema = <T extends z.ZodTypeAny>(itemSchema: T) =>
  z.object({
    items: z.array(itemSchema),
    page: z.number(),
    pageSize: z.number(),
    totalItems: z.number(),
    totalPages: z.number(),
  });

const respuestaSchema = z.object({
  message: z.string(),
  success: z.boolean(),
});

const gastoSchema = z.object({
  numreg: z.string(),
  fecreg: z.coerce.date(),
  nomsup: z.string(),
  refreg: z.string(),
  totreg: z.number(),
  codcue: z.string(),
  notreg: z.string(),
  nulo: z.number(),
  codusu: z.number(),
  descon: z.string(),
  codcon: z.number(),
  ncfreg: z.string(),
  sucursal: z.number(),
  descue: z.string(),
});

const gastoElegibleSchema = z.object({
  numreg: z.string(),
  fecreg: z.coerce.date(),
  ncfreg: z.string(),
  totreg: z.number(),
  nomsup: z.string(),
  codsup: z.number(),
  numrep: z.number(),
  sucursal: z.number(),
});

const reposicionSchema = z.object({
  numrep: z.number(),
  fecreg: z.coerce.date(),
  totreg: z.number(),
  nulo: z.number(),
  regban: z.number(),
  codusu: z.number(),
  codban: z.number().nullable(),
  sucursal: z.number(),
  cuecon: z.string().nullable(),
  desreg: z.string().nullable(),
  estreg: z.string().nullable(),
  numegr: z.string(),
  desban: z.string(),
  numcue: z.string(),
  codcue: z.number(),
  numche: z.number(),
  codtra: z.string().nullable(),
});

const pageParams = (search: string, page: number, pageSize: number) => ({
  search,
  page,
  pageSize,
});

export type GastoCajaChica = z.infer<typeof gastoSchema>;
export type GastoElegibleCajaChica = z.infer<typeof gastoElegibleSchema>;
export type ReposicionCajaChica = z.infer<typeof reposicionSchema>;
export type GastoCajaChicaInput = {
  fecreg: string;
  nomsup: string;
  refreg: string;
  totreg: number;
  codcue: string;
  codcon: number;
  notreg: string;
  ncfreg: string;
  codusu: number;
  sucursal: number;
};
export type ReposicionCajaChicaInput = {
  fecreg: string;
  codusu: number;
  sucursal: number;
  moneda: number;
  concepto: string;
  totreg: number;
  comrep: string;
  detalles: Array<{
    numreg: string;
    fecreg: string;
    codsup: number;
    monreg: number;
    ncfreg: string;
  }>;
  cuentaBanco: number | null;
  tipoMovimientoBanco: number | null;
  beneficiarioCheque: string | null;
  conceptoCheque: string | null;
  numeroCheque: number | null;
  tipoAsiento: number | null;
  lineasContables: Array<{
    codcue: string;
    mondeb: number;
    moncre: number;
    orden: number;
  }>;
};

export const getGastos = (search: string, page: number, pageSize: number) =>
  solicitar(
    {
      method: "GET",
      url: "/api/petty-cash/expenses",
      params: pageParams(search, page, pageSize),
    },
    paginaSchema(gastoSchema),
  );

export const getGastosElegibles = (search: string, page = 1, pageSize = 100) =>
  solicitar(
    {
      method: "GET",
      url: "/api/petty-cash/expenses/pending-replenishment",
      params: pageParams(search, page, pageSize),
    },
    paginaSchema(gastoElegibleSchema),
  );

export const createGasto = (data: GastoCajaChicaInput) =>
  solicitar(
    { method: "POST", url: "/api/petty-cash/expenses", data },
    respuestaSchema,
  );

export const updateGasto = (numero: string, data: GastoCajaChicaInput) =>
  solicitar(
    {
      method: "PUT",
      url: `/api/petty-cash/expenses/${encodeURIComponent(numero)}`,
      data,
    },
    respuestaSchema,
  );

export const cancelGasto = (numero: string, usuario: number, motivo: string) =>
  solicitar(
    {
      method: "POST",
      url: `/api/petty-cash/expenses/${encodeURIComponent(numero)}/cancel`,
      data: { usuario, motivo },
    },
    respuestaSchema,
  );

export const getReposiciones = (
  search: string,
  page: number,
  pageSize: number,
) =>
  solicitar(
    {
      method: "GET",
      url: "/api/petty-cash/replenishments",
      params: pageParams(search, page, pageSize),
    },
    paginaSchema(reposicionSchema),
  );

export const createReposicion = (data: ReposicionCajaChicaInput) =>
  solicitar(
    { method: "POST", url: "/api/petty-cash/replenishments", data },
    respuestaSchema,
  );
