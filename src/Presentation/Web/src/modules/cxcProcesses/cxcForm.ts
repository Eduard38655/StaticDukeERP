import type { CxcSlug } from "@/modules/security/routes/cxc";
import type { CxcAccountingLine } from "./cxcProcessesApi";
import { parseAmount, today } from "./cxcProcessLogic";

/** Estado del formulario y armado del comando JSON de cada proceso CxC. */
export interface AccountingDraft { account: string; debit: string; credit: string }

export const toDraft = (lines: CxcAccountingLine[]): AccountingDraft[] =>
  lines.map((line) => ({ account: line.account, debit: line.debit ? line.debit.toFixed(2) : "", credit: line.credit ? line.credit.toFixed(2) : "" }));

export const fromDraft = (lines: AccountingDraft[]): CxcAccountingLine[] =>
  lines.filter((line) => line.account.trim() || parseAmount(line.debit) || parseAmount(line.credit))
    .map((line, index) => ({ account: line.account.trim(), debit: parseAmount(line.debit) || 0, credit: parseAmount(line.credit) || 0,
      order: index + 1, description: "" }));

export interface ApplicationDraft { amount: string; discount: string; charge: string; isr: string; itbis: string }
export interface LineDraft { description: string; quantity: string; price: string; discount: string; taxable: boolean }

export interface FormState {
  date: string; dueDate: string; depositDate: string; customerId: string; customerName: string; sellerId: string;
  reference: string; concept: string; note: string; comment: string; ncfType: string; currency: string; rate: string;
  cash: string; check: string; card: string; transfer: string; checkNumber: string; bankName: string; bankId: string;
  accountId: string; checkAmount: string; charge: string; noteType: string; affectsItbis: boolean; generateNcf: boolean;
  typeId: string; receivedFrom: string; applications: Record<string, ApplicationDraft>; lines: LineDraft[];
}

export const emptyApplication: ApplicationDraft = { amount: "", discount: "", charge: "", isr: "", itbis: "" };

export const initialState = (): FormState => ({
  date: today(), dueDate: "", depositDate: today(), customerId: "", customerName: "", sellerId: "", reference: "", concept: "",
  note: "", comment: "", ncfType: "", currency: "1", rate: "1", cash: "", check: "", card: "", transfer: "", checkNumber: "",
  bankName: "", bankId: "", accountId: "", checkAmount: "", charge: "", noteType: "2", affectsItbis: true, generateNcf: true,
  typeId: "1", receivedFrom: "", applications: {}, lines: [{ description: "", quantity: "1", price: "", discount: "", taxable: true }],
});

export const n = (value: string) => parseAmount(value) || 0;
export const usesInvoices = (slug: CxcSlug) => slug === "recibos-ingresos" || slug === "notas-debito-credito" || slug === "cheques-futuros";
export const usesPayment = (slug: CxcSlug) => slug === "recibos-ingresos" || slug === "otros-ingresos" || slug === "cobros-adelantado";

/** Arma el comando JSON de la API; los totales los calcula siempre el servidor. */
export function buildCommand(slug: CxcSlug, state: FormState, accounting: AccountingDraft[] | null) {
  const payment = { cash: n(state.cash), check: n(state.check), card: n(state.card), transfer: n(state.transfer) };
  const applied = Object.entries(state.applications).filter(([, draft]) => n(draft.amount) > 0);
  const acc = accounting === null ? null : fromDraft(accounting);
  const seller = state.sellerId ? Number(state.sellerId) : null;
  switch (slug) {
    case "recibos-ingresos":
      return { date: state.date, customerId: Number(state.customerId), sellerId: seller, reference: state.reference, note: state.note,
        comment: state.comment, currency: Number(state.currency), rate: n(state.rate), payment, checkNumber: state.checkNumber,
        bankName: state.bankName, futureCheck: "", applications: applied.map(([invoiceNumber, draft]) => ({ invoiceNumber,
          amount: n(draft.amount), discount: n(draft.discount), charge: n(draft.charge), isrRetention: n(draft.isr), itbisRetention: n(draft.itbis) })) };
    case "notas-debito-credito":
      return { date: state.date, type: Number(state.noteType), customerId: Number(state.customerId), sellerId: seller,
        reference: state.reference, concept: state.concept, affectsItbis: state.affectsItbis, generateNcf: state.generateNcf,
        applications: applied.slice(0, 1).map(([invoiceNumber, draft]) => ({ invoiceNumber, amount: n(draft.amount) })), accounting: acc };
    case "cheques-futuros":
      return { date: state.date, depositDate: state.depositDate, customerId: Number(state.customerId), sellerId: seller,
        bankId: Number(state.bankId), checkNumber: Number(state.checkNumber), reference: state.reference, currency: Number(state.currency),
        rate: n(state.rate), applications: applied.map(([invoiceNumber, draft]) => ({ invoiceNumber, amount: n(draft.amount) })) };
    case "otros-ingresos":
      return { date: state.date, receivedFrom: state.receivedFrom, reference: state.reference, concept: state.concept,
        typeId: Number(state.typeId), currency: Number(state.currency), rate: n(state.rate), payment, accounting: acc };
    case "cobros-adelantado":
      return { date: state.date, customerId: Number(state.customerId), reference: state.reference, concept: state.concept,
        currency: Number(state.currency), rate: n(state.rate), payment, accounting: acc };
    case "cheques-devueltos":
      return { date: state.date, customerId: Number(state.customerId), sellerId: seller, accountId: Number(state.accountId),
        bankId: Number(state.bankId), checkNumber: state.checkNumber, checkAmount: n(state.checkAmount), charge: n(state.charge),
        concept: state.concept, currency: Number(state.currency), rate: n(state.rate), accounting: acc };
    case "registros-facturas":
      return { date: state.date, dueDate: state.dueDate || null, customerId: Number(state.customerId), sellerId: seller,
        reference: state.reference, ncfType: state.ncfType, concept: state.concept, currency: Number(state.currency), rate: n(state.rate),
        lines: state.lines.filter((line) => line.description.trim()).map((line) => ({ description: line.description,
          quantity: n(line.quantity), price: n(line.price), discount: n(line.discount), taxable: line.taxable })), accounting: acc };
  }
}

