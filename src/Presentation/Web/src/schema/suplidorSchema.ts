import { z } from "zod";

const nullableNumber = z.coerce.number().nullable();

export const suplidorSchema = z.object({
  codSup: z.coerce.number(),
  nomSup: z.string(),
  dirSup: z.string(),
  telSup: z.string(),
  codCiu: z.coerce.number(),
  codTip: z.coerce.number(),
  codCon: z.coerce.number(),
  rncSup: z.string(),
  celSup: z.string(),
  faxSup: z.string(),
  emaSup: z.string(),
  repSup: z.string(),
  noItbi: z.coerce.number(),
  balSup: z.coerce.number(),
  codGas: z.coerce.number(),
  nulo: z.coerce.number(),
  fecIng: z.string(),
  cueCon: z.string(),
  cueGas: z.string(),
  retIsr: nullableNumber,
  retItbis: nullableNumber,
  refSup: z.string().nullable(),
  codTipRet: nullableNumber,
  supTar: nullableNumber,
  obsSup: z.string().nullable(),
  desCiu: z.string(),
  desTip: z.string(),
  desCon: z.string(),
  desGas: z.string(),
  desTipRet: z.string(),
  desCueCon: z.string(),
  desCueGas: z.string(),
});

const catalogoSchema = z.object({ codigo: z.coerce.number(), descripcion: z.string() });
const cuentaSchema = z.object({ codigo: z.string(), descripcion: z.string() });

export const paginaSuplidorSchema = z.object({
  items: z.array(suplidorSchema),
  page: z.coerce.number(),
  pageSize: z.coerce.number(),
  totalItems: z.coerce.number(),
  totalPages: z.coerce.number(),
});

export const catalogosSuplidorSchema = z.object({
  ciudades: z.array(catalogoSchema),
  tipos: z.array(catalogoSchema),
  conceptos: z.array(catalogoSchema),
  gastos: z.array(catalogoSchema),
  tiposRetencion: z.array(catalogoSchema),
  cuentas: z.array(cuentaSchema),
});
