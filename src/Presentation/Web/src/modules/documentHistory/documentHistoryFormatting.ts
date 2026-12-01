const decimal = new Intl.NumberFormat("es-DO", { maximumFractionDigits: 6 });
const amount = new Intl.NumberFormat("es-DO", { minimumFractionDigits: 2, maximumFractionDigits: 6 });

export function formatStoredAmount(value: number | null | undefined) {
  return value == null ? "—" : amount.format(value);
}

export function formatStoredQuantity(value: number | null | undefined) {
  return value == null ? "—" : decimal.format(value);
}

export function formatDocumentDate(value: string | null | undefined) {
  if (!value) return "—";
  const day = value.slice(0, 10).split("-");
  return day.length === 3 ? `${day[2]}/${day[1]}/${day[0]}` : value;
}
