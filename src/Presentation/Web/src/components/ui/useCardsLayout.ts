import { useSyncExternalStore } from "react";

// Cortes por debajo de los cuales ResponsiveTable muestra tarjetas: md (768 px) o lg (1024 px).
const QUERIES = {
  md: "(max-width: 47.99rem)",
  lg: "(max-width: 63.99rem)",
} as const;

export type CardsBreakpoint = keyof typeof QUERIES;

// Una suscripción estable por consulta, para que useSyncExternalStore no se vuelva a suscribir en cada render.
const subscriptions = new Map<string, (onChange: () => void) => () => void>();

function subscribeTo(query: string) {
  let subscribe = subscriptions.get(query);
  if (!subscribe) {
    subscribe = (onChange) => {
      if (typeof window === "undefined" || typeof window.matchMedia !== "function") return () => {};
      const media = window.matchMedia(query);
      media.addEventListener("change", onChange);
      return () => media.removeEventListener("change", onChange);
    };
    subscriptions.set(query, subscribe);
  }
  return subscribe;
}

/** ¿Está ResponsiveTable mostrándose como tarjetas con este corte? */
export function useCardsLayout(breakpoint: CardsBreakpoint = "md"): boolean {
  const query = QUERIES[breakpoint];
  return useSyncExternalStore(
    subscribeTo(query),
    () => typeof window !== "undefined" && typeof window.matchMedia === "function" && window.matchMedia(query).matches,
    () => false,
  );
}
