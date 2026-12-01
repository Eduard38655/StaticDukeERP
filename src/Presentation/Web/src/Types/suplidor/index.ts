export interface Suplidor {
  codSup: number;
  nomSup: string;
  dirSup: string;
  telSup: string;
  codCiu: number;
  codTip: number;
  codCon: number;
  rncSup: string;
  celSup: string;
  faxSup: string;
  emaSup: string;
  repSup: string;
  noItbi: number;
  balSup: number;
  codGas: number;
  nulo: number;
  fecIng: string;
  cueCon: string;
  cueGas: string;
  retIsr: number | null;
  retItbis: number | null;
  refSup: string | null;
  codTipRet: number | null;
  supTar: number | null;
  obsSup: string | null;
  desCiu: string;
  desTip: string;
  desCon: string;
  desGas: string;
  desTipRet: string;
  desCueCon: string;
  desCueGas: string;
}

export interface PaginaSuplidor {
  items: Suplidor[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

export interface CatalogoSuplidor {
  codigo: number;
  descripcion: string;
}

export interface CuentaSuplidor {
  codigo: string;
  descripcion: string;
}

export interface CatalogosSuplidor {
  ciudades: CatalogoSuplidor[];
  tipos: CatalogoSuplidor[];
  conceptos: CatalogoSuplidor[];
  gastos: CatalogoSuplidor[];
  tiposRetencion: CatalogoSuplidor[];
  cuentas: CuentaSuplidor[];
}
