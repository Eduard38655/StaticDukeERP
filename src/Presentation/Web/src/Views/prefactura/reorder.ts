/** Devuelve una copia de `items` con el elemento de `from` movido a la posición `to`. */
export function moveItem<T>(items: readonly T[], from: number, to: number): T[] {
  if (from === to || from < 0 || from >= items.length || to < 0 || to >= items.length) return [...items];
  const next = [...items];
  const [moved] = next.splice(from, 1);
  next.splice(to, 0, moved);
  return next;
}

/** Fila medida al empezar el arrastre: posición y alto relativos al cuerpo de la tabla. */
export interface RowBox {
  top: number;
  height: number;
}

/**
 * Posición donde caería la fila `from` si su centro estuviera en `center`: cuántas de las
 * demás filas tienen su centro por encima. Las medidas son las del inicio del arrastre.
 */
export function dropIndex(rows: readonly RowBox[], from: number, center: number): number {
  return rows.reduce((count, row, index) => index !== from && row.top + row.height / 2 < center ? count + 1 : count, 0);
}

/** Desplazamiento vertical de la fila `index` para abrir hueco a la fila arrastrada de `from` a `over`. */
export function rowShift(index: number, from: number, over: number, draggedHeight: number): number {
  if (index > from && index <= over) return -draggedHeight;
  if (index < from && index >= over) return draggedHeight;
  return 0;
}
