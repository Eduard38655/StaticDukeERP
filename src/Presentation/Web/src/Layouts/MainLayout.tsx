import { Suspense, useCallback, useEffect, useRef, useState, type ReactNode } from "react";
import { Outlet, useLocation, useNavigate } from "react-router-dom";
import { FiArrowLeft, FiMenu, FiX } from "react-icons/fi";
import MenuBar from "@/components/Navigation/MenuBar";
import UserMenu from "@/components/Navigation/UserMenu";
import { findMenuItem, rememberRoute } from "@/components/Navigation/menuItems";
import { RouteFallback } from "@/components/ui/StatusViews";
import { RouteErrorBoundary } from "@/components/ui/RouteErrorBoundary";
import { SessionNotice } from "@/modules/security/SessionNotice";

const COLLAPSED_KEY = "dukeerp-menu-plegado-v1";
const DRAWER_SEARCH_ID = "menu-movil-buscar";

function readCollapsed(): boolean {
  try {
    const stored = localStorage.getItem(COLLAPSED_KEY);
    if (stored !== null) return stored === "1";
  } catch {
    // Sin almacenamiento: se usa el valor por defecto.
  }
  // Por defecto plegada en tablet horizontal (< 1280 px), donde 252 px son más de un quinto del ancho.
  return typeof window !== "undefined" && typeof window.matchMedia === "function"
    && window.matchMedia("(max-width: 1279px)").matches;
}

/**
 * Clave del Suspense de <main>: cambia con la pantalla para que, al navegar a una ruta diferida, se vea
 * el esqueleto en vez de la pantalla anterior congelada (QA-UI-006). Bancos maneja sus subrutas dentro
 * de su propio <Routes>, así que todas sus pestañas comparten clave y no se vuelve a montar al cambiarlas.
 */
function routeKey(pathname: string): string {
  if (pathname === "/bancos" || pathname.startsWith("/bancos/")) {
    return pathname.startsWith("/bancos/reportes") ? "/bancos/reportes" : "/bancos";
  }
  return pathname;
}

