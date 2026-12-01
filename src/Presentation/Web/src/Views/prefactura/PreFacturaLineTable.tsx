import { useEffect, useLayoutEffect, useRef, useState, type CSSProperties, type KeyboardEvent, type PointerEvent } from "react";
import { FiArrowDown, FiArrowUp, FiTrash2 } from "react-icons/fi";
import { MdDragIndicator } from "react-icons/md";
import { calculateLine } from "@/modules/preInvoices/preInvoiceCalculations";
import { AmountInput, money, number, type DraftLine } from "../facturas/components/facturacionShared";
import { dropIndex, rowShift, type RowBox } from "./reorder";

/** Franja (px) junto al borde del área con scroll donde el arrastre desplaza la lista. */
const AUTO_SCROLL_EDGE = 64;
/** Velocidad máxima del auto-scroll, en px por milisegundo (igual en pantallas de 60 o 120 Hz). */
const AUTO_SCROLL_MAX_SPEED = 1;
const SETTLE_MS = 220;
const SETTLE_EASING = "cubic-bezier(.2,.8,.2,1)";

interface DragSession {
  pointerId: number;
  productId: number;
  from: number;
  over: number;
  /** Filas medidas al empezar, relativas al cuerpo de la tabla (no cambian con el scroll). */
  rows: RowBox[];
  startY: number;
  lastY: number;
  scroller: HTMLElement;
  startScroll: number;
  frame: number;
  lastFrameTime: number;
  /** Quita el listener de Esc registrado mientras dura el arrastre. */
  stopListening: () => void;
}

interface DragView {
  productId: number;
  from: number;
  over: number;
  offset: number;
  height: number;
}

function findScroller(element: HTMLElement): HTMLElement {
  for (let current = element.parentElement; current; current = current.parentElement) {
    const { overflowY } = getComputedStyle(current);
    if ((overflowY === "auto" || overflowY === "scroll") && current.scrollHeight > current.clientHeight) return current;
  }
  return (document.scrollingElement as HTMLElement | null) ?? document.documentElement;
}

function visibleBounds(scroller: HTMLElement) {
  if (scroller === document.scrollingElement || scroller === document.documentElement) return { top: 0, bottom: window.innerHeight };
  const rect = scroller.getBoundingClientRect();
  return { top: Math.max(rect.top, 0), bottom: Math.min(rect.bottom, window.innerHeight) };
}

const prefersReducedMotion = () => window.matchMedia?.("(prefers-reduced-motion: reduce)").matches ?? false;

const CHIP = "inline-flex items-center rounded-full px-2 py-0.5 text-[11px] font-semibold leading-4 tabular-nums";

/** Chips de la línea: código (azul), ITBIS/Exento (suave) y existencia (verde, o roja si no alcanza). */
function LineChips({ line, readOnly }: { line: DraftLine; readOnly: boolean }) {
  const shortOfStock = line.stock < line.quantity;
  return (
    <span className="flex flex-wrap items-center gap-1.5">
      <span className={`${CHIP} bg-primary font-mono text-white`} title="Código del producto">{line.productId}</span>
      <span className={`${CHIP} font-medium ${line.taxable ? "bg-emerald-50 text-emerald-700" : "bg-amber-50 text-amber-700"}`}>{line.taxable ? "ITBIS incluido" : "Exento"}</span>
      {!readOnly ? (
        <span className={`${CHIP} ${shortOfStock ? "bg-red-50 text-destructive" : "bg-emerald-600 text-white"}`} title={shortOfStock ? "La cantidad supera la existencia disponible" : undefined}>Disp. {number.format(line.stock)}</span>
      ) : null}
    </span>
  );
}

/**
 * Productos de la pre-factura: tarjetas en teléfono y tabla desde md (con scroll horizontal
 * en móvil). Las filas se reordenan arrastrando el asa con ratón o dedo: la fila levantada sigue
 * al puntero, las demás le abren hueco y al soltar se acomoda en su lugar. Con el asa enfocada,
 * las flechas, Inicio y Fin mueven la fila; Esc cancela un arrastre. El orden se guarda como
 * `numord` en el detalle.
 */
