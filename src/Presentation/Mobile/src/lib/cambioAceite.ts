// Listas «Cambios cada» y «Tiempo» de la pantalla legacy de Pre Factura (espejo manual de
// Web/src/modules/vehicles/oilChangeSchedule.ts). El vehículo guarda el código (posición 1..n).
export const INTERVALOS_KM = [2000, 2500, 3000, 3500, 4000, 5000, 6000, 7000, 8000, 9000, 10000] as const;
export const TIEMPOS_MESES = [1, 2, 3, 6, 8, 10] as const;

export interface OpcionCambio {
  codigo: number;
  etiqueta: string;
}

export const OPCIONES_INTERVALO: OpcionCambio[] = INTERVALOS_KM.map((km, indice) => ({ codigo: indice + 1, etiqueta: String(km) }));
export const OPCIONES_TIEMPO: OpcionCambio[] = TIEMPOS_MESES.map((meses, indice) => ({
  codigo: indice + 1,
  etiqueta: `${meses} ${meses === 1 ? "MES" : "MESES"}`,
}));

/** Lo que el legacy muestra si no hay valor guardado (2000 / 1 MES). */
export const CODIGO_POR_DEFECTO = 1;

const esCodigoIntervalo = (codigo: number) => Number.isInteger(codigo) && codigo >= 1 && codigo <= INTERVALOS_KM.length;
const esCodigoTiempo = (codigo: number) => Number.isInteger(codigo) && codigo >= 1 && codigo <= TIEMPOS_MESES.length;

/** Código guardado en el vehículo; acepta también km completos (5000) de vehículos creados antes. */
export function codigoIntervaloVehiculo(kmsCam: number): number {
  if (esCodigoIntervalo(kmsCam)) return kmsCam;
  const indice = INTERVALOS_KM.findIndex((km) => km === kmsCam);
  return indice >= 0 ? indice + 1 : CODIGO_POR_DEFECTO;
}

export const codigoTiempoVehiculo = (tieCam: number) => (esCodigoTiempo(tieCam) ? tieCam : CODIGO_POR_DEFECTO);

export const kmIntervalo = (codigo: number) => (esCodigoIntervalo(codigo) ? INTERVALOS_KM[codigo - 1] : 0);

export const etiquetaTiempo = (codigo: number) => (esCodigoTiempo(codigo) ? OPCIONES_TIEMPO[codigo - 1].etiqueta : "");

/** Próx. Cambio (kmscam): KMS + «Cambios cada»; 0 sin lectura, como el legacy. */
export const proximoCambioKm = (kilometraje: number, codigo: number) =>
  kilometraje > 0 && esCodigoIntervalo(codigo) ? kilometraje + kmIntervalo(codigo) : 0;
