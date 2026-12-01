export interface CxpRegistro {
  numreg: string;
  fecreg: string;
  refreg: string;
  codsup: number;
  totreg: number;
  balreg: number;
  ncfreg: string;
  codgas: number;
  totitb: number;
  fecven?: string;
  totretisr?: number | null;
  totretitb?: number | null;
  codcon: number;
  nulo: number;
  desgas?: string | null;
  descon?: string | null;
  desmon?: string | null;
  nomemp?: string | null;
  nomsup?: string | null;
  dessuc?: string | null;
}

export interface CxpCompra {
  numfac: string;
  fecfac: string;
  reffac: string;
  totfac: number;
  totdes: number;
  codsup: number;
  totitb: number;
  totfle: number;
  ncffac: string;
  subtot: number;
  refreg: string;
}

export interface CxpCompraDetalle {
  numfac: string;
  codpro: number;
  cancom: number | null;
  precom: number | null;
  mondes: number;
  coduni: number;
  monitb: number;
  moncos: number;
  monimp: number;
  numord: number;
  pordes: number;
  despro: string | null;
  desuni: string | null;
}

export interface CxpCompraCompleta {
  compra: CxpCompra;
  detalles: CxpCompraDetalle[];
}

export interface PaginaCxp {
  items: CxpUnionRegister[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

export interface CxpSolicitud {
  numsol: string;
  fecsol: string;
  codsup: number;
  horsol: string | null;
  totsol: number;
  codtra: string | null;
  codusu: number;
  nulo: number;
  codcue: number;
  feccan: string | null;
  usucan: number | null;
  notcan: string | null;
  consol: string | null;
  nomben: string | null;
  numche: number | null;
  numreg: number;
  totretisr: number;
  totretitb: number;
  tipsol: number | null;
  sucursal: number | null;
}

export interface PaginaCxpSolicitudes {
  items: CxpSolicitud[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

export interface CxcBeneficiario {
  codben: number;
  nomben: string;
  nulo: number;
}

export interface CxpDatosResponse {
  codcon: number;
  descon: string | null;
  estadoConcepto: number;
  codusu: number;
  nomemp: string | null;
  coditb: number;
  codtip: number;
  destip: string | null;
  estadoRetenciones: number;
  tasa1: string | null;
  tasa2: string | null;
  codgas: number;
  desgas: string | null;
  desmon: string | null;
  abrmon: string | null;
  codalm: number | null;
  nomsup: string | null;
  dessuc: string | null;
  usucan: number;
  usuarioCancelacionNombre: string | null;
}

export interface CxpCalculos {
  suplidoresSaldo: number;
  vencer: number;
  vencido: number;
  totalPagar: number;
}

export interface CxpUnionRegister {
  registro: CxpRegistro;
  datos: CxpDatosResponse;
  calculo: CxpCalculos;
}

export interface CxpDialogSelection {
  showDialog: boolean;
  registro: CxpUnionRegister | null;
}

export interface CxpRegistroInput {
  numreg: string;
  fecreg: string;
  refreg: string;
  codsup: number;
  totreg: number;
  balreg: number;
  ncfreg: string;
  codgas: number;
  codtra: string;
  totitb: number;
  horreg: string;
  fecven: string;
  codcon: number;
  notre1: string;
  notre2: string;
  notre3: string;
  nulo: number;
  ncfinf: number;
  feccan: string;
  usucan: number;
  notcan: string;
  codusu: number;
  tipreg: number;
  monexe?: number | null;
  codisr?: number | null;
  coditb?: number | null;
  totretisr?: number | null;
  totretitb?: number | null;
  sucursal?: number | null;
  moneda?: number | null;
  tasa?: number | null;
  codtipret?: number | null;
  servicioGravado?: number | null;
  servicioExento?: number | null;
  servicioIsc?: number | null;
  servicioOtros?: number | null;
  servicioPropina?: number | null;
  servicioItbis?: number | null;
  bienesGravado?: number | null;
  bienesExento?: number | null;
  bienesIsc?: number | null;
  bienesOtros?: number | null;
  bienesPropina?: number | null;
  bienesItbis?: number | null;
  itbiscosto?: number | null;
  fechaRegistro?: string | null;
  itbisProporcionalidad?: number | null;
  balsup?: number | null;
  encfEstatus?: string | null;
  encfCodigoSeguridad?: string | null;
  encfTrackid?: string | null;
  encfFechaFirma?: string | null;
  fecVenNcf?: string | null;
}

export interface CxpRegistroFormValues extends CxpRegistroInput {
  nomsup?: string;
  desgas?: string;
  descon?: string;
  usuarioCancelacionNombre?: string;
  nomemp?: string;
  desitb?: string;
  dessuc?: string;
  desmon?: string;
  descripcionRetencion?: string;
  abrmon?: string;
}

export interface PaginaCxpGasto {
  items: CxpGasto[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

export interface CxpGasto {
  codgas: number;
  desgas: string;
  nulo: number;
  itbisProporcionalidad?: number | null;
}

export interface CxpConcepto {
  codcon: number;
  descon: string;
  nulo: number;
}

export interface CxpRetencion {
  codtip: number;
  destip: string;
  nulo: number;
}

export interface CxpEgreso {
  numreg: string;
  fecreg: string;
  refreg: string;
  horreg?: string | null;
  nomsup: string;
  conreg: string;
  comreg?: string | null;
  totreg: number;
  balreg?: number | null;
  totefe?: number | null;
  totche?: number | null;
  tottar?: number | null;
  tottra?: number | null;
  tototr?: number | null;
  tasa?: number | null;
  codsup?: number | null;
  moneda?: number | null;
  sucursal?: number | null;
  numregban?: number | null;
  numsol?: number | null;
  faccer?: number | null;
  numche?: number | null;
  tipreg?: number | null;
  codtra: string;
  codusu: number;
  nulo: number;
  fechaRegistro?: string | null;
  feccan?: string | null;
  notcan: string;
  usucan: number;
}

export interface CxpEgresosCalculos {
  totalEgreso: number;
  totalEfectivo: number;
  totalCheque: number;
  totalTarjeta: number;
  totalTransferencia: number;
  totalOtros: number;
  balancePendiente: number;
}

export interface CxpEgresosRegistro {
  egreso: CxpEgreso;
  calculos: CxpEgresosCalculos;
}

export interface PaginaCxpEgresos {
  items: CxpEgresosRegistro[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
  calculos: CxpEgresosCalculos;
}

export interface CxpFactura {
  numreg: string;
  fecreg: string;
  refreg: string;
  horreg?: string | null;
  fecven: string;
  ncfreg: string;
  ncfinf: number;
  nulo: number;
  tipreg: number;
  sucursal?: number | null;
  notre1: string;
  notre2: string;
  notre3: string;
  codsup: number;
  nomsup?: string;
  dirsup?: string;
  telsup?: string;
  rncsup?: string;
  balsup?: number;
  codtip?: number;
  codciu?: number;
  cuecon?: string;
  cuegas?: string;
  destip?: string;
  codcon: number;
  descon?: string;
  codgas: number;
  desgas?: string;
  importe?: number;
  totitb: number;
  totreg: number;
  balreg: number;
  totretisr?: number | null;
  totretitb?: number | null;
  monexe?: number | null;
  moneda?: number | null;
  tasa?: number | null;
  desmon?: string | null;
  abrmon?: string | null;
  dessuc?: string | null;
  codisr?: number | null;
  coditb?: number | null;
  codtra: string;
  codusu: number;
  feccan: string;
  usucan: number;
  notcan: string;
}

export type CxpFacturaInput = Pick<
  CxpFactura,
  | "numreg"
  | "fecreg"
  | "refreg"
  | "fecven"
  | "ncfreg"
  | "ncfinf"
  | "nulo"
  | "tipreg"
  | "notre1"
  | "notre2"
  | "notre3"
  | "codsup"
  | "codcon"
  | "codgas"
  | "totitb"
  | "totreg"
  | "balreg"
  | "codtra"
  | "codusu"
  | "feccan"
  | "usucan"
  | "notcan"
> &
  Partial<CxpFactura>;

export interface CxpRespuesta {
  message: string;
  success: boolean;
}

export type FacturaPagoForm = {
  numreg: string;
  aplicar: number;
};

export type DatosPago = {
  codigo: number;
  nombre: string;
  direccion: string;
  telefono: string;
  numsol: string;
  facturas: {
    numreg: string;
    balreg: number;
    aplicar: number;
  }[];
};
