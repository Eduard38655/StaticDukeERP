import { canVisit } from "@/modules/security/access";
import { useAppStore } from "@/store/useAppStore";
import { useState, type ReactNode } from "react";
import { NavLink, useLocation } from "react-router-dom";

import { isEndRoute, items, normalizeSearch, readRecentRoutes, type Item } from "./menuItems";
import {
  FiActivity,
  FiBarChart2,
  FiBox,
  FiBriefcase,
  FiChevronDown,
  FiChevronLeft,
  FiChevronRight,
  FiChevronUp,
  FiClock,
  FiDollarSign,
  FiGrid,
  FiSearch,
  FiSettings,
  FiShoppingBag,
  FiShoppingCart,
  FiTruck,
  FiX,
} from "react-icons/fi";
import type { IconType } from "react-icons";


const groupIcons: Record<string, IconType> = {
  Principal: FiGrid,
  Ventas: FiShoppingCart,
  Compras: FiShoppingBag,
  Inventario: FiBox,
  "Taller / Vehículos": FiTruck,
  Financiero: FiDollarSign,
  Operaciones: FiBriefcase,
  Reportes: FiBarChart2,
  Sistema: FiSettings,
};


// =========================================================
// SUBMENÚ COLAPSABLE (p. ej. "Vehículos" dentro de Inventario)
// =========================================================

const menuRowClassName =
  "relative flex items-center gap-3 rounded-xl py-2.5 pl-3.5 pr-3 text-sm";

function SubcategorySection({
  subcategory,
  items: subcategoryItems,
  defaultOpen,
  renderItem,
}: {
  subcategory: string;
  items: Item[];
  defaultOpen: boolean;
  renderItem: (item: Item) => ReactNode;
}) {
  const [isOpen, setIsOpen] = useState(defaultOpen);
  const SubcategoryIcon = subcategory === "Compras" ? FiShoppingCart : FiTruck;

  return (
    <div className="mt-1">
      <button
        type="button"
        className={`${menuRowClassName} w-full justify-between text-left text-slate-400 transition-colors duration-150 hover:bg-white/[0.06] hover:text-white focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#8b8cff]`}
        onClick={() => setIsOpen((current) => !current)}
        aria-expanded={isOpen}
      >
        <span className="flex items-center gap-3">
          <SubcategoryIcon className="size-[17px] shrink-0" aria-hidden="true" />
          {subcategory}
        </span>

        {isOpen ? (
          <FiChevronUp className="size-[17px] shrink-0" aria-hidden="true" />
        ) : (
          <FiChevronDown className="size-[17px] shrink-0" aria-hidden="true" />
        )}
      </button>

      {isOpen ? (
        <ul className="ml-3 mt-1 space-y-1 border-l border-white/10 pl-2">
          {subcategoryItems.map(renderItem)}
        </ul>
      ) : null}
    </div>
  );
}

// =========================================================
// COMPONENTE
// =========================================================

interface MenuBarProps {
  onNavigate?: () => void;
  /** Cajón móvil/tablet: buscador y recientes arriba de la lista (QA-UI-013). */
  searchable?: boolean;
  /** Tablet horizontal táctil: barra lateral plegable a riel de iconos (QA-UI-014). */
  collapse?: { collapsed: boolean; onToggle: () => void };
  /** Id del buscador, para que el cajón le pase el foco al abrirse. */
  searchInputId?: string;
}