export default function MainLayout({ children }: { children?: ReactNode }): ReactNode {
  const location = useLocation();
  const navigate = useNavigate();
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [drawerKey, setDrawerKey] = useState(0);
  const [railCollapsed, setRailCollapsed] = useState(readCollapsed);
  const openButtonRef = useRef<HTMLButtonElement>(null);
  const closeButtonRef = useRef<HTMLButtonElement>(null);
  const mainRef = useRef<HTMLElement>(null);
  const [pageHeading, setPageHeading] = useState<string | null>(null);
  const wasOpen = useRef(false);

  const match = findMenuItem(location.pathname);
  const isChildScreen = match !== null && !match.exact;
  // En pantallas hijas (subpáginas de Bancos, editores, impresión) el título sale del h1 de la página,
  // que es más preciso que el nombre del menú padre (QA-UI-036); si no hay h1, el del menú.
  const screenTitle = (isChildScreen && pageHeading) || (match?.item.name ?? "DukeERP");

  useEffect(() => {
    const main = mainRef.current;
    if (!main || typeof MutationObserver === "undefined") return;
    const read = () => {
      const text = main.querySelector("h1")?.textContent?.trim() ?? "";
      setPageHeading(text && text.length <= 60 ? text : null);
    };
    const frame = requestAnimationFrame(read);
    const observer = new MutationObserver(read);
    observer.observe(main, { childList: true, subtree: true, characterData: true });
    return () => {
      cancelAnimationFrame(frame);
      observer.disconnect();
    };
  }, [location.pathname]);

  useEffect(() => {
    rememberRoute(location.pathname);
  }, [location.pathname]);

  // Cajón: foco al abrir (al botón Cerrar, para no levantar el teclado en táctil) y de vuelta a la
  // hamburguesa al cerrar; Escape lo cierra. El resto de la página queda inert mientras está abierto.
  useEffect(() => {
    if (mobileMenuOpen) {
      wasOpen.current = true;
      closeButtonRef.current?.focus();
      const handleKey = (event: KeyboardEvent) => {
        if (event.key === "Escape") setMobileMenuOpen(false);
      };
      document.addEventListener("keydown", handleKey);
      return () => document.removeEventListener("keydown", handleKey);
    }
    if (wasOpen.current) {
      wasOpen.current = false;
      openButtonRef.current?.focus();
    }
    return undefined;
  }, [mobileMenuOpen]);

  const openMenu = () => {
    setDrawerKey((current) => current + 1);
    setMobileMenuOpen(true);
  };

  const toggleRail = useCallback(() => {
    setRailCollapsed((current) => {
      const next = !current;
      try {
        localStorage.setItem(COLLAPSED_KEY, next ? "1" : "0");
      } catch {
        // Sin almacenamiento: la elección dura lo que dure la pestaña.
      }
      return next;
    });
  }, []);

  // Atrás en pantallas hijas (editores, impresión): historial si lo hay; si se entró directo, al padre.
  const goBack = () => {
    const historyIndex = (window.history.state as { idx?: number } | null)?.idx ?? 0;
    if (historyIndex > 0) navigate(-1);
    else if (match) navigate(match.item.route);
    else navigate("/dashboard");
  };

  return (
    <div className="app-shell flex h-dvh min-h-dvh overflow-hidden bg-background print:block print:h-auto print:overflow-visible">
      <aside
        className={`sidebar-shell hidden h-full shrink-0 border-r border-white/10 bg-[#18243a] print:hidden lg:flex ${railCollapsed ? "is-collapsed" : ""}`}
        inert={mobileMenuOpen}
      >
        <MenuBar collapse={{ collapsed: railCollapsed, onToggle: toggleRail }} />
      </aside>

      <div
        className={`fixed inset-0 z-30 bg-[#101827]/45 transition-opacity print:hidden lg:hidden ${mobileMenuOpen ? "opacity-100" : "pointer-events-none opacity-0"}`}
        onClick={() => setMobileMenuOpen(false)}
        aria-hidden="true"
      />

      {/* Cajón móvil/tablet: sale desde la izquierda, como la hamburguesa que lo abre; invisible al cerrarse
          para que sus enlaces no reciban foco fuera de pantalla. Al abrir, visibility cambia sin transición:
          si no, en el primer frame sigue hidden y el foco no puede entrar al cajón. */}
      <aside
        id="menu-movil"
        aria-label="Menú principal"
        aria-modal={mobileMenuOpen ? "true" : undefined}
        role={mobileMenuOpen ? "dialog" : undefined}
        className={`safe-top fixed inset-y-0 left-0 z-40 flex h-dvh w-[min(300px,86vw)] bg-[#18243a] duration-200 ease-out print:hidden lg:hidden [&_.sidebar]:w-full ${mobileMenuOpen ? "visible translate-x-0 shadow-2xl transition-[transform,box-shadow]" : "invisible -translate-x-full shadow-none transition-[transform,visibility,box-shadow]"}`}
      >
        <MenuBar
          key={drawerKey}
          searchable
          searchInputId={DRAWER_SEARCH_ID}
          onNavigate={() => setMobileMenuOpen(false)}
        />
        <button
          ref={closeButtonRef}
          type="button"
          className="absolute right-3 top-[calc(env(safe-area-inset-top)+0.875rem)] grid size-11 place-items-center rounded-xl text-slate-400 transition-colors duration-150 hover:bg-white/10 hover:text-white active:bg-white/15 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#8b8cff]"
          aria-label="Cerrar menú"
          onClick={() => setMobileMenuOpen(false)}
        >
          <FiX className="size-5" aria-hidden="true" />
        </button>
      </aside>

      <div
        className="app-content relative flex min-w-0 flex-1 flex-col overflow-hidden print:block print:overflow-visible"
        inert={mobileMenuOpen}
      >
        {/* Barra superior móvil/tablet: misma tinta que el menú lateral de escritorio; reserva la muesca. */}
        <header className="safe-top shrink-0 bg-[#18243a] text-white shadow-[0_1px_0_rgba(255,255,255,0.06)] print:hidden lg:hidden">
          <div className="flex h-14 items-center gap-1 pl-1.5 pr-2">
            <button
              ref={openButtonRef}
              type="button"
              className="grid size-11 shrink-0 place-items-center rounded-xl text-slate-300 transition-colors duration-150 hover:bg-white/10 hover:text-white active:bg-white/15 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#8b8cff]"
              aria-label="Abrir menú"
              aria-expanded={mobileMenuOpen}
              aria-controls="menu-movil"
              onClick={openMenu}
            >
              <FiMenu className="size-5" aria-hidden="true" />
            </button>

            {isChildScreen ? (
              <button
                type="button"
                className="grid size-11 shrink-0 place-items-center rounded-xl text-slate-300 transition-colors duration-150 hover:bg-white/10 hover:text-white active:bg-white/15 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#8b8cff]"
                aria-label={`Volver a ${screenTitle}`}
                onClick={goBack}
              >
                <FiArrowLeft className="size-5" aria-hidden="true" />
              </button>
            ) : (
              <span
                aria-hidden="true"
                className="ml-1 grid size-8 shrink-0 place-items-center rounded-lg bg-[#6567ed] text-sm font-bold"
              >
                D
              </span>
            )}

            <p className="ml-1.5 min-w-0 flex-1 truncate text-[15px] font-semibold" aria-live="polite">
              {screenTitle}
            </p>

            <UserMenu tone="dark" />
          </div>
        </header>

        {/* Aviso de sesión superpuesto: no ocupa lugar en el flujo ni se va con el scroll (QA-UI-040). */}
        <SessionNotice />

        <main ref={mainRef} className="app-main min-h-0 flex-1 overflow-y-auto print:h-auto print:overflow-visible print:p-0">
          <div className="mb-4 hidden justify-end print:hidden lg:flex">
            <UserMenu tone="light" />
          </div>
          {/* El boundary envuelve al Suspense: si una pantalla no carga (red o versión nueva) o falla al
              dibujarse, el shell sigue y se ofrece Recargar/Reintentar (QA-UI-031). Se reinicia por pantalla. */}
          <RouteErrorBoundary key={routeKey(location.pathname)}>
            <Suspense fallback={<RouteFallback />}>
              {children ?? <Outlet />}
            </Suspense>
          </RouteErrorBoundary>
        </main>
      </div>
    </div>
  );
}
