import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { useAccess } from '@/modules/security/useAccess'
import { Field, inputClass, panelClass } from '@/modules/accounting/AccountingReadShared'
import { balanceFilterError, incomeFilterError } from './contabilidadVehiculos'

const today = () => new Date().toLocaleDateString('en-CA')

/** Estados financieros por grupos del catálogo (inferido): mismos permisos de impresión que 652/653/655. */
export function FinancialStatementsPanel() {
  const allowed = [useAccess(652, 'print'), useAccess(653, 'print'), useAccess(655, 'print')].some(Boolean)
  const navigate = useNavigate()
  const [income, setIncome] = useState(() => ({ from: `${today().slice(0, 4)}-01-01`, to: today(), level: '3' }))
  const [balance, setBalance] = useState(() => ({ asOf: today(), level: '3' }))
  const [error, setError] = useState('')
  if (!allowed) return null
  const openIncome = (event: FormEvent) => {
    event.preventDefault()
    const invalid = incomeFilterError(income.from, income.to, Number(income.level))
    if (invalid) { setError(invalid); return }
    setError('')
    navigate(`/contabilidad/reportes/estado-resultados/imprimir?${new URLSearchParams(income)}`)
  }
  const openBalance = (event: FormEvent) => {
    event.preventDefault()
    const invalid = balanceFilterError(balance.asOf, Number(balance.level))
    if (invalid) { setError(invalid); return }
    setError('')
    navigate(`/contabilidad/reportes/balance-general/imprimir?${new URLSearchParams(balance)}`)
  }
  return <article className={panelClass} aria-labelledby="statements-title">
    <h2 id="statements-title" className="font-semibold">Estados financieros</h2>
    <p className="mt-1 text-sm text-muted-foreground">Se arman por grupos del catálogo (1 activos, 2 pasivos, 3 capital, 4 ingresos, 5 costos, 6 gastos) a partir de la balanza: el diseño de estados del sistema anterior está vacío.</p>
    <form onSubmit={openIncome} className="mt-4 grid min-w-0 gap-3 sm:grid-cols-[1fr_1fr_8rem_auto] sm:items-end">
      <Field label="Desde (resultados)"><input type="date" className={inputClass} value={income.from} onChange={(event) => setIncome({ ...income, from: event.target.value })} /></Field>
      <Field label="Hasta (resultados)"><input type="date" className={inputClass} value={income.to} onChange={(event) => setIncome({ ...income, to: event.target.value })} /></Field>
      <Field label="Nivel"><input className={inputClass} inputMode="numeric" maxLength={2} value={income.level} onChange={(event) => setIncome({ ...income, level: event.target.value })} /></Field>
      <Button type="submit" className="min-h-11">Abrir estado de resultados</Button>
    </form>
    <form onSubmit={openBalance} className="mt-4 grid min-w-0 gap-3 border-t border-border pt-4 sm:grid-cols-[1fr_8rem_auto] sm:items-end">
      <Field label="Fecha de corte (balance)"><input type="date" className={inputClass} value={balance.asOf} onChange={(event) => setBalance({ ...balance, asOf: event.target.value })} /></Field>
      <Field label="Nivel (balance)"><input className={inputClass} inputMode="numeric" maxLength={2} value={balance.level} onChange={(event) => setBalance({ ...balance, level: event.target.value })} /></Field>
      <Button type="submit" variant="outline" className="min-h-11">Abrir balance general</Button>
    </form>
    {error ? <p role="alert" className="mt-3 text-sm text-destructive">{error}</p> : null}
  </article>
}