export default function MenuBar({ onNavigate, searchable = false, collapse, searchInputId }: MenuBarProps) {
  const location = useLocation();
  const [query, setQuery] = useState("");
  const currentItem =
    items.find((item) => location.pathname === item.route) ??
    items
      .filter(
        (item) =>
          item.route !== "/" && location.pathname.startsWith(`${item.route}/`),
      )
      .sort((left, right) => right.route.length - left.route.length)[0];
  const currentSubcategoryKey = currentItem?.subcategory
    ? `${currentItem.title}:${currentItem.subcategory}`
    : null;

  // =======================================================
  // AGRUPAR ITEMS
  // =======================================================

  const session = useAppStore((state) => state.sesion);
  const onlyPreInvoices = session?.username.trim().toUpperCase() === "CW7";
  const visibleItems = items.filter((item) => canVisit(session, item.route)
    && (!onlyPreInvoices || item.route === "/inventario/prefactura"));
  const groups = visibleItems.reduce<Record<string, Item[]>>((result, item) => {
    (result[item.title] ??= []).push(item);

    return result;
  }, {});

  // El riel muestra cada destino una sola vez (Facturación y Facturas emitidas están en dos grupos).
  const railItems = visibleItems.filter(
    (item, index) => visibleItems.findIndex((other) => other.route === item.route) === index,
  );

  // Búsqueda sin tildes por nombre, grupo o subgrupo; un destino repetido aparece una vez.
  const normalizedQuery = searchable ? normalizeSearch(query) : "";
  const searchResults = normalizedQuery
    ? railItems.filter((item) =>
      normalizeSearch(`${item.name} ${item.title} ${item.subcategory ?? ""}`).includes(normalizedQuery))
    : [];

  // Recientes: se leen al montar el cajón (cada apertura lo vuelve a montar).
  const [recentRoutes] = useState(() => (searchable ? readRecentRoutes() : []));
  const recentItems = recentRoutes
    .map((route) => railItems.find((item) => item.route === route))
    .filter((item): item is Item => item !== undefined && item.route !== location.pathname)
    .slice(0, 4);

  const renderItem = (item: Item) => {
    const Icon = item.icon;

    return (
      <li key={item.route}>
        {item.soon ? (
          <span className={`${menuRowClassName} text-slate-500`}>
            <Icon className="size-[17px] shrink-0" aria-hidden="true" />

            <span>{item.name}</span>

            <span className="ml-auto text-[9px] uppercase tracking-wider">
              Pronto
            </span>
          </span>
        ) : (
          <NavLink
            to={item.route}
            end={isEndRoute(item.route)}
            onClick={() => onNavigate?.()}
            className={({ isActive }) =>
              `${menuRowClassName} transition-colors duration-150 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#8b8cff] ${
                isActive
                  ? "bg-[#6567ed] font-medium text-white shadow-md shadow-[#6567ed]/25"
                  : "text-slate-400 hover:bg-white/[0.06] hover:text-white active:bg-white/10"
              }`
            }
          >
            {({ isActive }) => (
              <>
                <span
                  aria-hidden="true"
                  className={`absolute inset-y-1.5 left-0 w-[3px] rounded-r-full bg-white transition-opacity duration-150 ${
                    isActive ? "opacity-70" : "opacity-0"
                  }`}
                />

                <Icon className="size-[17px] shrink-0" aria-hidden="true" />

                <span>{item.name}</span>
                {searchable && normalizedQuery ? (
                  <span className="ml-auto truncate pl-2 text-[11px] text-slate-500">{item.title}</span>
                ) : null}
              </>
            )}
          </NavLink>
        )}
      </li>
    );
  };

  return (
    <div className="sidebar flex h-full min-h-0 w-[252px] flex-col px-4 py-5 text-white">
      {/* ===================================================
          HEADER
      =================================================== */}

      <div className="sidebar-header flex items-center gap-3 border-b border-white/10 px-2 pb-6">
        <div className="grid size-10 shrink-0 place-items-center rounded-xl bg-[#6567ed] text-lg font-bold shadow-lg shadow-[#6567ed]/20">
          D
        </div>

        <div className="sidebar-copy min-w-0">
          <p className="text-sm font-bold tracking-[0.08em]">DUKEERP</p>

          <p className="mt-0.5 text-[11px] text-slate-400">
            Gestión que avanza
          </p>
        </div>

        {collapse && !collapse.collapsed ? (
          <button
            type="button"
            onClick={collapse.onToggle}
            className="sidebar-collapse-toggle ml-auto grid size-11 shrink-0 place-items-center rounded-xl text-slate-400 transition-colors duration-150 hover:bg-white/10 hover:text-white active:bg-white/15 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#8b8cff]"
            aria-label="Plegar menú lateral"
            aria-expanded="true"
          >
            <FiChevronLeft className="size-5" aria-hidden="true" />
          </button>
        ) : null}
      </div>

      {collapse?.collapsed ? (
        <button
          type="button"
          onClick={collapse.onToggle}
          className="sidebar-collapse-toggle mx-auto mt-4 grid size-11 shrink-0 place-items-center rounded-xl text-slate-300 transition-colors duration-150 hover:bg-white/10 hover:text-white active:bg-white/15 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#8b8cff]"
          aria-label="Desplegar menú lateral"
          aria-expanded="false"
        >
          <FiChevronRight className="size-5" aria-hidden="true" />
        </button>
      ) : null}

      {searchable ? (
        <div className="relative mt-5 px-1">
          <FiSearch className="pointer-events-none absolute left-4 top-1/2 size-4 -translate-y-1/2 text-slate-400" aria-hidden="true" />
          <input
            id={searchInputId}
            type="search"
            value={query}
            onChange={(event) => setQuery(event.target.value)}
            placeholder="Buscar pantalla"
            aria-label="Buscar pantalla en el menú"
            autoComplete="off"
            autoCorrect="off"
            autoCapitalize="none"
            spellCheck={false}
            enterKeyHint="go"
            className="w-full rounded-xl! border-white/10! bg-white/[0.06]! py-2.5 pl-10 pr-10 text-sm text-white placeholder:text-slate-500 focus:border-[#8b8cff]! [&::-webkit-search-cancel-button]:appearance-none"
          />
          {query ? (
            <button
              type="button"
              onClick={() => setQuery("")}
              className="absolute right-1 top-1/2 grid size-11 -translate-y-1/2 place-items-center rounded-xl text-slate-400 hover:text-white"
              aria-label="Borrar búsqueda"
            >
              <FiX aria-hidden="true" />
            </button>
          ) : null}
        </div>
      ) : null}

      {/* ===================================================
          NAVEGACIÓN — RAIL DE ICONOS (colapsado)
      =================================================== */}

      <nav
        className="sidebar-icon-rail mt-7 flex-1 overflow-y-auto pr-1"
        aria-label="Accesos rápidos"
      >
        <ul className="grid justify-items-center gap-2">
          {railItems.map((item, itemIndex) => {
            const Icon = item.icon;
            const startsGroup =
              itemIndex > 0 && railItems[itemIndex - 1].title !== item.title;

            return (
              <li
                key={`rail-${item.route}`}
                className={`w-full ${
                  startsGroup ? "mt-2 border-t border-white/10 pt-3" : ""
                }`}
              >
                {item.soon ? (
                  <span
                    className="mx-auto grid size-11 place-items-center rounded-xl text-slate-500"
                    title={`${item.name} - Pronto`}
                    aria-label={`${item.name}, pronto`}
                  >
                    <Icon className="size-[18px]" aria-hidden="true" />
                  </span>
                ) : (
                  <NavLink
                    to={item.route}
                    end={isEndRoute(item.route)}
                    onClick={() => onNavigate?.()}
                    title={`${item.name} · ${item.title}`}
                    aria-label={item.name}
                    className={({ isActive }) =>
                      `mx-auto grid size-11 place-items-center rounded-xl transition-colors duration-150 ${
                        isActive
                          ? "bg-[#6567ed] text-white shadow-md shadow-[#6567ed]/25"
                          : "text-slate-400 hover:bg-white/10 hover:text-white active:bg-white/15"
                      }`
                    }
                  >
                    <Icon className="size-[18px]" aria-hidden="true" />
                  </NavLink>
                )}
              </li>
            );
          })}
        </ul>
      </nav>

      {/* ===================================================
          NAVEGACIÓN — LISTA COMPLETA (expandido)
      =================================================== */}

      <nav
        className="sidebar-expanded-nav mt-7 min-h-0 flex-1 overflow-y-auto overscroll-contain pr-1"
        aria-label="Navegación principal"
      >
        {normalizedQuery ? (
          searchResults.length > 0 ? (
            <ul className="space-y-1" aria-label={`${searchResults.length} resultados`}>
              {searchResults.map(renderItem)}
            </ul>
          ) : (
            <p role="status" className="px-2 text-sm text-slate-400">
              Ninguna pantalla coincide con «{query.trim()}».
            </p>
          )
        ) : (
          <div className="space-y-7">
            {recentItems.length > 0 ? (
              <div className="border-b border-white/10 pb-6">
                <div className="flex items-center gap-2 px-2 text-[11px] font-semibold uppercase tracking-[0.16em] text-slate-500">
                  <FiClock className="size-[15px]" aria-hidden="true" />
                  Recientes
                </div>
                <ul className="mt-3 space-y-1">{recentItems.map(renderItem)}</ul>
              </div>
            ) : null}

            {Object.entries(groups).map(([title, group], groupIndex, entries) => {
              const GroupIcon = groupIcons[title] ?? FiGrid;
              const subgroups = group.reduce<Record<string, Item[]>>(
                (result, item) => {
                  const subcategory = item.subcategory ?? "";
                  (result[subcategory] ??= []).push(item);
                  return result;
                },
                {},
              );

              return (
                <div
                  key={title}
                  className={
                    groupIndex < entries.length - 1
                      ? "border-b border-white/10 pb-6"
                      : undefined
                  }
                >
                  {/* =======================================
                        TÍTULO DEL GRUPO
                    ======================================= */}

                  <div className="flex items-center gap-2 px-2 text-[11px] font-semibold uppercase tracking-[0.16em] text-slate-500">
                    <GroupIcon className="size-[15px]" aria-hidden="true" />
                    {title}
                  </div>

                  {/* =======================================
                        ITEMS DEL GRUPO
                    ======================================= */}

                  <div className="mt-3 space-y-2">
                    {Object.entries(subgroups).map(
                      ([subcategory, subcategoryItems]) => {
                        if (!subcategory) {
                          return (
                            <ul className="space-y-1" key="general">
                              {subcategoryItems.map(renderItem)}
                            </ul>
                          );
                        }

                        const subcategoryKey = `${title}:${subcategory}`;

                        return (
                          <SubcategorySection
                            key={subcategory}
                            subcategory={subcategory}
                            items={subcategoryItems}
                            defaultOpen={currentSubcategoryKey === subcategoryKey}
                            renderItem={renderItem}
                          />
                        );
                      },
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </nav>

      {/* ===================================================
          FOOTER
      =================================================== */}

      <div className="sidebar-footer mt-6 border-t border-white/10 px-2 pt-5 text-xs text-slate-500">
        <div className="flex items-center gap-2">
          <FiActivity className="text-emerald-400" aria-hidden="true" />
          Sistema operativo
        </div>

        <p className="mt-3">
          DukeERP <span className="text-slate-600">·</span> v1.0
        </p>
      </div>
    </div>
  );
}
