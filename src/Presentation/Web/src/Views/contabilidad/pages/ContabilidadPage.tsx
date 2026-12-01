import { useLayoutEffect, useRef, useState } from 'react'
import { FiArrowUpRight, FiRefreshCw } from 'react-icons/fi'
import { Button } from '@/components/ui/button'
import { AppDialog } from '@/components/ui/AppDialog'
import { PageHeader } from '@/components/ui/PageHeader'
import { useAccess } from '@/modules/security/useAccess'
import { usePeriodosContables } from '../api/consultas'
import { TablaPeriodos } from '../components/TablaPeriodos'
import { AccountCatalogPanel, EntryTypeCatalogPanel } from '@/modules/accounting/AccountingCatalogs'
import { JournalHistory } from '@/modules/accounting/JournalHistory'
import { FiscalClosesPanel } from '@/modules/accounting/FiscalClosesPanel'
import { AccountingReportsPanel } from '@/modules/accounting/AccountingReportsPanel'
import { AccountConfigurationsPanel } from '@/modules/accounting/AccountConfigurationsPanel'
import { AccountingFiscalCloseCreate, AccountingJournalCreate } from '@/modules/accounting/AccountingCreateForms'
import { AccountMaintenancePanel, ClosingPreviewPanel, EntryTypeMaintenancePanel, OpeningBalancePanel, PeriodMaintenancePanel } from '@/modules/contabilidadFiscal/AccountingMaintenancePanels'
import { PostingPanel } from '@/modules/contabilidadVehiculos/PostingPanel'
import { FinancialStatementsPanel } from '@/modules/contabilidadVehiculos/FinancialStatementsPanel'
import { LedgerReportsPanel } from '@/modules/contabilidadFiscal/LedgerReportsPanel'

type Section = 'catalog' | 'types' | 'periods' | 'configurations' | 'journal' | 'closes' | 'reports' | 'new-entry' | 'new-close' | 'closing' | 'opening' | 'pase'

export function ContabilidadPage() {
  const [selected, setSelected] = useState<Section | null>(null)
  const launcher = useRef<HTMLButtonElement | null>(null)
  const container = useRef<HTMLElement | null>(null)
  useLayoutEffect(() => {
    if (selected === null && launcher.current?.isConnected) launcher.current.focus()
  }, [selected])
  const close = () => {
    // Close the native top layer before unmount; restore focus after React commits.
    container.current?.querySelector<HTMLDialogElement>('dialog[open]')?.close()
    setSelected(null)
  }
  return <section ref={container} className="min-w-0 space-y-5" aria-labelledby="contabilidad-title" onClickCapture={(event) => {
    const button = (event.target as Element).closest('button[aria-haspopup="dialog"]')
    if (button instanceof HTMLButtonElement) launcher.current = button
  }}>
    <PageHeader id="contabilidad-title" context="Financiero" title="Contabilidad general" description="Elige una función para abrir su pantalla de consulta." />
    <div className="grid min-w-0 gap-3 sm:grid-cols-2 xl:grid-cols-3">
      <SectionButton code={600} title="Catálogo de cuentas" description="Cuentas, clasificación y saldos iniciales." onClick={() => setSelected('catalog')} />
      <SectionButton code={601} title="Tipos de transacción" description="Tipos registrados y sus secuencias." onClick={() => setSelected('types')} />
      <SectionButton code={602} title="Períodos contables" description="Períodos registrados, fechas y estados." onClick={() => setSelected('periods')} />
      <SectionButton code={18} title="Configuración de cuentas" description="Cuentas de inventario y costo asignadas." onClick={() => setSelected('configurations')} />
      <SectionButton code={676} title="Entradas de diario" description="Busca entradas y revisa sus renglones." onClick={() => setSelected('journal')} />
      <CreateEntryButton onClick={() => setSelected('new-entry')} />
      <SectionButton code={631} title="Cierres fiscales" description="Consulta los cierres que ya están guardados." onClick={() => setSelected('closes')} />
      <CreateCloseButton onClick={() => setSelected('new-close')} />
      <SectionButton code={630} title="Asientos de cierre" description="Vista previa del asiento de cierre de cuentas nominales." onClick={() => setSelected('closing')} />
      <SectionButton code={632} title="Posteo de balance inicial" description="Postea los saldos iniciales del catálogo." onClick={() => setSelected('opening')} />
      <SectionButton code={633} title="Pase a contabilidad" description="Asiento diario de ventas, compras, cobros y devoluciones pendientes." onClick={() => setSelected('pase')} />
      <ReportButton onClick={() => setSelected('reports')} />
    </div>
    <p className="text-sm text-muted-foreground">Los estados financieros se arman por grupos del catálogo (el diseño configurable del sistema anterior está vacío). El pase solo contabiliza las clases con reglas reconstruidas.</p>
    {selected ? <AccountingSectionDialog section={selected} close={close} /> : null}
  </section>
}

function SectionButton({ code, title, description, onClick }: { code: number; title: string; description: string; onClick: () => void }) {
  const allowed = useAccess(code)
  return allowed ? <Launcher title={title} description={description} onClick={onClick} /> : null
}

function ReportButton({ onClick }: { onClick: () => void }) {
  const catalogAllowed = useAccess(651, 'print')
  const journalAllowed = useAccess(654, 'print')
  const ledgerAllowed = [useAccess(652, 'print'), useAccess(653, 'print'), useAccess(655, 'print')].some(Boolean)
  return catalogAllowed || journalAllowed || ledgerAllowed ? <Launcher title="Reportes contables" description="Catálogo, diario, balanza, mayor, actividad y estados financieros para imprimir o guardar PDF." onClick={onClick} /> : null
}

