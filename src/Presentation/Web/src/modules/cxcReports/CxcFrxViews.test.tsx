import { describe, expect, it } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import { FrxOutputView } from './CxcFrxViews'
import type { FrxOutput } from './cxcFrxFormats'

const company = { name: 'EMPRESA DE PRUEBA', address: 'Calle 1', phone: '809-555-0000', rnc: '1-01-00000-0' }

describe('vista de los formatos FRX', () => {
  it('imprime la tabla con grupo, subtotal, total y el FRX legacy', () => {
    const output: FrxOutput = { type: 'table', frx: 'CXCREPBALANCEFECHA006', fileName: 'x.csv', landscape: true, table: {
      columns: [{ label: 'Código', kind: 'code' }, { label: 'Cliente' }, { label: 'Total', kind: 'money' }],
      groups: [{ heading: 'Vendedor: ANA [7]', rows: [[1, 'CLIENTE', 1234.5]], subtotal: ['', 'Totales', 1234.5] }],
      total: ['', 'Total general', 1234.5],
    } }
    const html = renderToStaticMarkup(<FrxOutputView output={output} />)
    expect(html).toContain('Vendedor: ANA [7]')
    expect(html).toContain('1,234.50')
    expect(html).toContain('Formato: CXCREPBALANCEFECHA006')
  })

  it('imprime cartas con la empresa, el texto del FRX y las firmas', () => {
    const output: FrxOutput = { type: 'letters', frx: 'CXCREPCARTA001', fileName: 'x.csv', letter: 'collection', company, asOf: '2026-07-31', letters: [{
      customerId: 1, name: 'CLIENTE', lines: ['[1] CLIENTE'], columns: [{ label: 'Documento' }, { label: 'Balance', kind: 'money' }],
      rows: [['B1', 100]], totals: [['Total pendiente', 100]],
    }] }
    const html = renderToStaticMarkup(<FrxOutputView output={output} />)
    expect(html).toContain('EMPRESA DE PRUEBA')
    expect(html).toContain('31 de julio del 2026')
    expect(html).toContain('Data Crédito')
    expect(html).toContain('Encargada Cuentas por Cobrar')
  })

  it('imprime plantillas y etiquetas con código de barras', () => {
    const cards = renderToStaticMarkup(<FrxOutputView output={{ type: 'cards', frx: 'CXCREPCLIENTES008', fileName: 'x.csv', cards: [{ customerId: 1, title: '[1] CLIENTE', cancelled: true, fields: [['RNC', '']] }] }} />)
    expect(cards).toContain('[1] CLIENTE · NULO')
    const labels = renderToStaticMarkup(<FrxOutputView output={{ type: 'labels', frx: 'CXCREPETIQUETAS001', fileName: 'x.csv', labels: [{ key: '1-0', company: 'EMPRESA', phone: '809', barcode: '31', line1: 'CLIENTE', line2: '' }] }} />)
    expect(labels).toContain('<svg')
    expect(labels).toContain('Código de barras 31')
  })
})
