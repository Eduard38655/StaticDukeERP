import { useCallback, useState } from 'react'
import { Link } from 'react-router-dom'
import { useAccess } from '@/modules/security/useAccess'
import { AppDialog } from '@/components/ui/AppDialog'
import { formatearMonto } from '@/Views/contabilidad/lib/formato'
import { formatAccountingDate as formatearFecha } from './accountingReadFormatting'
import { getJournalDetail } from './accountingReadApi'
import { useAccountingRead } from './useAccountingRead'
import { DisplayField, ReadState, RawStatus, tableClass } from './AccountingReadShared'
import { JournalEntryActions } from '@/modules/contabilidadFiscal/JournalEntryActions'

export function JournalDetailDialog({ number, close }: { number: string; close: () => void }) {
  const [retry, setRetry] = useState(0)
  const load = useCallback((signal: AbortSignal) => getJournalDetail(number, signal), [number])
  const result = useAccountingRead(`detail:${number}:${retry}`, load)
  const detail = result.data
  const canPrint = useAccess(676, 'print')
  return <AppDialog open size="xl" title={`Entrada de diario ${number}`} description="Cabecera y renglones guardados del documento." onClose={close}>
    <ReadState loading={result.loading} error={result.error} retry={() => setRetry((value) => value + 1)} />
    {detail ? <div className="space-y-5">
      <JournalEntryActions detail={detail} changed={() => setRetry((value) => value + 1)} />
      {canPrint ? <Link to={`/contabilidad/reportes/entrada/imprimir?numero=${encodeURIComponent(detail.header.number)}`} className="inline-flex min-h-11 items-center rounded-lg border border-border px-4 text-sm">Imprimir entrada (CONREPREGISTROS01)</Link> : null}
      {detail.warnings.length ? <div role="status" className="rounded-lg border border-amber-300 bg-amber-50 p-4 text-sm text-amber-950"><p className="font-semibold">Revisa las advertencias del documento</p><ul className="mt-2 list-disc space-y-1 pl-5">{detail.warnings.map((warning, index) => <li key={index}>{warning}</li>)}</ul></div> : null}
      <dl className="grid min-w-0 gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <DisplayField label="Número" value={detail.header.number} /><DisplayField label="Fecha" value={formatearFecha(detail.header.date)} />
        <DisplayField label="Tipo" value={`${detail.header.type}${detail.typeDescription ? ` · ${detail.typeDescription}` : ''}`} />
        <DisplayField label="Referencia" value={detail.header.reference} /><DisplayField label="Concepto" value={detail.header.concept} />
        <DisplayField label="Concepto adicional 2" value={detail.concept2} /><DisplayField label="Concepto adicional 3" value={detail.concept3} />
        <DisplayField label="NCF" value={detail.ncf} /><DisplayField label="Usuario registrado" value={detail.userId} />
        <DisplayField label="Fecha de registro" value={detail.createdAt ? formatearFecha(detail.createdAt) : null} />
        <DisplayField label="Estado" value={<RawStatus value={detail.header.rawCancellationStatus} />} /><DisplayField label="Estado de posteo guardado" value={detail.header.rawPostingStatus} />
      </dl>
      {detail.header.rawCancellationStatus !== 0 ? <dl className="grid gap-4 rounded-lg border border-border p-4 sm:grid-cols-3"><DisplayField label="Fecha de anulación" value={formatearFecha(detail.cancelledAt)} /><DisplayField label="Usuario de anulación" value={detail.cancelledBy} /><DisplayField label="Motivo de anulación" value={detail.cancellationReason} /></dl> : null}
      <div className="overflow-x-auto" role="region" aria-label="Renglones guardados de la entrada" tabIndex={0}><table className={`${tableClass} min-w-[640px]`}><thead><tr><th>Orden / ID</th><th>Cuenta / descripción</th><th className="text-right">Débito</th><th className="text-right">Crédito</th></tr></thead><tbody>{detail.lines.map((line, index) => <tr key={`${line.id}:${index}`}><td>{line.order}<p className="text-xs text-muted-foreground">ID {line.id}</p></td><td><strong className="font-mono text-xs">{line.accountCode}</strong><p className="mt-1 max-w-96 whitespace-normal [overflow-wrap:anywhere]">{line.accountDescription ?? 'Descripción no disponible'}</p></td><td className="whitespace-nowrap text-right tabular-nums">{formatearMonto(line.debit)}</td><td className="whitespace-nowrap text-right tabular-nums">{formatearMonto(line.credit)}</td></tr>)}</tbody><tfoot className="border-t border-border font-semibold"><tr><td colSpan={2}>Totales de renglones</td><td className="text-right tabular-nums">{formatearMonto(detail.detailDebits)}</td><td className="text-right tabular-nums">{formatearMonto(detail.detailCredits)}</td></tr><tr><td colSpan={2}>Totales de cabecera</td><td className="text-right tabular-nums">{formatearMonto(detail.header.debits)}</td><td className="text-right tabular-nums">{formatearMonto(detail.header.credits)}</td></tr></tfoot></table></div>
      {!detail.lines.length ? <p className="text-sm text-muted-foreground">La entrada no contiene renglones guardados.</p> : null}
    </div> : null}
  </AppDialog>
}