function CreateEntryButton({ onClick }: { onClick: () => void }) {
  const createAllowed = useAccess(626, 'create')
  const catalogAllowed = useAccess(600)
  const typesAllowed = useAccess(601)
  const allowed = createAllowed && catalogAllowed && typesAllowed
  return allowed ? <Launcher title="Crear asiento" description="Registra una entrada manual balanceada." onClick={onClick} /> : null
}

function CreateCloseButton({ onClick }: { onClick: () => void }) {
  const createAllowed = useAccess(631, 'create')
  const periodsAllowed = useAccess(602)
  const allowed = createAllowed && periodsAllowed
  return allowed ? <Launcher title="Crear cierre fiscal" description="Ejecuta el proceso contable de cierre anual." onClick={onClick} /> : null
}

function Launcher({ title, description, onClick }: { title: string; description: string; onClick: () => void }) {
  return <button type="button" onClick={onClick} aria-haspopup="dialog" aria-label={`Abrir ${title}`} className="group flex min-h-28 min-w-0 items-start gap-4 rounded-xl border border-border bg-card p-5 text-left hover:border-primary/50 hover:bg-muted/40 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary">
    <span className="min-w-0 flex-1"><span className="block font-semibold">{title}</span><span className="mt-2 block text-sm text-muted-foreground">{description}</span></span><FiArrowUpRight aria-hidden="true" className="mt-1 shrink-0 text-muted-foreground" />
  </button>
}

export function AccountingSectionDialog({ section, close }: { section: Section; close: () => void }) {
  const [revision, setRevision] = useState(0)
  const allowed = useAccess(({ catalog: 600, types: 601, periods: 602, configurations: 18, journal: 676, closes: 631, reports: -1, 'new-entry': 626, 'new-close': 631, closing: 630, opening: 632, pase: 633 })[section], section === 'new-entry' || section === 'new-close' ? 'create' : 'consult')
  const catalogPrint = useAccess(651, 'print')
  const journalPrint = [useAccess(654, 'print'), useAccess(652, 'print'), useAccess(653, 'print'), useAccess(655, 'print')].some(Boolean)
  const title = { catalog: 'Catálogo de cuentas', types: 'Tipos de transacción', periods: 'Períodos contables', configurations: 'Configuración de cuentas', journal: 'Entradas de diario', closes: 'Cierres fiscales', reports: 'Reportes contables', 'new-entry': 'Crear asiento de diario', 'new-close': 'Crear cierre fiscal', closing: 'Asientos de cierre', opening: 'Posteo de balance inicial', pase: 'Pase a contabilidad' }[section]
  const canLoadCatalog = useAccess(600)
  const canLoadEntryTypes = useAccess(601)
  const canLoadEntryDependencies = canLoadCatalog && canLoadEntryTypes
  const canLoadCloseDependencies = useAccess(602)
  if (!(section === 'reports' ? catalogPrint || journalPrint : allowed)) return null
  if (section === 'new-entry' && !canLoadEntryDependencies || section === 'new-close' && !canLoadCloseDependencies) return null
  if (section === 'new-entry') return <AccountingJournalCreate close={close} saved={() => setRevision((value) => value + 1)} />
  if (section === 'new-close') return <AccountingFiscalCloseCreate close={close} saved={() => setRevision((value) => value + 1)} />
  return <AppDialog open size="xl" title={title} description="Consulta de información guardada." onClose={close} footer={<Button type="button" variant="outline" className="min-h-11" onClick={close}>Cerrar pantalla</Button>}>
    <div className="min-w-0 space-y-4">
      {section !== 'reports' ? <div className="flex justify-end"><Button type="button" variant="outline" className="min-h-11" onClick={() => setRevision((value) => value + 1)}><FiRefreshCw aria-hidden="true" />Actualizar consulta</Button></div> : null}
      {section === 'catalog' ? <><AccountMaintenancePanel changed={() => setRevision((value) => value + 1)} /><AccountCatalogPanel revision={revision} /></> : null}
      {section === 'types' ? <><EntryTypeMaintenancePanel changed={() => setRevision((value) => value + 1)} /><EntryTypeCatalogPanel revision={revision} /></> : null}
      {section === 'periods' ? <><PeriodMaintenancePanel changed={() => setRevision((value) => value + 1)} /><PeriodsPanel key={revision} /></> : null}
      {section === 'closing' ? <ClosingPreviewPanel /> : null}
      {section === 'opening' ? <OpeningBalancePanel changed={() => setRevision((value) => value + 1)} /> : null}
      {section === 'pase' ? <PostingPanel changed={() => setRevision((value) => value + 1)} /> : null}
      {section === 'configurations' ? <AccountConfigurationsPanel revision={revision} /> : null}
      {section === 'journal' ? <JournalHistory revision={revision} /> : null}
      {section === 'closes' ? <FiscalClosesPanel revision={revision} /> : null}
      {section === 'reports' ? <><AccountingReportsPanel /><LedgerReportsPanel /><FinancialStatementsPanel /></> : null}
    </div>
  </AppDialog>
}

function PeriodsPanel() {
  const periodos = usePeriodosContables()
  return <TablaPeriodos periodos={periodos.data} cargando={periodos.isPending} error={periodos.isError} />
}
