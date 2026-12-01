import type { JournalDetail } from '@/modules/accounting/accountingReadApi'

/**
 * Diseño de CONREPREGISTROS01: conceptos ConReg/conreg2/conreg3, línea de tipo «destip» solo cuando difiere del concepto
 * (printwhen conreg # Destip), totales «Total General» = Σ mondeb/moncre de los renglones (total=2 reset=1).
 */
export function journalEntryPrintLayout(detail: JournalDetail) {
  const concepts = [detail.header.concept, detail.concept2, detail.concept3].map((value) => value?.trim() ?? '').filter(Boolean)
  const type = detail.typeDescription?.trim() ?? ''
  const round = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100
  return {
    number: detail.header.number,
    reference: detail.header.reference,
    date: detail.header.date,
    concepts,
    typeLine: type && type !== detail.header.concept.trim() ? `${type} [${detail.header.type}]` : '',
    cancelled: detail.header.rawCancellationStatus !== 0,
    lines: detail.lines,
    totalDebits: round(detail.lines.reduce((sum, line) => sum + line.debit, 0)),
    totalCredits: round(detail.lines.reduce((sum, line) => sum + line.credit, 0)),
    userId: detail.userId,
    warnings: detail.warnings,
  }
}
