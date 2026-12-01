import { useAppStore } from "@/store/useAppStore";
import { hasAccess } from "@/modules/security/access";
import { useEffect, useRef } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import {
  FiCheckSquare,
  FiCreditCard,
  FiDollarSign,
  FiFileText,
  FiHome,
  FiList,
  FiRepeat,
} from "react-icons/fi";
import BankRoutes from "./Bancos/BanksRoutes";
import Targetas from "./Bancos/Targetas";
import BankRegisters from "./Bancos/BankRegisters";
import BankCurrencies from "./Bancos/BankCurrencies";
import AccountTypes from "./Bancos/AccountTypes";
import BanksFeatureView from "./Bancos/BanksFeatureView";
import { ChequesProceso, ConciliacionProceso, SolicitudesProceso } from "@/modules/cxpBancos/components/BancosProcesos";

// Cada sección tiene su propia URL (enlace profundo y botón atrás del navegador). Antes Tarjetas y
// Tipos de movimientos dejaban la URL en /bancos y cambiaban la vista con estado local (QA-UI-015).
const Routes = [
  { name: "Conciliación bancaria", icon: FiRepeat, route: "conciliacion", code: 478, path: "/bancos/conciliacion" },
  { name: "Balance inicial", icon: FiDollarSign, route: "balance-inicial", code: 400, path: "/bancos/balance-inicial" },
  { name: "Notas de crédito NCF", icon: FiFileText, route: "notas-credito", code: 402, path: "/bancos/notas-credito-ncf" },
  { name: "Solicitudes de cheques", icon: FiFileText, route: "solicitudes-cheques", code: 476, path: "/bancos/solicitudes-cheques" },
  { name: "Cheques", icon: FiCheckSquare, route: "cheques", code: 477, path: "/bancos/cheques" },
  { name: "Bancos", icon: FiHome, route: "bancos", code: 402, path: "/bancos" },
  { name: "Movimientos bancarios", icon: FiRepeat, route: "movimientos", code: 475, path: "/bancos/movimientos" },
  { name: "Monedas", icon: FiDollarSign, route: "monedas", code: 705, path: "/bancos/monedas" },
  { name: "Tarjetas", icon: FiCreditCard, route: "targetas", code: 403, path: "/bancos/tarjetas" },
  { name: "Tipos de movimientos", icon: FiList, route: "tipos", code: 401, path: "/bancos/tipos-movimientos" },
  { name: "Nueva solicitud", icon: FiFileText, route: "proceso-solicitudes", code: 426, path: "/bancos/procesos/solicitudes" },
  { name: "Emitir cheque", icon: FiCheckSquare, route: "proceso-cheques", code: 427, path: "/bancos/procesos/cheques" },
  { name: "Conciliar", icon: FiRepeat, route: "proceso-conciliacion", code: 428, path: "/bancos/procesos/conciliacion" },
];

const routeByPath: Record<string, string> = Object.fromEntries(
  Routes.map((route) => [route.path, route.route]),
);

const featureByRoute = {
  conciliacion: "reconciliation",
  "balance-inicial": "initial-balances",
  "notas-credito": "credit-notes",
  "solicitudes-cheques": "check-requests",
  cheques: "checks",
} as const;
type FeatureRoute = keyof typeof featureByRoute;
const isFeatureRoute = (route: string): route is FeatureRoute =>
  Object.prototype.hasOwnProperty.call(featureByRoute, route);

function BanksView() {
  const session = useAppStore((state) => state.sesion);
  const location = useLocation();
  const navigate = useNavigate();
  const activeTabRef = useRef<HTMLButtonElement>(null);
  const allowedRoutes = Routes.filter((route) => hasAccess(session, route.code));
  const selected = routeByPath[location.pathname.replace(/\/+$/, "") || "/bancos"] ?? "bancos";

  // En móvil la tira de secciones se desplaza en horizontal: la activa queda centrada y a la vista, también
  // al entrar directo por URL (QA-UI-036). Se espera un frame para que la tira ya tenga su ancho final.
  useEffect(() => {
    const frame = window.requestAnimationFrame(() => {
      activeTabRef.current?.scrollIntoView({ block: "nearest", inline: "center" });
    });
    return () => window.cancelAnimationFrame(frame);
  }, [selected]);

  return (
    <div className="flex flex-col gap-4">
      <div
        role="tablist"
        aria-label="Secciones de bancos"
        className="-mx-4 flex snap-x gap-1 overflow-x-auto overscroll-x-contain px-4 pb-1 [scrollbar-width:none] sm:-mx-5 sm:px-5 md:-mx-8 md:px-8 lg:mx-0 lg:w-fit lg:flex-wrap lg:overflow-visible lg:rounded-2xl lg:border lg:border-border lg:bg-card lg:p-1.5 lg:shadow-sm [&::-webkit-scrollbar]:hidden"
      >
        {allowedRoutes.map((route) => {
          const isSelected = selected === route.route;

          return (
            <button
              key={route.route}
              ref={isSelected ? activeTabRef : undefined}
              type="button"
              role="tab"
              aria-selected={isSelected}
              onClick={() => navigate(route.path)}
              className={`inline-flex min-h-10 shrink-0 snap-start items-center gap-2 whitespace-nowrap rounded-xl px-4 py-2 text-sm font-semibold transition pointer-coarse:min-h-11 ${
                isSelected
                  ? "bg-primary text-primary-foreground shadow-sm"
                  : "border border-border bg-card text-muted-foreground hover:bg-muted hover:text-foreground lg:border-0 lg:bg-transparent"
              }`}
            >
              <route.icon aria-hidden="true" />
              {route.name}
            </button>
          );
        })}
      </div>

      {selected === "bancos" ? (
        <BankRoutes />
      ) : isFeatureRoute(selected) ? (
        <BanksFeatureView key={selected} feature={featureByRoute[selected]} />
      ) : selected === "targetas" && hasAccess(session, 403) ? (
        <Targetas />
      ) : selected === "movimientos" && hasAccess(session, 475) ? (
        <BankRegisters />
      ) : selected === "monedas" && hasAccess(session, 705) ? (
        <BankCurrencies />
      ) : selected === "proceso-solicitudes" && hasAccess(session, 426) ? (
        <SolicitudesProceso />
      ) : selected === "proceso-cheques" && hasAccess(session, 427) ? (
        <ChequesProceso />
      ) : selected === "proceso-conciliacion" && hasAccess(session, 428) ? (
        <ConciliacionProceso />
      ) : selected === "tipos" && hasAccess(session, 401) ? (
        <AccountTypes />
      ) : (
        <></>
      )}
    </div>
  );
}
export default BanksView;
