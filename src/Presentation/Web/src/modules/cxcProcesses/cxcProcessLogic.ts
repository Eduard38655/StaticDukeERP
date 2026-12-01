import type { CxcSlug } from "@/modules/security/routes/cxc";
import type { CxcAccountingLine, CxcPendingInvoice } from "./cxcProcessesApi";

export interface CxcKindInfo {
  title: string;
  singular: string;
  description: string;
  /** El proceso usa codificación contable editable (Contabilidad_xml). */
  accounting: boolean;
  /** Formato legacy de referencia para la impresión. */
  format: string;
}

export const cxcKinds: Record<CxcSlug, CxcKindInfo> = {
  "registros-facturas": { title: "Registros de facturas", singular: "Registro de factura",
    description: "Facturas de servicios o conceptos registradas directamente en cuentas por cobrar.", accounting: true, format: "CXCREPFACTURAS01" },
  "recibos-ingresos": { title: "Recibos de ingresos", singular: "Recibo de ingreso",
    description: "Cobros aplicados a las facturas pendientes del cliente, con descuentos y retenciones.", accounting: false, format: "CXCREPCOBROS01" },
  "notas-debito-credito": { title: "Notas de débito / crédito", singular: "Nota de débito / crédito",
    description: "Ajustes que aumentan o rebajan el balance de una factura, con NCF modificado.", accounting: true, format: "CXCREPDEBCRE (documento)" },
  "otros-ingresos": { title: "Otros ingresos", singular: "Recibo de otro ingreso",
    description: "Ingresos que no se aplican a facturas de clientes.", accounting: true, format: "CXCREPINGRESOS (documento)" },
  "cheques-devueltos": { title: "Cheques devueltos", singular: "Cheque devuelto",
    description: "Cheques de clientes devueltos por el banco: cargo a CxC y movimiento bancario.", accounting: true, format: "Sin FRX propio" },
  "cheques-futuros": { title: "Cheques futuros", singular: "Cheque futuro",
    description: "Cheques posfechados comprometidos contra facturas pendientes.", accounting: false, format: "CXCREPCHEQUESFUTUROS002" },
  "cobros-adelantado": { title: "Cobros por adelantado", singular: "Cobro por adelantado",
    description: "Anticipos del cliente que luego se aplican a sus facturas.", accounting: true, format: "CXCREPCOBROADELANTADO01" },
};

export const round2 = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100;

export const hasTwoDecimals = (value: number) => Number.isFinite(value) && Math.abs(value * 100 - Math.round(value * 100)) < 1e-7;

export interface CollectionLineDraft {
  invoiceNumber: string;
  amount: number;
  discount: number;
  charge: number;
  isrRetention: number;
  itbisRetention: number;
}

/** Neto de un cobro (monnet): aplicado − descuento − retenciones + cargo, igual que la API. */
export const collectionNet = (line: CollectionLineDraft) =>
  round2(line.amount - line.discount - line.isrRetention - line.itbisRetention + line.charge);

export function collectionTotals(lines: CollectionLineDraft[]) {
  const sum = (pick: (line: CollectionLineDraft) => number) => round2(lines.reduce((total, line) => total + pick(line), 0));
  return {
    applied: sum((line) => line.amount), discount: sum((line) => line.discount), charge: sum((line) => line.charge),
    isr: sum((line) => line.isrRetention), itbis: sum((line) => line.itbisRetention), net: sum(collectionNet),
  };
}

/** Mensaje de validación de un monto aplicado a una factura (la API repite la validación). */
export function applicationError(line: CollectionLineDraft, balance: number): string | undefined {
  const values = [line.amount, line.discount, line.charge, line.isrRetention, line.itbisRetention];
  if (values.some((value) => !Number.isFinite(value) || value < 0)) return "Los montos no pueden ser negativos.";
  if (values.some((value) => !hasTwoDecimals(value))) return "Use hasta dos decimales.";
  if (line.amount <= 0) return "El monto aplicado debe ser mayor que cero.";
  if (line.amount > balance) return "Supera el balance pendiente de la factura.";
  if (line.discount + line.isrRetention + line.itbisRetention > line.amount || collectionNet(line) < 0)
    return "Descuento y retenciones no pueden superar el monto aplicado.";
  return undefined;
}

export interface PaymentDraft { cash: number; check: number; card: number; transfer: number }

export const paymentTotal = (payment: PaymentDraft) => round2(payment.cash + payment.check + payment.card + payment.transfer);

