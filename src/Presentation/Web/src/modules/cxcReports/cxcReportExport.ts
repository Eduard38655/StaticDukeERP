import type { CxcAdvancesReport, CxcDepositsReport, CxcFutureChecksReport, CxcBalanceReport, CxcCollectionsReport, CxcInvoiceRecordsReport, CxcMovementsReport, CxcNotesReport, CxcOtherIncomeReport, CxcReturnedChecksReport, CxcStatementReport } from './cxcReportsApi'
import { formatDate, toCsv, type BalanceFormat } from './cxcReportFilters'
import type { CxcCustomerDirectoryReport, CxcPaymentAgreementsReport } from './cxcReportsApi'
import type { AgingBuckets } from './cxcFrxFormats'

export type CxcReportData =
  | { kind: 'balance'; data: CxcBalanceReport; format: BalanceFormat; buckets?: AgingBuckets }
  | { kind: 'statement'; data: CxcStatementReport }
  | { kind: 'movements'; data: CxcMovementsReport }
  | { kind: 'invoice-records'; data: CxcInvoiceRecordsReport }
  | { kind: 'collections'; data: CxcCollectionsReport }
  | { kind: 'notes'; data: CxcNotesReport }
  | { kind: 'other-income'; data: CxcOtherIncomeReport; byType: boolean }
  | { kind: 'returned-checks'; data: CxcReturnedChecksReport }
  | { kind: 'advances'; data: CxcAdvancesReport }
  | { kind: 'deposits'; data: CxcDepositsReport }
  | { kind: 'future-checks'; data: CxcFutureChecksReport }
  | { kind: 'customer-directory'; data: CxcCustomerDirectoryReport }
  | { kind: 'payment-agreements'; data: CxcPaymentAgreementsReport; groupBy?: 'date' | 'customer' }

const status = (cancelled: boolean) => (cancelled ? 'Nulo' : 'Activo')

