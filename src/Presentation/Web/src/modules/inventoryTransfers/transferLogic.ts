import { parseDecimal } from "@/modules/inventoryProcesses/processDraft";
import type { TransferCommand } from "./transfersApi";

/** Renglón del borrador: el costo es el de la unidad (precio de transferencia inferido = cospro). */
export interface TransferDraftLine {
  productId: number;
  unitId: number;
  description: string;
  unitName: string;
  factor: number;
  unitCost: number;
  stock: number;
  quantityText: string;
}

export interface TransferDraft {
  date: string;
  originId: string;
  destinationId: string;
  note: string;
  lines: TransferDraftLine[];
}

export const MAX_TRANSFER_LINES = 300;

const round2 = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100;

/** Importe estimado = R(cantidad × costo); el servidor recalcula con el costo vigente. */
export function lineAmount(line: TransferDraftLine): number {
  const quantity = parseDecimal(line.quantityText, 2, { allowZero: false });
  return quantity === null ? 0 : round2(quantity * round2(line.unitCost));
}

export const draftTotal = (lines: TransferDraftLine[]) => round2(lines.reduce((sum, line) => sum + lineAmount(line), 0));

/** Valida el borrador antes de enviar (mismas reglas que la API) y devuelve el primer error o el comando. */
export function buildTransferCommand(draft: TransferDraft): { error: string } | { command: TransferCommand } {
  const originId = Number(draft.originId);
  const destinationId = Number(draft.destinationId);
  if (!draft.date) return { error: "Indica la fecha de la transferencia." };
  if (!Number.isInteger(originId) || originId <= 0 || !Number.isInteger(destinationId) || destinationId <= 0) return { error: "Selecciona el almacén de origen y el de destino." };
  if (originId === destinationId) return { error: "El almacén de destino debe ser distinto del de origen." };
  if (draft.note.length > 100) return { error: "La nota admite hasta 100 caracteres." };
  if (!draft.lines.length) return { error: "Agrega al menos un producto." };
  if (draft.lines.length > MAX_TRANSFER_LINES) return { error: `Máximo ${MAX_TRANSFER_LINES} renglones por transferencia.` };
  const seen = new Set<number>();
  const lines: TransferCommand["lines"] = [];
  for (const line of draft.lines) {
    if (seen.has(line.productId)) return { error: `El producto ${line.productId} está repetido.` };
    seen.add(line.productId);
    const quantity = parseDecimal(line.quantityText, 2, { allowZero: false });
    if (quantity === null || quantity <= 0) return { error: `Revisa la cantidad de ${line.description} (positiva, hasta dos decimales).` };
    lines.push({ productId: line.productId, unitId: line.unitId, quantity });
  }
  return { command: { date: draft.date, originId, destinationId, note: draft.note.trim(), lines } };
}

/** Advertencia (no bloqueante): el procedimiento legacy no valida existencia en el almacén de origen. */
export function stockWarnings(lines: TransferDraftLine[]): string[] {
  return lines.flatMap((line) => {
    const quantity = parseDecimal(line.quantityText, 2, { allowZero: false });
    return quantity !== null && quantity * line.factor > line.stock
      ? [`${line.description}: la cantidad (${quantity} × ${line.factor}) supera la existencia del almacén de origen (${line.stock}).`]
      : [];
  });
}

export const receptionLabel = (status: number) => status === 1 ? "Recibida" : status === 0 ? "Pendiente de recepción" : `Estado ${status}`;