/** Distribuye un monto entre las facturas más antiguas primero, sin pasar su balance (pagfut descontado si aplica). */
export function distribute(total: number, invoices: CxcPendingInvoice[], useFutureCheck = false): Record<string, number> {
  const result: Record<string, number> = {};
  let remaining = round2(total);
  for (const invoice of [...invoices].sort((left, right) => left.date.localeCompare(right.date) || left.number.localeCompare(right.number))) {
    if (remaining <= 0) break;
    const available = round2(invoice.balance - (useFutureCheck ? invoice.futureCheck : 0));
    if (available <= 0) continue;
    const applied = Math.min(available, remaining);
    result[invoice.number] = round2(applied);
    remaining = round2(remaining - applied);
  }
  return result;
}

export function accountingTotals(lines: Pick<CxcAccountingLine, "debit" | "credit">[]) {
  const debit = round2(lines.reduce((total, line) => total + line.debit, 0));
  const credit = round2(lines.reduce((total, line) => total + line.credit, 0));
  return { debit, credit, balanced: debit === credit };
}

/** Misma regla de la API: vacía o cuadrada por el total del documento, sin débito y crédito en la misma línea. */
export function accountingError(lines: CxcAccountingLine[], total: number): string | undefined {
  if (lines.length === 0) return undefined;
  if (lines.some((line) => !line.account.trim())) return "Cada línea necesita una cuenta.";
  if (lines.some((line) => line.debit < 0 || line.credit < 0 || (line.debit > 0 && line.credit > 0) || line.debit + line.credit <= 0))
    return "Cada línea lleva un débito o un crédito positivo.";
  const totals = accountingTotals(lines);
  if (!totals.balanced) return "Débitos y créditos no cuadran.";
  if (totals.debit !== round2(total)) return "La codificación debe cuadrar por el total del documento.";
  return undefined;
}

export function today(now = new Date()) {
  const local = new Date(now.getTime() - now.getTimezoneOffset() * 60000);
  return local.toISOString().slice(0, 10);
}

export function monthStart(value: string) {
  return `${value.slice(0, 8)}01`;
}

export function formatDate(value: string | null | undefined) {
  if (!value) return "—";
  const [year, month, day] = value.slice(0, 10).split("-");
  return year && month && day ? `${day}/${month}/${year}` : value;
}

export const money = new Intl.NumberFormat("es-DO", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export function parseAmount(value: string): number {
  const normalized = value.replace(/,/g, "").trim();
  if (!normalized) return 0;
  const parsed = Number(normalized);
  return Number.isFinite(parsed) ? parsed : Number.NaN;
}

const units = ["", "UNO", "DOS", "TRES", "CUATRO", "CINCO", "SEIS", "SIETE", "OCHO", "NUEVE", "DIEZ", "ONCE", "DOCE", "TRECE",
  "CATORCE", "QUINCE", "DIECISEIS", "DIECISIETE", "DIECIOCHO", "DIECINUEVE", "VEINTE", "VEINTIUNO", "VEINTIDOS", "VEINTITRES",
  "VEINTICUATRO", "VEINTICINCO", "VEINTISEIS", "VEINTISIETE", "VEINTIOCHO", "VEINTINUEVE"];
const tens = ["", "", "", "TREINTA", "CUARENTA", "CINCUENTA", "SESENTA", "SETENTA", "OCHENTA", "NOVENTA"];
const hundreds = ["", "CIENTO", "DOSCIENTOS", "TRESCIENTOS", "CUATROCIENTOS", "QUINIENTOS", "SEISCIENTOS", "SETECIENTOS",
  "OCHOCIENTOS", "NOVECIENTOS"];

function belowThousand(value: number): string {
  if (value === 100) return "CIEN";
  const hundred = Math.floor(value / 100);
  const rest = value % 100;
  const restText = rest < 30 ? units[rest] : `${tens[Math.floor(rest / 10)]}${rest % 10 ? ` Y ${units[rest % 10]}` : ""}`;
  return [hundreds[hundred], restText].filter(Boolean).join(" ");
}

/** «La suma de» de los recibos legacy (LetNumero): parte entera en letras y centavos /100. */
export function amountInWords(value: number): string {
  const total = round2(Math.abs(value));
  let integer = Math.floor(total);
  const cents = Math.round((total - integer) * 100);
  if (integer === 0) return `CERO CON ${String(cents).padStart(2, "0")}/100`;
  const parts: string[] = [];
  const millions = Math.floor(integer / 1_000_000);
  integer %= 1_000_000;
  const thousands = Math.floor(integer / 1000);
  const rest = integer % 1000;
  if (millions) parts.push(millions === 1 ? "UN MILLON" : `${belowThousand(millions).replace(/UNO$/, "UN")} MILLONES`);
  if (thousands) parts.push(thousands === 1 ? "MIL" : `${belowThousand(thousands).replace(/UNO$/, "UN")} MIL`);
  if (rest) parts.push(belowThousand(rest));
  return `${parts.join(" ")} CON ${String(cents).padStart(2, "0")}/100`;
}
