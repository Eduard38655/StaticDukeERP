export function amountForFullBalance(balance: number): number {
  if (!Number.isFinite(balance) || balance <= 0) return 0;
  return Math.round((balance + Number.EPSILON) * 100) / 100;
}

export function isValidPaymentApplication(amount: number, balance: number): boolean {
  if (!Number.isFinite(amount) || !Number.isFinite(balance) || amount <= 0 || balance <= 0) {
    return false;
  }

  const hasCurrencyPrecision = Math.abs(amount * 100 - Math.round(amount * 100)) < 1e-7;
  return hasCurrencyPrecision && amount <= balance;
}

export function paymentApplicationError(amount: number, balance: number): string | undefined {
  if (!Number.isFinite(amount)) return "Introduzca un monto numérico válido.";
  if (amount < 0) return "El monto no puede ser negativo.";
  if (amount === 0 && balance > 0) return "El monto debe ser mayor que cero.";
  if (balance <= 0 && amount > 0) return "La factura no tiene balance pendiente.";
  if (Math.abs(amount * 100 - Math.round(amount * 100)) >= 1e-7) {
    return "El monto solo puede incluir hasta dos decimales.";
  }
  if (amount > balance) return "El monto no puede superar el balance pendiente.";
  return undefined;
}