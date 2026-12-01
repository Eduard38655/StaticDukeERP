import { useState } from 'react'
import { Link } from 'react-router-dom'
import { FiChevronRight, FiClock, FiZap } from 'react-icons/fi'
import { items, readRecentRoutes, type Item } from '@/components/Navigation/menuItems'
import { canVisit } from '@/modules/security/access'
import { useAppStore } from '@/store/useAppStore'

function saludoSegunHora(hora: number): string {
  if (hora < 12) return 'Buenos días'
  if (hora < 19) return 'Buenas tardes'
  return 'Buenas noches'
}

// Destinos de uso diario; solo se muestran los que el usuario puede abrir (QA-UI-029).
const ACCESOS_RAPIDOS = [
  '/inventario/prefactura',
  '/inventario/pedido',
  '/inventario/cotizacion',
  '/inventario/factura',
  '/inventario/facturas',
  '/clientes',
  '/inventario',
  '/transacciones',
]

function unico(rutas: string[]): Item[] {
  return rutas
    .map((ruta) => items.find((item) => item.route === ruta))
    .filter((item): item is Item => item !== undefined)
}

function Acceso({ item }: { item: Item }) {
  const Icon = item.icon
  return (
    <li>
      <Link
        to={item.route}
        className="group flex min-h-16 items-center gap-3 rounded-2xl border border-border bg-card px-4 py-3 text-left shadow-sm transition-colors duration-150 hover:border-primary/40 hover:bg-primary/[0.03] active:bg-primary/[0.06] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
      >
        <span aria-hidden="true" className="grid size-10 shrink-0 place-items-center rounded-xl bg-primary/10 text-primary">
          <Icon className="size-5" />
        </span>
        <span className="min-w-0 flex-1">
          <span className="block truncate text-sm font-semibold text-foreground">{item.name}</span>
          <span className="block truncate text-xs text-muted-foreground">{item.title}</span>
        </span>
        <FiChevronRight aria-hidden="true" className="size-4 shrink-0 text-muted-foreground transition-transform duration-150 group-hover:translate-x-0.5" />
      </Link>
    </li>
  )
}

export default function DashboardView() {
  const sesion = useAppStore((state) => state.sesion)
  const nombre = sesion?.displayName.trim() || sesion?.username
  const hoy = new Intl.DateTimeFormat('es-DO', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }).format(new Date())
  const [recientes] = useState(readRecentRoutes)
  const soloPrefactura = sesion?.username.trim().toUpperCase() === 'CW7'
  const visible = (item: Item) => canVisit(sesion, item.route) && (!soloPrefactura || item.route === '/inventario/prefactura')
  const recientesVisibles = unico(recientes).filter(visible).slice(0, 4)
  const rapidos = unico(ACCESOS_RAPIDOS).filter((item) => visible(item) && !recientesVisibles.some((reciente) => reciente.route === item.route))

  return (
    <section className="mx-auto grid max-w-[1100px] gap-8 pb-4 pt-2 sm:pt-6" aria-labelledby="dashboard-title">
      <header className="text-center sm:text-left">
        <p className="mb-2 text-xs font-semibold uppercase tracking-[0.18em] text-primary">{hoy}</p>
        <h1 id="dashboard-title" className="text-[1.75rem] font-semibold leading-tight tracking-[-0.04em] text-foreground sm:text-[34px]">
          {saludoSegunHora(new Date().getHours())}{nombre ? `, ${nombre}` : ''}
        </h1>
        <p className="mt-2 text-sm leading-6 text-muted-foreground">Bienvenido a DukeERP. Retoma donde lo dejaste o abre un módulo frecuente.</p>
      </header>

      {recientesVisibles.length > 0 ? (
        <div aria-labelledby="dashboard-recientes">
          <h2 id="dashboard-recientes" className="mb-3 flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.14em] text-muted-foreground">
            <FiClock className="size-4" aria-hidden="true" />Recientes
          </h2>
          <ul className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            {recientesVisibles.map((item) => <Acceso key={item.route} item={item} />)}
          </ul>
        </div>
      ) : null}

      {rapidos.length > 0 ? (
        <div aria-labelledby="dashboard-rapidos">
          <h2 id="dashboard-rapidos" className="mb-3 flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.14em] text-muted-foreground">
            <FiZap className="size-4" aria-hidden="true" />Accesos rápidos
          </h2>
          <ul className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            {rapidos.map((item) => <Acceso key={item.route} item={item} />)}
          </ul>
        </div>
      ) : null}
    </section>
  )
}
