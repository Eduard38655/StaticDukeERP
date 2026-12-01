import { useSyncExternalStore } from "react";

/** Móvil y tablet (< xl): las pantallas que usan la hoja de selección a pantalla completa. */
const COMPACT_VIEWPORT_QUERY = "(max-width: 1279px)";
/** Lo anterior más cualquier pantalla táctil (tablet horizontal de 1280 px o más, iPad Pro). */
const COMPACT_OR_TOUCH_QUERY = "(max-width: 1279px), (pointer: coarse)";

function subscribe(query: string) {
  return (onChange: () => void) => {
    if (typeof window.matchMedia !== "function") return () => {};
    const media = window.matchMedia(query);
    media.addEventListener("change", onChange);
    return () => media.removeEventListener("change", onChange);
  };
}

const subscribeCompactViewport = subscribe(COMPACT_VIEWPORT_QUERY);
const subscribeCompactOrTouch = subscribe(COMPACT_OR_TOUCH_QUERY);

/**
 * `includeTouch`: también en pantallas táctiles anchas, donde el desplegable de escritorio queda
 * angosto y difícil de tocar. Por defecto solo cuenta el ancho (< xl).
 */
export function useCompactViewport({ includeTouch = false }: { includeTouch?: boolean } = {}) {
  const query = includeTouch ? COMPACT_OR_TOUCH_QUERY : COMPACT_VIEWPORT_QUERY;
  return useSyncExternalStore(
    includeTouch ? subscribeCompactOrTouch : subscribeCompactViewport,
    () => typeof window.matchMedia === "function" && window.matchMedia(query).matches,
    () => false,
  );
}
