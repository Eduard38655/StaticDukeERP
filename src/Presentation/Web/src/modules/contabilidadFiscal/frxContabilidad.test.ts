import { describe, expect, it } from 'vitest'
import { routeAccess } from '@/modules/security/access'
import type { JournalDetail } from '@/modules/accounting/accountingReadApi'
import { frxContabilidad } from './frxContabilidad'
import { journalEntryPrintLayout } from './journalEntryPrint'

const detail = (patch: Partial<JournalDetail> = {}): JournalDetail => ({
  header: { number: 'AB1', date: '2026-10-23', reference: 'R1', type: 'AB', concept: 'Pago', debits: 5, credits: 5, rawCancellationStatus: 0, rawPostingStatus: 0 },
  concept2: ' Segundo ', concept3: null, ncf: '', userId: 5, createdAt: null, cancelledAt: '1900-01-01', cancelledBy: 0, cancellationReason: '',
  typeDescription: 'Ajustes', warnings: [], detailDebits: 5, detailCredits: 5,
  lines: [{ id: 1, order: 1, accountCode: '1101', accountDescription: 'Caja', debit: 2.1, credit: 0 }, { id: 2, order: 2, accountCode: '1101', accountDescription: 'Caja', debit: 2.9, credit: 0 }, { id: 3, order: 3, accountCode: '2101', accountDescription: null, debit: 0, credit: 5 }],
  ...patch,
})

describe('FRX de contabilidad (ola 3)', () => {
  it('cita los 10 formatos de Reports\\Contabilidad con su impresión web', () => {
    expect(Object.keys(frxContabilidad)).toHaveLength(10)
    for (const path of Object.values(frxContabilidad)) expect(path.startsWith('/contabilidad/reportes/')).toBe(true)
  })

  it('CONREPREGISTROS01 suma los renglones, lista conceptos y muestra el tipo solo si difiere del concepto', () => {
    const layout = journalEntryPrintLayout(detail())
    expect(layout.concepts).toEqual(['Pago', 'Segundo'])
    expect(layout.typeLine).toBe('Ajustes [AB]')
    expect([layout.totalDebits, layout.totalCredits]).toEqual([5, 5])
    expect(journalEntryPrintLayout(detail({ typeDescription: 'Pago' })).typeLine).toBe('')
    expect(journalEntryPrintLayout(detail({ header: { ...detail().header, rawCancellationStatus: 1 } })).cancelled).toBe(true)
  })

  it('la impresión individual exige Imprimir en 676 (consulta de entradas)', () => {
    expect(routeAccess('/contabilidad/reportes/entrada/imprimir')).toEqual({ codes: [676], capability: 'print' })
  })
})
