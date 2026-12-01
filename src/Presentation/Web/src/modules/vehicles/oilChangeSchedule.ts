/**
 * Listas «Cambios cada» y «Tiempo» de la pantalla legacy de Pre Factura (espejo de
 * Application/Modules/PreInvoices/OilChangeSchedule.cs). El legacy guarda en el vehículo
 * (vehdbfvehiculos.kmscam / tiecam) el código = posición 1..n de la opción, no los km ni los meses.
 */
export const CHANGE_INTERVAL_KMS = [2000, 2500, 3000, 3500, 4000, 5000, 6000, 7000, 8000, 9000, 10000] as const;

export const CHANGE_TIME_MONTHS = [1, 2, 3, 6, 8, 10] as const;

export interface ChangeOption {
  code: number;
  label: string;
}

const kmFormat = new Intl.NumberFormat("es-DO", { maximumFractionDigits: 0 });

export const CHANGE_INTERVAL_OPTIONS: ChangeOption[] = CHANGE_INTERVAL_KMS.map((km, index) => ({ code: index + 1, label: String(km) }));

export const CHANGE_TIME_OPTIONS: ChangeOption[] = CHANGE_TIME_MONTHS.map((months, index) => ({
  code: index + 1,
  label: `${months} ${months === 1 ? "MES" : "MESES"}`,
}));

/** Opción que el legacy muestra cuando no hay un valor guardado (2000 / 1 MES). */
export const DEFAULT_CHANGE_CODE = 1;

export const isIntervalCode = (code: number) => Number.isInteger(code) && code >= 1 && code <= CHANGE_INTERVAL_KMS.length;

export const isTimeCode = (code: number) => Number.isInteger(code) && code >= 1 && code <= CHANGE_TIME_MONTHS.length;

/**
 * Código de «Cambios cada» guardado en un vehículo. Acepta también km completos (5000), que es
 * como los guardaba DukeERP antes de alinearse con el legacy; 0 si no se reconoce.
 */
export function intervalCodeFromVehicle(kmsCam: number): number {
  if (isIntervalCode(kmsCam)) return kmsCam;
  const index = CHANGE_INTERVAL_KMS.findIndex((km) => km === kmsCam);
  return index >= 0 ? index + 1 : 0;
}

/** Código de «Tiempo» guardado en un vehículo; 0 si no se reconoce. */
export function timeCodeFromVehicle(tieCam: number): number {
  return isTimeCode(tieCam) ? tieCam : 0;
}

export const intervalKm = (code: number) => (isIntervalCode(code) ? CHANGE_INTERVAL_KMS[code - 1] : 0);

export const timeLabel = (code: number) => (isTimeCode(code) ? CHANGE_TIME_OPTIONS[code - 1].label : "");

export const intervalLabel = (code: number) => (isIntervalCode(code) ? `${kmFormat.format(intervalKm(code))} km` : "");

/** Próx. Cambio (invdbfprefactura.kmscam): KMS + «Cambios cada»; 0 sin lectura, igual que el legacy. */
export function nextChangeMileage(currentMileage: number, intervalCode: number): number {
  return currentMileage > 0 && isIntervalCode(intervalCode) ? currentMileage + intervalKm(intervalCode) : 0;
}

/** Fecha del próximo cambio (tiecam): fecha base + 30 días por mes, como el legacy. Devuelve yyyy-MM-dd. */
export function nextChangeDate(baseDate: Date, timeCode: number): string {
  if (!isTimeCode(timeCode)) return "";
  const date = new Date(baseDate.getFullYear(), baseDate.getMonth(), baseDate.getDate());
  date.setDate(date.getDate() + 30 * CHANGE_TIME_MONTHS[timeCode - 1]);
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${date.getFullYear()}-${month}-${day}`;
}
