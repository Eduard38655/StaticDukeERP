/** Las fechas del documento son fechas de calendario: no convertir medianoche UTC al día anterior. */
export function formatInvoiceDate(value: string): string {
  const date = /^\d{4}-\d{2}-\d{2}/.test(value) ? new Date(`${value.slice(0, 10)}T00:00:00`) : new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleDateString("es-DO");
}
