import { z } from "zod";

const int = z.coerce.number().int();
const numeric = z.coerce.number();
const date = z.coerce.date();
const nullableDate = date.nullable();
const nullableNumber = numeric.nullable();
const str = (max: number) => z.string().max(max);
const strNull = (max: number) => str(max).nullable();
const intNull = () => int.nullable();
const dateNull = () => date.nullable();

export const OrdenSchema = z.object({
  codEmp: int,
  empleado: z.string(),
  codCli: int,
  cliente: z.string(),
  codusu: int,
  numfac: z.coerce.number().int().nullable(),
  factura: z.string(),
  fecfac: date,
  totfac: numeric,
  totdes: numeric,
  totitb: numeric,
  subtot: numeric,
  fecca: nullableDate,
  nulo: int,
});

export const OrdenDetalleSchema = z.object({
  numfac: int,
  codpro: int,
  canven: numeric,
  preven: numeric,
  mondes: numeric,
  coduni: int,
  monitb: numeric,
  moncos: numeric,
  monimp: numeric,
  numord: int,
  pordes: numeric,
  itbpro: int,
  despro: z.string(),
  contenido: nullableNumber,
});

export const OrdenOriginalSchema = z.object({
  numfac: int,
  factura: z.string(),
  fecfac: date,
  reffac: z.string(),
  totfac: numeric,
  totdes: numeric,
  codcli: int,
  horfac: z.string(),
  totitb: numeric,
  nomcli: z.string(),
  rnccli: z.string(),
  codusu: int,
  comfac: z.string(),
  subtot: numeric,
  nulo: int,
  feccan: date,
  notcan: z.string(),
  usucan: int,
  numpla: z.string().nullable(),
  desveh: z.string(),
  fosa: z.string(),
  kmscam: z.string(),
  tiecam: nullableDate,
  emp001: int,
  emp002: int,
  emp003: int,
  cierre: int,
  kmsAnterior: nullableNumber,
});

export const OrdenClienteSchema = z.object({
  codcli: int,
  nomcli: z.string(),
  dircli: z.string(),
  celcli: z.string(),
  emacli: z.string(),
  nulo: int,
});

export const OrdenEmpleadoSchema = z.object({
  codEmp: int,
  nomemp: z.string(),
  celemp: z.string(),
});

export const PaginaOrdenSchema = z.object({
  items: z.array(OrdenSchema),
  calculos: z.object({
    ticketPromedio: numeric,
    totalTransacciones: numeric,
    totalFacturado: numeric,
    transaccionesActivas: numeric,
  }),
  page: int,
  pageSize: int,
  totalItems: int,
  totalPages: int,
});

export const OrdenDetalleRespuestaSchema = z.object({
  data: z.object({
    prefactura: OrdenOriginalSchema.nullable(),
    detalles: z.array(OrdenDetalleSchema),
    cliente: OrdenClienteSchema.nullable(),
    empleado: OrdenEmpleadoSchema.nullable(),
  }),
  success: z.boolean(),
  message: z.string(),
});

/* =========================
   Cliente (cxcdbfclientes)
   ========================= */
export const ClienteSchema = z.object({
  codcli: int,
  nomcli: str(100),
  dircli: str(200),
  telcli: str(50),
  codven: int,
  codciu: int,
  codtip: int,
  codrut: int,
  dianac: int,
  mesnac: int,
  noitbi: int,
  nocheq: int,
  cueinc: int,
  codcon: int,
  rnccli: str(20),
  celcli: str(20),
  faxcli: str(20),
  tipncf: int,
  nulo: int,
  balcli: numeric,
  fecing: date,
  emacli: str(150),
  limcre: numeric,
  refcli: str(20),
  repcli: str(70).default(""),
  alecli: str(100),
  monpag: numeric,
  fecpag: date,
  numpag: str(10),
  codsec: intNull(),
});

export const PaginaClienteSchema = z.object({
  data: z.array(ClienteSchema),
  total: z.number(),
  page: z.number(),
  pageSize: z.number(),
  totalPages: z.number(),
});

/* =========================
   Empleado (nomdbfempleados)
   ========================= */
export const EmpleadoSchema = z.object({
  CodEmp: int,
  nomemp: str(100),
  diremp: str(100),
  telemp: str(50),
  cedemp: str(20),
  celemp: str(20),
  coddep: int,
  codhor: int,
  claemp: str(10),
  caremp: str(50),
  sueemp: numeric,
  venemp: int,
  tipnom: int,
  tippag: int,
  refemp: str(30),
  cueban: str(30),
  cuopre: numeric,
  fecing: date,
  fecnac: date,
  sinafp: int,
  sinars: int,
  sinisr: int,
  nulo: int,
  balemp: numeric,
  empmec: intNull(),
  VacEmp: intNull(),
  codalm: intNull(),
  disemp: strNull(10),
  nomusu: strNull(15),
  pantalla: intNull(),
  no_nomina: intNull(),
  motsal: strNull(200),
  EmaEmp: strNull(200),
  fecsal: dateNull(),
  Carnet: strNull(40),
  tipemp: intNull(),
  codnac: strNull(20),
  codcar: strNull(20),
});

export const PaginaEmpleadoSchema = z.object({
  data: z.array(EmpleadoSchema),
  total: z.number(),
  page: z.number(),
  pageSize: z.number(),
  totalPages: z.number(),
});
