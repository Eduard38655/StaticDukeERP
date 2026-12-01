import { z } from "zod";

export const ncfEncfSecuenciaSchema = z.object({
  idRegistro: z.coerce.number(),
  fecha: z.coerce.date(),
  hora: z.string(),
  numeroSolicitud: z.string(),
  numeroAutorizacion: z.string(),
  tipoNcf: z.string(),
  serie: z.string(),
  ncfAprobados: z.coerce.number(),
  inicio: z.coerce.number(),
  fin: z.coerce.number(),
  secuencia: z.coerce.number(),
  fecVenNcf: z.coerce.date(),
  usuario: z.coerce.number(),
  fechaRegistro: z.coerce.date(),
  nulo: z.coerce.number(),
});

export const ncfEncfTiposSchema = z.object({
  tipoNcf: z.string(),
  serie: z.string(),
  descripcion: z.string(),
  usoVentas: z.coerce.number().nullable(),
  alertaRestando: z.coerce.number(),
  pedirFecha: z.coerce.number(),
  noEnviar: z.coerce.number().nullable(),
});

export const gendbfNcfSaltosSchema = z.object({
  ncf: z.string(),
  usado: z.coerce.number(),
});

export const ncfTiposRetencionSchema = z.object({
  codtip: z.coerce.number(),
  destip: z.string(),
  nulo: z.coerce.number(),
});

export const gendbfNcfSchema = z.object({
  numero: z.coerce.number(),
  tipoNcf: z.string(),
  descripcion: z.string(),
  serie: z.string(),
  secuencia: z.coerce.number(),
  final: z.coerce.number(),
  fecVenNcf: z.coerce.date().nullable(),
  usoVentas: z.coerce.number().nullable(),
  alertaRestando: z.coerce.number().nullable(),
});

export const ncf606Schema = z.object({
  numreg: z.coerce.number(),
  rncEmp: z.string(),
  fecreg: z.coerce.date(),
  perenv: z.string(),
  canreg: z.coerce.number(),
  nomEmp: z.string(),
  totreg: z.coerce.number(),
  totitb: z.coerce.number(),
  codusu: z.coerce.number(),
  totretitb: z.coerce.number().nullable(),
  totretisr: z.coerce.number().nullable(),
});

export const ncfDet606Schema = z.object({
  numreg: z.coerce.number(),
  rncSup: z.string(),
  tipfac: z.coerce.number(),
  fecfac: z.coerce.date(),
  monfac: z.coerce.number(),
  monitb: z.coerce.number(),
  ordreg: z.coerce.number(),
  tipobs: z.coerce.number(),
  fecpag: z.coerce.date(),
  itbret: z.coerce.number(),
  commod: z.string(),
  numdoc: z.string(),
  reffac: z.string(),
  tipreg: z.coerce.number(),
  nomSup: z.string(),
  tipo: z.string().nullable(),
  totret: z.coerce.number().nullable(),
  forpag: z.coerce.number().nullable(),
  monpro: z.coerce.number().nullable(),
  monotros: z.coerce.number().nullable(),
  monimpsel: z.coerce.number().nullable(),
  monisrper: z.coerce.number().nullable(),
  codtipret: z.coerce.number().nullable(),
  monitbcom: z.coerce.number().nullable(),
  monitbade: z.coerce.number().nullable(),
  monitbcos: z.coerce.number().nullable(),
  monitbpro: z.coerce.number().nullable(),
  montobie: z.coerce.number().nullable(),
  montoser: z.coerce.number().nullable(),
  isrret: z.coerce.number().nullable(),
  ncfreg: z.string().nullable(),
  itbisProporcionalidad: z.coerce.number().nullable(),
});

export const ncf607Schema = z.object({
  numreg: z.coerce.number(),
  rncEmp: z.string(),
  fecreg: z.coerce.date(),
  perenv: z.string(),
  canreg: z.coerce.number(),
  nomEmp: z.string(),
  totreg: z.coerce.number(),
  totitb: z.coerce.number(),
  codusu: z.coerce.number(),
});

export const ncfDet607Schema = z.object({
  numreg: z.coerce.number(),
  rncCli: z.string(),
  tipreg: z.coerce.number(),
  fecfac: z.coerce.date(),
  ncfreg: z.string(),
  ncfmod: z.string(),
  monitb: z.coerce.number(),
  monfac: z.coerce.number(),
  ordreg: z.coerce.number(),
  numref: z.string(),
  tiptra: z.coerce.number(),
  nomCli: z.string(),
  tipoIngreso: z.string().nullable(),
  fechaRetencion: z.coerce.date().nullable(),
  itbisRetenido: z.coerce.number().nullable(),
  itbisPercibido: z.coerce.number().nullable(),
  retencionRenta: z.coerce.number().nullable(),
  isrPercibido: z.coerce.number().nullable(),
  selectivoConsumo: z.coerce.number().nullable(),
  otrosImpuestosTasa: z.coerce.number().nullable(),
  propinaLey: z.coerce.number().nullable(),
  ventaEfectivo: z.coerce.number().nullable(),
  ventaCheque: z.coerce.number().nullable(),
  ventaTarjeta: z.coerce.number().nullable(),
  ventaCredito: z.coerce.number().nullable(),
  ventaBonos: z.coerce.number().nullable(),
  ventaPermuta: z.coerce.number().nullable(),
  ventaOtrasFormas: z.coerce.number().nullable(),
});

export const ncf608Schema = z.object({
  numreg: z.coerce.number(),
  rncEmp: z.string(),
  fecreg: z.coerce.date(),
  perenv: z.string(),
  canreg: z.coerce.number(),
  nomEmp: z.string(),
  codusu: z.coerce.number(),
});

export const ncfDet608Schema = z.object({
  numreg: z.coerce.number(),
  fecfac: z.coerce.date(),
  ncfreg: z.string(),
  ordreg: z.coerce.number(),
  numfac: z.string(),
  codTip: z.coerce.number(),
  nomNcf: z.string(),
  notcan: z.string(),
  feccan: z.coerce.date().nullable(),
});


export const ncfgeneralSchema = z.object({
  numreg: z.coerce.number(),
  rncEmp: z.string(),
  fecreg: z.coerce.date(),
  perenv: z.string(),
  canreg: z.coerce.number(),
  nomEmp: z.string(),
  totreg: z.coerce.number(),
  totitb: z.coerce.number(),
  codusu: z.coerce.number(),
  totretitb: z.coerce.number().nullable(),
  totretisr: z.coerce.number().nullable(),
});
export type ncfgeneral  = z.infer<typeof ncfgeneralSchema>;

export type NcfEncfSecuencia = z.infer<typeof ncfEncfSecuenciaSchema>;
export type NcfEncfTipo = z.infer<typeof ncfEncfTiposSchema>;
export type GendbfNcfSalto = z.infer<typeof gendbfNcfSaltosSchema>;
export type NcfTipoRetencion = z.infer<typeof ncfTiposRetencionSchema>;
export type GendbfNcf = z.infer<typeof gendbfNcfSchema>;
export type Ncf606 = z.infer<typeof ncf606Schema>;
export type NcfDetalle606 = z.infer<typeof ncfDet606Schema>;
export type Ncf607 = z.infer<typeof ncf607Schema>;
export type NcfDetalle607 = z.infer<typeof ncfDet607Schema>;
export type Ncf608 = z.infer<typeof ncf608Schema>;
export type NcfDetalle608 = z.infer<typeof ncfDet608Schema>;