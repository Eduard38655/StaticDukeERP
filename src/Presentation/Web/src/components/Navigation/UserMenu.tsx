import { useAppStore } from "@/store/useAppStore";
import { useEffect, useId, useRef, useState } from "react";
import { FiChevronDown, FiKey, FiLogOut, FiMapPin, FiMonitor } from "react-icons/fi";
import { CONTEXTO_OPERATIVO_FIJO } from "@/lib/http";
import { Link } from "react-router-dom";

// =========================================================
// INICIALES DEL USUARIO (p. ej. "TORIBIO MARTIN" → "TM")
// =========================================================

function userInitials(displayName: string | undefined): string {
  const words = (displayName ?? "").trim().split(/\s+/).filter(Boolean);
  if (words.length === 0) return "?";
  const first = words[0][0] ?? "";
  const last = words.length > 1 ? (words[words.length - 1][0] ?? "") : "";
  return `${first}${last}`.toUpperCase();
}

// =========================================================
// MENÚ DE CUENTA — agrupa usuario, cambiar clave y cerrar sesión
// tone="dark": sobre la barra superior móvil/tablet (solo avatar en teléfono)
// tone="light": sobre el contenido en escritorio (avatar + nombre)
// =========================================================

export default function UserMenu({ tone }: { tone: "dark" | "light" }) {
  const session = useAppStore((state) => state.sesion);
  const [open, setOpen] = useState(false);
  const [closing, setClosing] = useState(false);
  const [logoutError, setLogoutError] = useState<string | null>(null);
  const rootRef = useRef<HTMLDivElement>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const menuId = useId();

  useEffect(() => {
    if (!open) return;
    const handlePointer = (event: PointerEvent) => {
      if (!rootRef.current?.contains(event.target as Node)) setOpen(false);
    };
    const handleKey = (event: KeyboardEvent) => {
      if (event.key !== "Escape") return;
      setOpen(false);
      triggerRef.current?.focus();
    };
    document.addEventListener("pointerdown", handlePointer);
    document.addEventListener("keydown", handleKey);
    return () => {
      document.removeEventListener("pointerdown", handlePointer);
      document.removeEventListener("keydown", handleKey);
    };
  }, [open]);

  const signOut = () => {
    setLogoutError(null);
    setClosing(true);
    void useAppStore
      .getState()
      .cerrarSesion()
      .catch((failure: Error) => setLogoutError(failure.message))
      .finally(() => setClosing(false));
  };

  const initials = userInitials(session?.displayName);
  const triggerTone =
    tone === "dark"
      ? "text-white hover:bg-white/10 focus-visible:outline-[#8b8cff]"
      : "border border-border bg-card text-foreground shadow-sm hover:bg-muted focus-visible:outline-primary";

  return (
    <div ref={rootRef} className="relative">
      <button
        ref={triggerRef}
        type="button"
        className={`flex min-h-11 items-center gap-2 rounded-full py-1 pl-1.5 pr-1.5 transition-colors duration-150 focus-visible:outline-2 focus-visible:outline-offset-2 sm:pr-3 ${triggerTone}`}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? menuId : undefined}
        aria-label={`Cuenta de ${session?.displayName ?? "usuario"}`}
        onClick={() => setOpen((current) => !current)}
      >
        <span
          aria-hidden="true"
          className="grid size-8 shrink-0 place-items-center rounded-full bg-[#6567ed] text-[11px] font-bold tracking-wide text-white"
        >
          {initials}
        </span>
        <span className="hidden max-w-40 truncate text-[13px] font-medium sm:block">
          {session?.displayName}
        </span>
        <FiChevronDown
          aria-hidden="true"
          className={`hidden size-4 shrink-0 opacity-60 transition-transform duration-150 sm:block ${open ? "rotate-180" : ""}`}
        />
      </button>

      {open ? (
        <div
          id={menuId}
          role="menu"
          aria-label="Cuenta"
          className="user-menu-panel absolute right-0 top-full z-50 mt-2 w-[min(17rem,calc(100vw-1.5rem))] origin-top-right overflow-hidden rounded-2xl border border-border bg-card p-1.5 text-foreground shadow-[0_18px_44px_rgba(16,24,39,0.18)]"
        >
          <div className="flex items-center gap-3 px-2.5 pb-3 pt-2">
            <span
              aria-hidden="true"
              className="grid size-10 shrink-0 place-items-center rounded-full bg-[#6567ed] text-sm font-bold text-white"
            >
              {initials}
            </span>
            <div className="min-w-0">
              <p className="truncate text-sm font-semibold">{session?.displayName}</p>
              <p className="truncate text-xs text-muted-foreground">{session?.username}</p>
            </div>
          </div>

          {/* Contexto operativo en solo lectura: hoy la web lo envía fijo (QA-UI-004, decisión pendiente del propietario). */}
          <dl className="mx-1 mb-1.5 grid grid-cols-2 gap-1.5 text-xs" aria-label="Contexto operativo">
            <div className="rounded-xl bg-muted/70 px-2.5 py-2">
              <dt className="flex items-center gap-1.5 font-semibold text-muted-foreground"><FiMapPin className="size-3.5" aria-hidden="true" />Sucursal</dt>
              <dd className="mt-0.5 font-semibold tabular-nums text-foreground">{CONTEXTO_OPERATIVO_FIJO.sucursal}</dd>
            </div>
            <div className="rounded-xl bg-muted/70 px-2.5 py-2">
              <dt className="flex items-center gap-1.5 font-semibold text-muted-foreground"><FiMonitor className="size-3.5" aria-hidden="true" />Terminal</dt>
              <dd className="mt-0.5 font-semibold tabular-nums text-foreground">{CONTEXTO_OPERATIVO_FIJO.terminal}</dd>
            </div>
          </dl>

          <div className="border-t border-border pt-1.5">
            <Link
              to="/cambiar-clave"
              role="menuitem"
              onClick={() => setOpen(false)}
              className="flex min-h-11 pointer-coarse:min-h-12 items-center gap-3 rounded-xl px-2.5 text-sm transition-colors duration-150 hover:bg-muted active:bg-muted focus-visible:bg-muted focus-visible:outline-none"
            >
              <FiKey className="size-4 text-muted-foreground" aria-hidden="true" />
              Cambiar clave
            </Link>
            <button
              type="button"
              role="menuitem"
              onClick={signOut}
              disabled={closing}
              className="flex min-h-11 pointer-coarse:min-h-12 w-full items-center gap-3 rounded-xl px-2.5 text-left text-sm text-destructive transition-colors duration-150 hover:bg-red-50 active:bg-red-50 focus-visible:bg-red-50 focus-visible:outline-none disabled:opacity-60"
            >
              <FiLogOut className="size-4" aria-hidden="true" />
              {closing ? "Cerrando sesión..." : "Cerrar sesión"}
            </button>
          </div>

          {logoutError ? (
            <p role="alert" className="mx-1 mb-1 mt-1.5 rounded-lg bg-red-50 px-2.5 py-2 text-xs text-destructive">
              {logoutError}
            </p>
          ) : null}
        </div>
      ) : null}
    </div>
  );
}
