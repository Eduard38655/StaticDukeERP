// =========================================================
// ERROR DE CARGA DE UN LISTADO (QA-UI-003)
// Los stores de listados guardan `error` como texto, y así lo siguen leyendo diálogos y formularios.
// Para que ErrorNotice muestre también el código de seguimiento (traceId) y decida si ofrecer
// Reintentar, la carga del listado guarda además la causa, emparejada con el texto que puso en `error`.
// Si después otra acción (crear, eliminar…) cambia `error`, el texto ya no coincide y se muestra
// solo el texto nuevo: nunca un traceId de un fallo anterior.
// =========================================================

export interface ErrorCarga {
  texto: string;
  causa: unknown;
}

export const errorCarga = (texto: string, causa: unknown): ErrorCarga => ({ texto, causa });

/** Lo que conviene pasar a ErrorNotice: la causa si `error` sigue siendo el de la carga; si no, el texto. */
export function errorParaAviso(error: string | null | undefined, detalle: ErrorCarga | null | undefined): unknown {
  if (!error) return null;
  return detalle && detalle.texto === error ? detalle.causa : error;
}

/** Para el catch de la carga: empareja el texto que quedó en `error` con su causa. */
export const errorCargaDe = (texto: string | null, causa: unknown): ErrorCarga | null =>
  texto ? errorCarga(texto, causa) : null;
