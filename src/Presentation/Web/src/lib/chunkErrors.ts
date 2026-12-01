import { lazy, type ComponentType } from "react";

// =========================================================
// CHUNKS QUE NO CARGAN (QA-UI-031)
// Una pantalla diferida (lazy) puede fallar al importarse por dos motivos: la red se cortó, o se
// desplegó una versión nueva y la pestaña abierta pide un archivo con hash que ya no existe. En el
// segundo caso solo sirve recargar la página; se hace una vez, y si vuelve a fallar se muestra el
// error dentro del shell (RouteErrorBoundary) en vez de dejar la pantalla en blanco.
// =========================================================

const RELOAD_KEY = "dukeerp-recarga-por-chunk";
const RELOAD_WINDOW_MS = 60_000;

/** ¿Es el error de un import() dinámico o de una precarga de Vite que no llegó? */
export function isChunkLoadError(error: unknown): boolean {
  if (!(error instanceof Error)) return false;
  return /Failed to fetch dynamically imported module|error loading dynamically imported module|Importing a module script failed|Unable to preload CSS|ChunkLoadError|Loading chunk [\w-]+ failed/i
    .test(`${error.name} ${error.message}`);
}

function recentlyReloaded(): boolean {
  try {
    const at = Number(sessionStorage.getItem(RELOAD_KEY) ?? "0");
    return Date.now() - at < RELOAD_WINDOW_MS;
  } catch {
    // Sin sessionStorage no se puede evitar un bucle de recargas: mejor no recargar solo.
    return true;
  }
}

/**
 * Recarga la página una sola vez (por minuto) si hay conexión: es el caso de una versión nueva
 * desplegada. Devuelve true si va a recargar. Sin conexión no recarga: el usuario verá el aviso.
 */
export function reloadOnceForNewVersion(): boolean {
  if (typeof window === "undefined" || typeof navigator === "undefined") return false;
  if (!navigator.onLine || recentlyReloaded()) return false;
  try {
    sessionStorage.setItem(RELOAD_KEY, String(Date.now()));
  } catch {
    return false;
  }
  window.location.reload();
  return true;
}

const wait = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

/**
 * `lazy()` con un reintento: si el import falla por red, se reintenta una vez tras 1,5 s; si sigue
 * fallando y hay conexión, se recarga una sola vez (versión nueva). Si nada de eso resuelve, el
 * error llega al RouteErrorBoundary del shell.
 */
// eslint-disable-next-line @typescript-eslint/no-explicit-any -- misma firma que React.lazy
export function lazyWithRetry<T extends ComponentType<any>>(factory: () => Promise<{ default: T }>) {
  return lazy(async () => {
    try {
      return await factory();
    } catch (error) {
      if (!isChunkLoadError(error)) throw error;
      await wait(1500);
      try {
        return await factory();
      } catch (retryError) {
        if (isChunkLoadError(retryError) && reloadOnceForNewVersion()) {
          // La página se está recargando: no se resuelve nunca para no mostrar nada a medias.
          return new Promise<{ default: T }>(() => undefined);
        }
        throw retryError;
      }
    }
  });
}

/** Vite avisa con `vite:preloadError` cuando falla la precarga de un chunk de la versión anterior. */
export function installPreloadErrorHandler(): void {
  if (typeof window === "undefined") return;
  window.addEventListener("vite:preloadError", (event) => {
    if (reloadOnceForNewVersion()) event.preventDefault();
  });
}
