import { useLayoutEffect, useRef, type ReactNode, type TableHTMLAttributes } from "react";
import { useCardsLayout, type CardsBreakpoint } from "./useCardsLayout";

// =========================================================
// TABLA RESPONSIVA (QA-UI-008)
// En escritorio es la misma <table> de siempre. Por debajo del corte cada fila pasa a ser una
// tarjeta: la primera columna es el título, el resto se muestra como «etiqueta: valor» (la etiqueta
// sale del <th> de esa columna) y la columna de acciones queda al pie con botones de 44 px.
// No hace falta reescribir las celdas: basta con cambiar <table> por <ResponsiveTable>.
// =========================================================

const ACTIONS_HEADER = /^(acci[oó]n|acciones|opciones)$/i;

function isActionsHeader(th: HTMLTableCellElement | undefined): boolean {
  if (!th) return false;
  if (th.dataset.role === "actions") return true;
  const text = (th.textContent ?? "").trim();
  return text === "" || ACTIONS_HEADER.test(text) || th.querySelector(".sr-only") !== null;
}

/** Copia el texto de cada <th> al data-label de las celdas y marca título, acciones y filas de estado. */
function labelCells(table: HTMLTableElement) {
  const headers = Array.from(table.tHead?.rows[0]?.cells ?? []) as HTMLTableCellElement[];
  const labels = headers.map((th) => (th.dataset.label ?? th.textContent ?? "").trim());
  const actionsIndex = isActionsHeader(headers[headers.length - 1]) ? headers.length - 1 : -1;
  for (const body of Array.from(table.tBodies)) {
    for (const row of Array.from(body.rows)) {
      let column = 0;
      for (const cell of Array.from(row.cells)) {
        const span = cell.colSpan || 1;
        // data-card en la celda manda: "title", "actions", "full", "hide" o "field" (etiqueta: valor).
        const role = cell.dataset.card
          ?? (span > 1 && span >= headers.length - 1 ? "full"
            : column === 0 ? "title"
              : column === actionsIndex ? "actions"
                : "field");
        setAttribute(cell, "data-role", role);
        setAttribute(cell, "data-label", labels[column] ?? "");
        column += span;
      }
    }
  }
}

// Solo escribe si cambia, para no disparar el MutationObserver en bucle.
function setAttribute(element: Element, name: string, value: string) {
  if (element.getAttribute(name) !== value) element.setAttribute(name, value);
}

interface ResponsiveTableProps extends TableHTMLAttributes<HTMLTableElement> {
  /** Corte por debajo del cual se ven tarjetas: md (768 px) o lg (1024 px, para tablas muy anchas). */
  cardsBelow?: CardsBreakpoint;
  /** Clases del contenedor (por defecto, el scroll horizontal de escritorio). */
  wrapperClassName?: string;
  children: ReactNode;
}

export function ResponsiveTable({
  cardsBelow = "md",
  wrapperClassName = "min-h-0 overflow-x-auto",
  className,
  children,
  ...tableProps
}: ResponsiveTableProps) {
  const tableRef = useRef<HTMLTableElement>(null);
  const cards = useCardsLayout(cardsBelow);

  useLayoutEffect(() => {
    const table = tableRef.current;
    if (!table) return;
    labelCells(table);
    if (typeof MutationObserver === "undefined") return;
    const observer = new MutationObserver(() => labelCells(table));
    observer.observe(table, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ["data-card"] });
    return () => observer.disconnect();
  }, []);

  return (
    <div className={`responsive-table ${wrapperClassName}`} data-cards-active={cards ? "" : undefined}>
      <table ref={tableRef} className={`rt-table ${className ?? ""}`} {...tableProps}>
        {children}
      </table>
    </div>
  );
}
