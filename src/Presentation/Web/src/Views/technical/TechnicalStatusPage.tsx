import { useEffect } from 'react'
import { FiActivity, FiCheckCircle, FiRefreshCw, FiServer, FiWifiOff } from 'react-icons/fi'
import { Button } from '@/components/ui/button'
import { ES_MODO_ESTATICO } from '@/lib/http'
import { useTechnicalStore } from './store'

function formatUtc(value: string | undefined) {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? value : `${date.toLocaleString('es-DO', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'UTC' })} UTC`
}

export default function TechnicalStatusPage() {
  const { health, info, cargar } = useTechnicalStore()
  useEffect(() => { if (!ES_MODO_ESTATICO) void cargar() }, [cargar])
  const isLoading = !ES_MODO_ESTATICO && (health.isPending || info.isPending)
  const isOnline = Boolean(health.data && info.data)
  const isOffline = Boolean(health.error || info.error)

  return <section className="space-y-8" aria-labelledby="technical-status-title"><div className="flex flex-col gap-5 border-b border-border pb-8 md:flex-row md:items-end md:justify-between"><div className="space-y-3"><div className="flex items-center gap-2 text-sm font-medium uppercase tracking-[0.18em] text-muted-foreground"><FiActivity className="size-4 text-primary" aria-hidden="true" />{ES_MODO_ESTATICO ? 'Demostración local' : 'Consola operativa'}</div><h1 id="technical-status-title" className="text-4xl font-semibold tracking-tight sm:text-5xl">Estado de la plataforma</h1><p className="max-w-2xl text-base leading-7 text-muted-foreground">{ES_MODO_ESTATICO ? 'No hay API conectada. Los módulos muestran datos ficticios guardados en este navegador.' : 'Una lectura rápida de la API y del entorno que sostienen DukeERP.'}</p></div>{!ES_MODO_ESTATICO ? <Button type="button" variant="outline" className="pointer-coarse:min-h-11" onClick={() => void cargar()} disabled={isLoading}><FiRefreshCw className={isLoading ? 'animate-spin' : undefined} aria-hidden="true" />Reintentar</Button> : null}</div>{!ES_MODO_ESTATICO && isOffline ? <div className="flex gap-3 border border-destructive/30 bg-destructive/10 p-5" role="alert"><FiWifiOff className="size-5 text-destructive" aria-hidden="true" /><p className="font-medium text-destructive">La API no responde</p></div> : null}<div className="grid gap-4 md:grid-cols-3"><article className="border border-border bg-card p-5"><p className="text-sm text-muted-foreground">{ES_MODO_ESTATICO ? 'Conexión' : 'Estado de API'}</p><p className="mt-2 text-2xl font-semibold">{ES_MODO_ESTATICO ? 'Modo estático' : isLoading ? 'Comprobando…' : isOnline ? 'API operativa' : 'Sin conexión'}</p>{isOnline ? <FiCheckCircle className="mt-4 size-6 text-emerald-600" aria-label="Operativa" /> : <FiServer className="mt-4 size-6 text-muted-foreground" aria-hidden="true" />}</article><article className="border border-border bg-card p-5"><p className="text-sm text-muted-foreground">{ES_MODO_ESTATICO ? 'Datos' : 'Versión'}</p><p className="mt-2 text-2xl font-semibold">{ES_MODO_ESTATICO ? 'Ficticios' : info.data?.version ?? '—'}</p></article><article className="border border-border bg-card p-5"><p className="text-sm text-muted-foreground">{ES_MODO_ESTATICO ? 'Almacenamiento' : 'Entorno'}</p><p className="mt-2 text-2xl font-semibold">{ES_MODO_ESTATICO ? 'Este navegador' : info.data?.environment ?? '—'}</p>{!ES_MODO_ESTATICO ? <p className="mt-4 text-xs text-muted-foreground">Última lectura: {formatUtc(info.data?.utcTime)}</p> : null}</article></div></section>
}