export function cxcReportCsv(report: CxcReportData): { fileName: string; csv: string } {
  switch (report.kind) {
    case 'customer-directory': {
      const { data } = report
      return {
        fileName: `cxc-clientes-${data.generatedAt.slice(0, 10)}.csv`,
        csv: toCsv(['Código', 'Cliente', 'RNC', 'Dirección', 'Teléfono', 'Celular', 'Correo', 'Tipo', 'Ciudad', 'Ruta', 'Sector', 'Condición', 'Vendedor', 'Límite de crédito', 'Ingreso', 'Nivel de precio', 'Tipo NCF', 'Sujeto a ITBIS', 'Incobrable', 'Estado', 'Última venta', 'Grupo'],
          data.lines.map((line) => [line.customerId, line.name, line.rnc, line.address, line.phone, line.cellphone, line.email,
            line.customerType, line.city, line.route, line.sector, line.condition, line.sellerName, line.creditLimit,
            formatDate(line.joinedDate), line.priceLevel, line.ncfTypeId, line.chargesItbis, line.uncollectible,
            status(line.cancelled), formatDate(line.lastInvoiceDate), line.group])),
      }
    }
    case 'payment-agreements': {
      const { data } = report
      return {
        fileName: `cxc-acuerdos-pagos-${data.from}-${data.to}.csv`,
        csv: toCsv(['Número', 'Código', 'Cliente', 'Fecha', 'Nota', 'Tanda', 'Monto', 'Estado', 'Código de situación'],
          data.lines.map((line) => [line.number, line.customerId, line.customerName, formatDate(line.date), line.note,
            line.shift, line.amount, status(line.cancelled), line.rawSituation ?? 'Desconocido'])),
      }
    }
    case 'balance': {
      const { data, format } = report
      const stamp = data.asOf
      if (format === 'aging') return {
        fileName: `cxc-antiguedad-saldos-${stamp}.csv`,
        csv: toCsv(['Código', 'Cliente', '1 a 30', '31 a 45', '46 a 60', '61 a 90', '91 a 120', 'Más de 120', 'Total'],
          data.customers.map((customer) => [customer.customerId, customer.name, customer.aging.upTo30, customer.aging.days31To45,
            customer.aging.days46To60, customer.aging.days61To90, customer.aging.days91To120, customer.aging.over120, customer.balance])),
      }
      if (format === 'summary') return {
        fileName: `cxc-resumido-clientes-${stamp}.csv`,
        csv: toCsv(['Código', 'Cliente', 'Teléfono', 'Documentos', 'Vencido', 'No vencido', 'Total'],
          data.customers.map((customer) => [customer.customerId, customer.name, customer.phone, customer.documents.length,
            customer.overdue, customer.notOverdue, customer.balance])),
      }
      return {
        fileName: `cxc-balance-${stamp}.csv`,
        csv: toCsv(['Código', 'Cliente', 'Vendedor', 'Fecha', 'Documento', 'NCF', 'Referencia', 'Vence', 'Días', 'Tipo', 'Monto', 'Balance', 'Vencido'],
          data.customers.flatMap((customer) => customer.documents.map((document) => [customer.customerId, customer.name, customer.sellerName,
            formatDate(document.date), document.document, document.ncf, document.reference, formatDate(document.dueDate),
            Math.max(document.days, 0), document.recordTypeDescription, document.total, document.balance, document.overdue]))),
      }
    }
    case 'statement': {
      const { data } = report
      return {
        fileName: `cxc-estado-cuenta-${data.customer.code}-${data.asOf}.csv`,
        csv: toCsv(['Documento', 'Fecha', 'Referencia', 'Vence', 'Días', 'NCF', 'Tipo', 'Total', 'Balance', 'Acumulado', 'CK-FT'],
          data.lines.map((line) => [line.document, formatDate(line.date), line.reference, formatDate(line.dueDate), line.days, line.ncf,
            line.recordTypeDescription, line.total, line.balance, line.running, line.futureCheck])),
      }
    }
    case 'movements': {
      const { data } = report
      return {
        fileName: `cxc-movimientos-${data.customer.code}-${data.to}.csv`,
        csv: toCsv(['Fecha', 'Documento', 'Tipo', 'Forma de pago', 'Referencia', 'Débito', 'Crédito', 'Pendiente', 'CK-FT', 'Acumulado'], [
          ['', '', 'Balance anterior', '', '', '', '', '', '', data.openingBalance],
          ...data.lines.map((line) => [formatDate(line.date), line.document, line.typeDescription, line.paymentMethod, line.reference,
            line.debit, line.credit, line.pending, line.futureCheck, line.running]),
        ]),
      }
    }
    case 'invoice-records': {
      const { data } = report
      return {
        fileName: `cxc-registros-facturas-${data.from}-${data.to}.csv`,
        csv: toCsv(['Fecha', 'Documento', 'NCF', 'Código', 'Cliente', 'Tipo', 'Exento', 'Gravado', 'ITBIS', 'Monto', 'Balance', 'Vendedor', 'Estado'],
          data.lines.map((line) => [formatDate(line.date), line.document, line.ncf, line.customerId, line.customerName, line.recordTypeDescription,
            line.exempt, line.taxed, line.itbis, line.total, line.balance, line.sellerName, status(line.cancelled)])),
      }
    }
    case 'collections': {
      const { data } = report
      return {
        fileName: `cxc-cobros-${data.from}-${data.to}.csv`,
        csv: toCsv(['Documento', 'Fecha', 'Código', 'Cliente', 'Vendedor', 'Moneda', 'Forma de pago', 'Subtotal', 'Descuento', 'Retención ISR', 'Retención ITBIS', 'Neto', 'Cheque devuelto', 'Estado'],
          data.lines.map((line) => [line.document, formatDate(line.date), line.customerId, line.customerName, line.sellerName, line.currencyAbbreviation,
            line.paymentMethod, line.subtotal, line.discount, line.isrRetention, line.itbisRetention, line.net, line.returnedCheck, status(line.cancelled)])),
      }
    }
    case 'notes': {
      const { data } = report
      return {
        fileName: `cxc-notas-${data.noteType === 'debit' ? 'debito' : 'credito'}-${data.from}-${data.to}.csv`,
        csv: toCsv(['Fecha', 'Registro', 'Factura', 'Días', 'Código', 'Cliente', 'RNC', 'NCF', 'NCF modificado', 'Concepto', 'Devolución', 'Gravado', 'Exento', 'ITBIS', 'Total', 'Vendedor', 'Moneda', 'Estado'],
          data.lines.map((line) => [formatDate(line.date), line.document, line.invoiceNumber, line.days, line.customerId, line.customerName, line.rnc,
            line.ncf, line.modifiedNcf, line.concept, line.isReturn, line.taxed, line.exempt, line.itbis, line.total, line.sellerName,
            line.currencyAbbreviation, status(line.cancelled)])),
      }
    }
    case 'other-income': {
      const { data } = report
      return {
        fileName: `cxc-otros-ingresos-${data.from}-${data.to}.csv`,
        csv: toCsv(['Fecha', 'Documento', 'Referencia', 'A nombre de', 'Concepto', 'Tipo', 'Forma de pago', 'Moneda', 'Total', 'Estado'],
          data.lines.map((line) => [formatDate(line.date), line.document, line.reference, line.name, line.concept, line.typeDescription,
            line.paymentMethod, line.currencyAbbreviation, line.total, status(line.cancelled)])),
      }
    }
    case 'returned-checks': {
      const { data } = report
      return {
        fileName: `cxc-cheques-devueltos-${data.to}.csv`,
        csv: toCsv(['Fecha', 'Documento', 'No. cheque', 'Código', 'Cliente', 'Banco', 'Cuenta', 'Concepto', 'Cheque', 'Cargo', 'Total', 'Balance', 'Moneda', 'Estado'],
          data.lines.map((line) => [formatDate(line.date), line.document, line.checkNumber, line.customerId, line.customerName, line.bankName,
            line.accountNumber, line.concept, line.checkAmount, line.charge, line.total, line.balance, line.currencyAbbreviation, status(line.cancelled)])),
      }
    }
    case 'advances': {
      const { data } = report
      return {
        fileName: `cxc-cobros-adelantado-${data.from}-${data.to}.csv`,
        csv: toCsv(['Fecha', 'Documento', 'Referencia', 'Código', 'Cliente', 'Concepto', 'Forma de pago', 'Moneda', 'Monto', 'Aplicado', 'Balance', 'Estado', 'Aplicaciones'],
          data.lines.map((line) => [formatDate(line.date), line.document, line.reference, line.customerId, line.name, line.concept, line.paymentMethod,
            line.currencyAbbreviation, line.total, line.applied, line.balance, status(line.cancelled),
            line.applications.map((application) => `${application.document} ${formatDate(application.date)} ${application.invoiceNumber} ${application.amount}`).join(' | ')])),
      }
    }
    case 'deposits': {
      const { data } = report
      return {
        fileName: `cxc-depositos-cobros-${data.from}-${data.to}.csv`,
        csv: toCsv(['Fecha', 'Registro', 'Cuenta', 'Banco', 'Cobros', 'Efectivo', 'Cheques', 'Total', 'Moneda', 'Estado'],
          data.lines.map((line) => [formatDate(line.date), line.number, line.accountNumber, line.bankName, line.count, line.cash, line.check,
            line.total, line.currencyAbbreviation, status(line.cancelled)])),
      }
    }
    case 'future-checks': {
      const { data } = report
      return {
        fileName: `cxc-cheques-futuros-${data.from}-${data.to}.csv`,
        csv: toCsv(['Documento', 'Registro', 'Depositar', 'Código', 'Cliente', 'Cheque', 'Banco', 'Monto', 'Cobrado en', 'Moneda', 'Estado'],
          data.lines.map((line) => [line.document, formatDate(line.date), formatDate(line.depositDate), line.customerId, line.customerName,
            line.checkNumber, line.bankName, line.total, line.cashedBy, line.currencyAbbreviation, status(line.cancelled)])),
      }
    }
  }
}
