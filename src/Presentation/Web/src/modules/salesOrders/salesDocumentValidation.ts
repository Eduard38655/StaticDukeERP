/** The existing SQL/XML contract represents quantity, price and percentage at scale two. */
export function hasSalesDocumentPrecision(value: number): boolean {
  return Number.isFinite(value) && value === Number(value.toFixed(2));
}

/** Add valid user quantities in cents to avoid manufacturing a third decimal in JavaScript. */
export function addSalesDocumentQuantities(first: number, second: number): number | null {
  if (!hasSalesDocumentPrecision(first) || !hasSalesDocumentPrecision(second)) return null;
  const sum = (Math.round(first * 100) + Math.round(second * 100)) / 100;
  return sum > 0 && sum <= 99_999_999 ? sum : null;
}

export function isValidSalesDocumentLine(line: {
  quantity: number;
  unitPrice: number;
  discountPercent: number;
}): boolean {
  return line.quantity > 0 && line.quantity <= 99_999_999
    && line.unitPrice >= 0 && line.unitPrice <= 999_999_999
    && line.discountPercent >= 0 && line.discountPercent <= 100
    && [line.quantity, line.unitPrice, line.discountPercent].every(hasSalesDocumentPrecision);
}