export function PreFacturaLineTable({ lines, updateLine, removeLine, moveLine, readOnly = false }: {
  lines: DraftLine[];
  updateLine: (id: number, changes: Partial<DraftLine>) => void;
  removeLine: (id: number) => void;
  moveLine: (from: number, to: number) => void;
  readOnly?: boolean;
}) {
  const bodyRef = useRef<HTMLTableSectionElement>(null);
  const session = useRef<DragSession | null>(null);
  // Posición visible de cada fila justo antes de un cambio de orden, para animarlo (FLIP).
  const positionsBefore = useRef<Map<number, number> | null>(null);
  // Asa que debe recuperar el foco tras moverse con el teclado (React puede reinsertar la fila).
  const refocusId = useRef<number | null>(null);
  const [drag, setDrag] = useState<DragView | null>(null);
  const [announcement, setAnnouncement] = useState("");

  const describe = (productId: number) => lines.find((line) => line.productId === productId)?.description ?? "Producto";

  const capturePositions = () => {
    const body = bodyRef.current;
    if (!body) return;
    const bodyTop = body.getBoundingClientRect().top;
    positionsBefore.current = new Map(Array.from(body.rows, (row) => [Number(row.dataset.productId), row.getBoundingClientRect().top - bodyTop]));
  };

  // Tras reordenar o quitar, cada fila arranca donde se veía y se desliza a su nuevo lugar.
  useLayoutEffect(() => {
    const body = bodyRef.current;
    const previous = positionsBefore.current;
    positionsBefore.current = null;
    if (refocusId.current !== null) {
      body?.querySelector<HTMLButtonElement>(`[data-drag-handle="${refocusId.current}"]`)?.focus({ preventScroll: true });
      refocusId.current = null;
    }
    if (!body || !previous || prefersReducedMotion()) return;

    const rows = Array.from(body.rows);
    rows.forEach((row) => { row.style.transition = "none"; row.style.transform = ""; });
    const bodyTop = body.getBoundingClientRect().top;
    const moving = rows.filter((row) => {
      const before = previous.get(Number(row.dataset.productId));
      const delta = before === undefined ? 0 : before - (row.getBoundingClientRect().top - bodyTop);
      if (Math.abs(delta) < 0.5) { row.style.transition = ""; return false; }
      row.style.transform = `translateY(${delta}px)`;
      return true;
    });
    if (moving.length === 0) return;
    body.getBoundingClientRect();
    moving.forEach((row) => {
      row.style.transition = `transform ${SETTLE_MS}ms ${SETTLE_EASING}`;
      row.style.transform = "";
      window.setTimeout(() => { if (!row.style.transform) row.style.transition = ""; }, SETTLE_MS + 40);
    });
  }, [lines]);

  useEffect(() => () => {
    if (!session.current) return;
    cancelAnimationFrame(session.current.frame);
    session.current.stopListening();
  }, []);

  const updateDrag = () => {
    const current = session.current;
    if (!current) return;
    const { rows, from } = current;
    const origin = rows[from];
    const last = rows[rows.length - 1];
    const raw = current.lastY - current.startY + (current.scroller.scrollTop - current.startScroll);
    // La fila no sale de los límites de la tabla.
    const offset = Math.min(Math.max(raw, rows[0].top - origin.top), last.top + last.height - origin.top - origin.height);
    current.over = dropIndex(rows, from, origin.top + origin.height / 2 + offset);
    setDrag({ productId: current.productId, from, over: current.over, offset, height: origin.height });
  };

  // Cerca del borde superior/inferior del área con scroll, la lista se desplaza sola.
  const autoScroll = (time: number) => {
    const current = session.current;
    if (!current) return;
    const elapsed = current.lastFrameTime ? Math.min(time - current.lastFrameTime, 50) : 16;
    current.lastFrameTime = time;
    const { top, bottom } = visibleBounds(current.scroller);
    const distance = current.lastY < top + AUTO_SCROLL_EDGE
      ? current.lastY - (top + AUTO_SCROLL_EDGE)
      : current.lastY > bottom - AUTO_SCROLL_EDGE ? current.lastY - (bottom - AUTO_SCROLL_EDGE) : 0;
    if (distance !== 0) {
      const step = Math.sign(distance) * Math.max(1, Math.round(Math.min(1, Math.abs(distance) / AUTO_SCROLL_EDGE) * AUTO_SCROLL_MAX_SPEED * elapsed));
      const before = current.scroller.scrollTop;
      current.scroller.scrollTop += step;
      if (current.scroller.scrollTop !== before) updateDrag();
    }
    current.frame = requestAnimationFrame(autoScroll);
  };

  const startDrag = (event: PointerEvent<HTMLButtonElement>, index: number, productId: number) => {
    const body = bodyRef.current;
    if (readOnly || session.current || !body || (event.pointerType === "mouse" && event.button !== 0)) return;
    event.preventDefault();
    event.currentTarget.setPointerCapture(event.pointerId);
    const bodyTop = body.getBoundingClientRect().top;
    const rows = Array.from(body.rows, (row) => {
      const rect = row.getBoundingClientRect();
      return { top: rect.top - bodyTop, height: rect.height };
    });
    const scroller = findScroller(body);
    // Esc cancela el arrastre y la fila vuelve a su lugar.
    const cancelOnEscape = (keyEvent: globalThis.KeyboardEvent) => {
      if (keyEvent.key !== "Escape") return;
      keyEvent.preventDefault();
      finishDrag(false);
    };
    window.addEventListener("keydown", cancelOnEscape);
    session.current = {
      pointerId: event.pointerId, productId, from: index, over: index, rows, startY: event.clientY, lastY: event.clientY, scroller, startScroll: scroller.scrollTop, frame: 0, lastFrameTime: 0,
      stopListening: () => window.removeEventListener("keydown", cancelOnEscape),
    };
    session.current.frame = requestAnimationFrame(autoScroll);
    navigator.vibrate?.(8);
    updateDrag();
  };

  const moveDrag = (event: PointerEvent<HTMLButtonElement>) => {
    const current = session.current;
    if (!current || event.pointerId !== current.pointerId) return;
    current.lastY = event.clientY;
    updateDrag();
  };

  const finishDrag = (commit: boolean) => {
    const current = session.current;
    if (!current) return;
    session.current = null;
    cancelAnimationFrame(current.frame);
    current.stopListening();
    if (commit && current.over !== current.from) {
      capturePositions();
      moveLine(current.from, current.over);
      setAnnouncement(`${describe(current.productId)} movido a la posición ${current.over + 1} de ${current.rows.length}.`);
    }
    setDrag(null);
  };

  const handleKey = (event: KeyboardEvent<HTMLButtonElement>, index: number, productId: number) => {
    if (session.current) return;
    const targets: Record<string, number> = { ArrowUp: index - 1, ArrowDown: index + 1, Home: 0, End: lines.length - 1 };
    const target = targets[event.key];
    if (readOnly || target === undefined) return;
    event.preventDefault();
    if (target < 0 || target >= lines.length || target === index) return;
    capturePositions();
    refocusId.current = productId;
    moveLine(index, target);
    setAnnouncement(`${describe(productId)} movido a la posición ${target + 1} de ${lines.length}.`);
  };

  const remove = (productId: number) => {
    capturePositions();
    removeLine(productId);
  };

  const moveByButton = (index: number, target: number, productId: number) => {
    if (readOnly || target < 0 || target >= lines.length) return;
    moveLine(index, target);
    setAnnouncement(`${describe(productId)} movido a la posición ${target + 1} de ${lines.length}.`);
  };

  return (
    <>
    {/* Teléfono (< 32rem): una tarjeta por producto, como en Pedido y Cotización (QA-UI-009); el orden se
        cambia con Subir/Bajar porque el asa de arrastre solo existe en la tabla. Las tablets Android en
        vertical suelen medir 600-767 px (menos que md), así que la tabla empieza en 32rem y no en md. */}
    <ul className="grid grid-cols-1 gap-2.5 p-3 min-[32rem]:hidden" aria-label="Productos de la pre-factura">
      {lines.map((line, index) => {
        const lineTotals = calculateLine(line);
        return (
          <li key={line.productId} className="flex min-w-0 flex-col gap-2 rounded-xl border border-border bg-card p-3 shadow-sm">
            <div className="flex items-start justify-between gap-2">
              <div className="flex min-w-0 flex-col gap-1.5">
                <span className="flex items-center gap-1.5">
                  <span className="font-mono text-[11px] text-muted-foreground">#{index + 1}</span>
                  <LineChips line={line} readOnly={readOnly} />
                </span>
                <p className="line-clamp-3 break-words text-sm font-medium leading-snug" title={line.description}>{line.description}</p>
              </div>
              <button disabled={readOnly} type="button" onClick={() => removeLine(line.productId)} className="-mr-1 -mt-1 grid size-11 shrink-0 place-items-center rounded-lg text-red-600 hover:bg-red-50 active:bg-red-100 disabled:opacity-40" aria-label={`Quitar ${line.description}`}><FiTrash2 className="size-4" /></button>
            </div>
            <div className="grid grid-cols-3 gap-2">
              <label className="block min-w-0"><span className="mb-1 block text-xs font-medium text-foreground">Cantidad{line.unit ? <span className="font-normal text-muted-foreground"> · {line.unit}</span> : null}</span><input disabled={readOnly} aria-label={`Cantidad de ${line.description}`} type="number" inputMode="decimal" min={0.01} step="0.01" value={line.quantity === 0 ? "" : line.quantity} onChange={(event) => updateLine(line.productId, { quantity: Number(event.target.value) })} className="w-full min-w-0 text-right tabular-nums" /></label>
              <label className="block min-w-0"><span className="mb-1 block text-xs font-medium text-foreground">Precio</span><AmountInput disabled={readOnly} aria-label={`Precio de ${line.description}`} value={line.unitPrice} onChange={(unitPrice) => updateLine(line.productId, { unitPrice })} placeholder="0" className="w-full min-w-0 text-right tabular-nums" /></label>
              <label className="block min-w-0"><span className="mb-1 block text-xs font-medium text-foreground">Desc%</span><input disabled={readOnly} aria-label={`Descuento de ${line.description}`} type="number" inputMode="decimal" min={0} max={100} step="0.01" value={line.discountPercent === 0 ? "" : line.discountPercent} onChange={(event) => updateLine(line.productId, { discountPercent: Number(event.target.value) })} placeholder="0" className="w-full min-w-0 text-right tabular-nums" /></label>
            </div>
            <div className="flex items-center justify-between gap-2 border-t border-border pt-2">
              {!readOnly && lines.length > 1 ? (
                <div className="flex gap-1">
                  <button type="button" disabled={index === 0} onClick={() => moveByButton(index, index - 1, line.productId)} className="grid size-11 place-items-center rounded-lg border border-border text-muted-foreground active:bg-muted disabled:opacity-30" aria-label={`Subir ${line.description}`}><FiArrowUp aria-hidden="true" /></button>
                  <button type="button" disabled={index === lines.length - 1} onClick={() => moveByButton(index, index + 1, line.productId)} className="grid size-11 place-items-center rounded-lg border border-border text-muted-foreground active:bg-muted disabled:opacity-30" aria-label={`Bajar ${line.description}`}><FiArrowDown aria-hidden="true" /></button>
                </div>
              ) : <span className="text-xs text-muted-foreground">Importe</span>}
              <span className="text-right tabular-nums">
                <strong className="block text-base font-semibold">{money.format(lineTotals.total)}</strong>
                {lineTotals.discount > 0 ? <span className="block text-[11px] text-emerald-700">−{money.format(lineTotals.discount)}</span> : null}
              </span>
            </div>
          </li>
        );
      })}
    </ul>
    <div className="relative hidden max-w-full overflow-x-auto min-[32rem]:block">
      {/* Columnas compactas para que la tabla completa (con Quitar) quepa en tablet vertical y horizontal
          (~690 px útiles con el menú lateral). Por debajo de md (tablet Android angosta) se achican las columnas
          y el padding; si aun así no entra, la tabla se desplaza en horizontal. En teléfono, tarjetas. */}
      <table className={`w-full md:min-w-[600px] border-separate border-spacing-0 text-[13px] [&_input:not([type=checkbox])]:min-h-8 [&_input:not([type=checkbox])]:rounded-lg [&_input:not([type=checkbox])]:px-2 [&_input:not([type=checkbox])]:py-1 [&_td]:px-2 [&_td]:py-1.5 [&_th]:px-2 [&_th]:py-2 max-md:[&_td]:px-1.5 max-md:[&_th]:px-1.5 ${drag ? "select-none [&_*]:cursor-grabbing" : ""}`}>
        <thead>
          <tr>
            <th className="w-14 !pl-3">#</th>
            <th>Producto</th>
            <th className="w-[4.5rem] text-right md:w-24"><span className="md:hidden" title="Cantidad">Cant.</span><span className="max-md:hidden">Cantidad</span></th>
            <th className="w-28 text-right">Precio</th>
            <th className="w-[3.75rem] whitespace-nowrap text-right md:w-[4.5rem]">Desc%</th>
            <th className="text-right md:w-28">Importe</th>
            <th className="w-11"><span className="sr-only">Quitar</span></th>
          </tr>
        </thead>
        <tbody ref={bodyRef}>
          {lines.map((line, index) => {
            const lineTotals = calculateLine(line);
            const dragging = drag?.productId === line.productId;
            const shift = drag ? (dragging ? drag.offset : rowShift(index, drag.from, drag.over, drag.height)) : 0;
            const style: CSSProperties | undefined = dragging || shift !== 0 ? { transform: `translate3d(0, ${shift}px, 0)${dragging ? " scale(1.01)" : ""}` } : undefined;
            // Numeración en vivo: refleja dónde quedará cada fila si se suelta ahora.
            const position = dragging && drag ? drag.over : shift < 0 ? index - 1 : shift > 0 ? index + 1 : index;
            return (
              <tr
                key={line.productId}
                data-product-id={line.productId}
                style={style}
                className={dragging
                  ? "relative z-10 bg-card shadow-[0_14px_32px_-10px_rgb(23_32_51/30%),0_0_0_1px_color-mix(in_srgb,var(--color-primary)_40%,transparent)] transition-shadow duration-150 [&>td]:border-transparent"
                  : "transition-[transform,background-color] duration-200 ease-[cubic-bezier(.2,.8,.2,1)] motion-reduce:transition-none"}
              >
                <td className="!pl-1">
                  <div className="flex items-center gap-0.5">
                    {!readOnly ? (
                      <button
                        type="button"
                        data-drag-handle={line.productId}
                        onPointerDown={(event) => startDrag(event, index, line.productId)}
                        onPointerMove={moveDrag}
                        onPointerUp={() => finishDrag(true)}
                        onPointerCancel={() => finishDrag(false)}
                        onLostPointerCapture={() => finishDrag(true)}
                        onKeyDown={(event) => handleKey(event, index, line.productId)}
                        className={`grid h-9 w-7 shrink-0 touch-none select-none place-items-center rounded-md outline-none hover:bg-muted hover:text-foreground focus-visible:bg-primary/[.08] focus-visible:text-primary focus-visible:ring-2 focus-visible:ring-primary/40 ${dragging ? "cursor-grabbing bg-primary/[.08] text-primary" : "cursor-grab text-muted-foreground/70"}`}
                        aria-label={`Mover ${line.description}, posición ${index + 1} de ${lines.length}. Usa las flechas arriba y abajo.`}
                        title="Arrastra para cambiar el orden"
                      >
                        <MdDragIndicator className="size-[18px]" aria-hidden="true" />
                      </button>
                    ) : null}
                    <span className={`min-w-4 font-mono text-xs tabular-nums ${dragging ? "font-semibold text-primary" : "text-muted-foreground"}`}>{position + 1}</span>
                  </div>
                </td>
                <td className="min-w-24 md:min-w-40">
                  <LineChips line={line} readOnly={readOnly} />
                  <span className="mt-1 line-clamp-3 font-medium leading-snug" title={line.description}>{line.description}</span>
                </td>
                <td className="text-right"><input disabled={readOnly} aria-label={`Cantidad de ${line.description}`} type="number" inputMode="decimal" min={0.01} step="0.01" value={line.quantity === 0 ? "" : line.quantity} onChange={(event) => updateLine(line.productId, { quantity: Number(event.target.value) })} className="w-14 text-right tabular-nums md:w-16" /></td>
                <td className="text-right"><AmountInput disabled={readOnly} aria-label={`Precio de ${line.description}`} value={line.unitPrice} onChange={(unitPrice) => updateLine(line.productId, { unitPrice })} placeholder="0" className="w-24 text-right tabular-nums" /></td>
                <td className="text-right"><input disabled={readOnly} aria-label={`Descuento de ${line.description}`} type="number" inputMode="decimal" min={0} max={100} step="0.01" value={line.discountPercent === 0 ? "" : line.discountPercent} onChange={(event) => updateLine(line.productId, { discountPercent: Number(event.target.value) })} placeholder="0" className="w-12 text-right tabular-nums md:w-14" /></td>
                <td className="whitespace-nowrap text-right tabular-nums">
                  <span className="block font-semibold">{money.format(lineTotals.total)}</span>
                  {lineTotals.discount > 0 ? <span className="block text-[11px] text-emerald-700">−{money.format(lineTotals.discount)}</span> : null}
                </td>
                <td className="!pr-2 max-md:!pr-1">
                  <button disabled={readOnly} type="button" onClick={() => remove(line.productId)} className="grid size-8 place-items-center rounded-lg text-red-600 hover:bg-red-50 hover:text-red-700 focus-visible:text-red-700 active:bg-red-100 disabled:opacity-40 pointer-coarse:size-11" aria-label={`Quitar ${line.description}`}><FiTrash2 /></button>
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
      {!readOnly && lines.length > 1 ? (
        <p className="flex items-center gap-1 px-3 py-1.5 text-[11px] text-muted-foreground">
          <MdDragIndicator className="size-3.5" aria-hidden="true" />
          <span>Arrastra el asa para cambiar el orden<span className="hidden [@media(pointer:fine)]:inline">; con el asa enfocada también puedes usar las flechas ↑ ↓</span>.</span>
        </p>
      ) : null}
    </div>
    <p className="sr-only" aria-live="assertive">{announcement}</p>
    </>
  );
}
