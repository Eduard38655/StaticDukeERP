import type { ReactNode } from 'react'
import { Button } from '@/components/ui/button'

export const inputClass = 'min-h-11 w-full min-w-0 rounded-lg border border-border bg-background px-3 text-sm'
export const panelClass = 'min-w-0 rounded-xl border border-border bg-card p-4 sm:p-5'
export const tableClass = 'w-full text-left text-sm [&_th]:whitespace-nowrap [&_th]:px-3 [&_th]:py-3 [&_td]:px-3 [&_td]:py-3 [&_tbody_tr]:border-t [&_tbody_tr]:border-border/60'

export function Field({ label, children }: { label: string; children: ReactNode }) {
  return <label className="flex min-w-0 flex-col gap-1.5 text-sm"><span className="font-medium">{label}</span>{children}</label>
}
export function ReadState({ loading, error, retry }: { loading: boolean; error: string; retry: () => void }) {
  if (loading) return <p role="status" className="py-5 text-sm text-muted-foreground">Cargando…</p>
  if (error) return <div role="alert" className="my-4 space-y-3 rounded-lg border border-red-200 bg-red-50 p-4 text-sm text-red-900"><p>{error}</p><Button variant="outline" onClick={retry} className="min-h-11">Reintentar consulta</Button></div>
  return null
}
export function RawStatus({ value }: { value: number }) {
  return <span className="whitespace-nowrap rounded-md bg-muted px-2 py-1 text-xs">{value === 0 ? 'Activo' : value === 1 ? 'Anulado' : `Estado ${value}`}</span>
}
export function PageControls({ page, totalPages, totalItems, loading, change }: { page: number; totalPages: number; totalItems: number; loading: boolean; change: (page: number) => void }) {
  return <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-border pt-4 text-sm">
    <p>{totalItems} registros · Página {page} de {Math.max(1, totalPages)}</p>
    <div className="flex gap-2"><Button variant="outline" className="min-h-11" disabled={loading || page <= 1} onClick={() => change(page - 1)}>Anterior</Button><Button variant="outline" className="min-h-11" disabled={loading || page >= totalPages} onClick={() => change(page + 1)}>Siguiente</Button></div>
  </div>
}
export function DisplayField({ label, value }: { label: string; value: ReactNode }) {
  return <div className="min-w-0 [overflow-wrap:anywhere]"><dt className="text-xs text-muted-foreground">{label}</dt><dd className="mt-1 text-sm">{value === '' || value === null ? '—' : value}</dd></div>
}
