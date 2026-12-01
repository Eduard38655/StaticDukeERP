// Read-only UI QA with synthetic HTTP responses. No ASP.NET or SQL connection.
// Starts Vite and a private headless Edge profile; closes both on completion.
import { spawn } from 'node:child_process'
import { mkdtemp, readFile, writeFile } from 'node:fs/promises'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
import { setTimeout as delay } from 'node:timers/promises'

const repository = process.cwd()
const webRoot = path.join(repository, 'src/Presentation/Web')
const origin = 'http://127.0.0.1:5208'
const output = path.join(repository, 'specs/migration/evidence')
process.env.VITE_API_BASE_URL = origin
process.env.VITE_API_URL = origin
const { createServer } = await import(pathToFileURL(path.join(webRoot, 'node_modules/vite/dist/node/index.js')))
const allCodes = [50, 51, 52, 53, 54, 55, 56, 57, 49, 60, 63, 104, 106, 107, 108, 109, 110, 118]
let scenario = { codes: allCodes, empty: false, error: false, delayMs: 0 }
const requests = []
const option = { code: 1, description: 'CATALOGO SINTETICO' }
const catalog = Object.fromEntries(['tiposCliente', 'vendedores', 'ciudades', 'rutas', 'sectores', 'monedas', 'tiposIngreso', 'cuentasBanco', 'condiciones', 'tiposNcf'].map(key => [key, [option]]))
const directory = {
  generatedAt: '2026-10-30T15:00:00Z', groupBy: 'none', activeCount: 1, creditLimit: 500,
  lines: [{ customerId: 9001, name: 'CLIENTE SINTETICO QA', rnc: '', address: 'Direccion sintetica', phone: '000', cellphone: '', email: 'qa@example.invalid',
    customerType: 'TIPO QA', city: 'CIUDAD QA', route: 'RUTA QA', sector: '', condition: 'CONTADO', sellerName: 'VENDEDOR QA', creditLimit: 500,
    joinedDate: '2026-01-01T00:00:00', priceLevel: 1, ncfTypeId: 31, chargesItbis: true, uncollectible: false, cancelled: false, lastInvoiceDate: null, group: '' }],
}
const agreements = {
  generatedAt: '2026-10-30T15:00:00Z', from: '2026-10-01', to: '2026-10-30', activeCount: 1, amount: 100,
  lines: [{ number: 9001, customerId: 9001, customerName: 'CLIENTE SINTETICO QA', date: '2026-10-15T00:00:00', note: 'PROMESA SINTETICA', shift: 'Mañana', amount: 100, cancelled: false, rawSituation: null }],
}
const generatedAt = '2026-10-30T15:00:00Z'
const common = { generatedAt, from: '2026-10-01', to: '2026-10-30', activeCount: 1, total: 100 }
const aging = { upTo30: 100, days31To45: 0, days46To60: 0, days61To90: 0, days91To120: 0, over120: 0 }
const customer = { code: 9001, name: 'CLIENTE SINTETICO QA', rnc: '', rawStatus: 0 }
const document = { document: 'QA0001', date: '2026-10-15T00:00:00', dueDate: null, reference: 'SINTETICO', ncf: '', recordType: 2,
  recordTypeDescription: 'Venta', days: 15, total: 100, balance: 100, futureCheck: 0, overdue: false }
const commonLine = { ...document, customerId: 9001, customerName: customer.name, currencyAbbreviation: 'RD$', cancelled: false,
  exempt: 0, taxed: 84.75, itbis: 15.25, sellerName: 'VENDEDOR QA', sellerId: 9001, paymentMethod: 'Efectivo',
  subtotal: 100, discount: 0, isrRetention: 0, itbisRetention: 0, net: 100, returnedCheck: false,
  invoiceNumber: 'QA0001', rnc: '', modifiedNcf: '', concept: 'CONCEPTO SINTETICO', isReturn: false,
  name: customer.name, typeDescription: 'GENERAL', checkNumber: 'QA001', bankName: 'BANCO QA', accountNumber: 'QA001',
  checkAmount: 100, charge: 0, applied: 0, applications: [], number: 9001, count: 1, cash: 100, check: 0,
  depositDate: '2026-11-15T00:00:00', cashedBy: '', running: 100, debit: 100, credit: 0, pending: 100 }
const balance = { generatedAt, asOf: '2026-10-30', currencyAbbreviation: 'RD$', documentCount: 1, balance: 100, overdue: 0, notOverdue: 100, aging,
  customers: [{ customerId: 9001, name: customer.name, phone: '000', cellphone: '', address: 'Direccion sintetica', rnc: '', sellerName: 'VENDEDOR QA',
    routeName: 'RUTA QA', lastPaymentNumber: '', lastPaymentDate: null, lastPaymentAmount: 0, documents: [document], balance: 100, overdue: 0, notOverdue: 100, aging }] }
const fixtures = {
  'customer-directory': directory, 'payment-agreements': agreements, balance,
  statement: { generatedAt, asOf: '2026-10-30', customer, balance: 100, futureCheck: 0, lines: [commonLine] },
  movements: { ...common, customer, openingBalance: 0, totalDebits: 100, totalCredits: 0, totalPending: 100, closingBalance: 100, lines: [commonLine] },
  'invoice-records': { ...common, exempt: 0, taxed: 84.75, itbis: 15.25, lines: [commonLine] },
  collections: { ...common, subtotal: 100, discount: 0, isrRetention: 0, itbisRetention: 0, net: 100, cash: 100, check: 0, card: 0, transfer: 0, lines: [commonLine] },
  notes: { ...common, noteType: 'credit', taxed: 84.75, exempt: 0, itbis: 15.25, lines: [commonLine] },
  'other-income': { ...common, cash: 100, check: 0, card: 0, transfer: 0, types: [{ typeDescription: 'GENERAL', activeCount: 1, total: 100 }], lines: [commonLine] },
  'returned-checks': { ...common, from: null, checkAmount: 100, charge: 0, balance: 100, lines: [commonLine] },
  advances: { ...common, applied: 0, balance: 100, lines: [commonLine] },
  deposits: { ...common, cash: 100, check: 0, lines: [commonLine] },
  'future-checks': { ...common, dateField: 'registered', pending: 100, cashed: 0, lines: [commonLine] },
}
const reports = [
  ['customer-directory', 'Clientes'], ['payment-agreements', 'Acuerdo de pagos'], ['balance', 'Balance a una fecha'],
  ['statement', 'Estado de cuenta'], ['movements', 'Movimientos por cliente'], ['invoice-records', 'Registros de facturas'],
  ['collections', 'Cobros de facturas'], ['notes', 'Notas de débito / crédito'], ['other-income', 'Otros ingresos'],
  ['returned-checks', 'Cheques devueltos'], ['advances', 'Cobros por adelantado'], ['deposits', 'Depósitos por cobros'], ['future-checks', 'Cheques futuros'],
]
const session = () => ({ employeeCode: 9001, username: 'qa-synthetic', displayName: 'QA SIN SQL', mustChangePassword: false,
  expiresAt: new Date(Date.now() + 3600000).toISOString(), permissions: scenario.codes.map(code => ({ code, description: 'QA', consult: true, create: false, modify: false, cancel: false, print: false })) })
const server = await createServer({ root: webRoot, server: { host: '127.0.0.1', port: 5208, strictPort: true }, plugins: [{
  name: 'cxc-design-synthetic-api', configureServer(vite) {
    vite.middlewares.use((request, response, next) => {
      const url = new URL(request.url, origin)
      if (!url.pathname.startsWith('/api/') && !url.pathname.startsWith('/employees') && !url.pathname.startsWith('/health')) return next()
      requests.push({ method: request.method, path: url.pathname, query: Object.fromEntries(url.searchParams) })
      response.setHeader('Content-Type', 'application/json')
      const send = (status, data) => { response.statusCode = status; response.end(JSON.stringify(data)) }
      if (request.method !== 'GET') return send(405, { title: 'QA.ReadOnly', status: 405 })
      if (url.pathname === '/api/users/session') return send(200, session())
      if (url.pathname === '/api/users/csrf') return send(200, { token: 'synthetic-only' })
      if (url.pathname === '/api/cxc/reports/catalogs') return send(200, catalog)
      if (url.pathname === '/api/cxc/reports/customers') return send(200, [{ code: 9001, name: 'CLIENTE SINTETICO QA', rnc: '', rawStatus: 0 }])
      const fixture = fixtures[url.pathname.split('/').at(-1)]
      if (fixture) {
        if (scenario.error) return send(503, { title: 'QA.ReadUnavailable', detail: 'Lectura sintetica no disponible', status: 503 })
        const data = scenario.empty ? { ...fixture, lines: [], activeCount: 0, creditLimit: 0, amount: 0 } : fixture
        if (scenario.delayMs) return setTimeout(() => send(200, data), scenario.delayMs)
        return send(200, data)
      }
      return send(501, { title: 'QA.Unhandled', status: 501 })
    })
  },
}] })
await server.listen()
const profile = await mkdtemp(path.join(tmpdir(), 'duke-cxc-design-ui-'))
const browser = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--disable-gpu', '--no-first-run', '--no-default-browser-check', '--remote-debugging-port=0', `--user-data-dir=${profile}`, 'about:blank'], { windowsHide: true, stdio: 'ignore' })
let socket; let nextId = 0
const pending = new Map()
const evidence = { checkedUtc: new Date().toISOString(), syntheticOnly: true, sql: false, browser: 'Microsoft Edge headless, private profile, CDP via Node', checks: [] }
async function waitFor(check, label) {
  for (let attempt = 0; attempt < 100; attempt++) { const value = await check(); if (value) return value; await delay(100) }
  throw new Error(`Timed out: ${label}`)
}
function call(method, params = {}) {
  return new Promise((resolve, reject) => { const id = ++nextId; pending.set(id, { resolve, reject }); socket.send(JSON.stringify({ id, method, params })) })
}
async function evaluate(expression) {
  const response = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true })
  if (response.exceptionDetails) throw new Error(JSON.stringify(response.exceptionDetails))
  return response.result.value
}
const check = (value, message) => { if (!value) throw new Error(message) }
async function navigate(kind) {
  requests.length = 0
  await call('Page.navigate', { url: `${origin}/cuentas-x-cobrar/reportes?reporte=${kind}` })
  await waitFor(() => evaluate(`Boolean(document.querySelector('.cxc-report-page') || document.body?.innerText.includes('Acceso denegado'))`), kind)
  await waitFor(() => evaluate(`Boolean(document.body) && !document.body.innerText.includes('Cargando')`), 'settled')
}
async function generate() {
  await evaluate(`document.querySelector('.cxc-report-page form').requestSubmit()`)
  await waitFor(() => evaluate(`Boolean(document.querySelector('.cxc-print-document') || document.querySelector('[role=alert]'))`), 'report or error')
}
async function measure(label) {
  const result = await evaluate(`({ width: innerWidth, height: innerHeight, scrollWidth: document.documentElement.scrollWidth,
    bodyOverflow: document.documentElement.scrollWidth > innerWidth,
    text: document.querySelector('.cxc-report-page')?.innerText ?? document.body.innerText,
    alerts: [...document.querySelectorAll('[role=alert]')].map(x => x.textContent),
    buttons: [...document.querySelectorAll('.cxc-report-page button')].map(x => ({ label: x.textContent.trim(), height: x.getBoundingClientRect().height })),
    fields: [...document.querySelectorAll('.cxc-report-page input')].map(x => ({ type: x.type, value: x.value, width: x.getBoundingClientRect().width })) })`)
  evidence.checks.push({ label, ...result }); check(!result.bodyOverflow, `Page overflow: ${label}`); return result
}
async function screenshot(name) {
  const result = await call('Page.captureScreenshot', { format: 'png', captureBeyondViewport: false })
  await writeFile(path.join(output, name), Buffer.from(result.data, 'base64'))
}
async function setField(label, value) {
  await evaluate(`(() => { const field = [...document.querySelectorAll('label')].find(x => x.textContent.includes(${JSON.stringify(label)}));
    const input = field?.querySelector('input'); if (!input) throw new Error('Field missing: ${label}');
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, ${JSON.stringify(value)});
    input.dispatchEvent(new Event('input', { bubbles: true })); })()`)
}
async function key(keyValue, code = keyValue) {
  await call('Input.dispatchKeyEvent', { type: 'keyDown', key: keyValue, code, text: keyValue === 'Enter' ? '\r' : undefined,
    unmodifiedText: keyValue === 'Enter' ? '\r' : undefined, windowsVirtualKeyCode: keyValue === 'Enter' ? 13 : keyValue === 'Tab' ? 9 : keyValue === 'Escape' ? 27 : undefined })
  await call('Input.dispatchKeyEvent', { type: 'keyUp', key: keyValue, code, windowsVirtualKeyCode: keyValue === 'Enter' ? 13 : keyValue === 'Tab' ? 9 : keyValue === 'Escape' ? 27 : undefined })
}
async function selectReport(kind, keyboard = false) {
  const title = reports.find(item => item[0] === kind)[1]
  const rail = await evaluate(`(() => { const nav = document.querySelector('nav[aria-label="Reportes disponibles"]'); return Boolean(nav && getComputedStyle(nav).display !== 'none' && nav.getBoundingClientRect().width > 0); })()`)
  if (rail) {
    await evaluate(`(() => { const button = [...document.querySelectorAll('nav[aria-label="Reportes disponibles"] button')].find(item => item.textContent.includes(${JSON.stringify(title)})); if (!button) throw new Error('Report missing'); ${keyboard ? 'button.focus()' : 'button.click()'}; })()`)
    if (keyboard) await key('Enter')
  } else {
    await evaluate(`(() => { const button = document.querySelector('button[aria-label^="Reporte"]'); if (!button) throw new Error('Compact selector missing'); ${keyboard ? 'button.focus()' : 'button.click()'}; })()`)
    if (keyboard) await key('Enter')
    await waitFor(() => evaluate(`Boolean(document.querySelector('dialog[open]'))`), 'report picker')
    await evaluate(`(() => { const option = [...document.querySelectorAll('dialog[open] [role=option]')].find(item => item.textContent.includes(${JSON.stringify(title)})); if (!option) throw new Error('Report option missing'); ${keyboard ? 'option.focus()' : 'option.click()'}; })()`)
    if (keyboard) await key('Enter')
  }
  await waitFor(() => evaluate(`new URL(location.href).searchParams.get('reporte') === ${JSON.stringify(kind)}`), `selection ${kind}`)
  await waitFor(() => evaluate(`document.querySelector('#cxc-filters-title')?.textContent.includes(${JSON.stringify(title)})`), `form ${kind}`)
}
try {
  const port = await waitFor(async () => { try { return Number((await readFile(path.join(profile, 'DevToolsActivePort'), 'utf8')).split(/\r?\n/)[0]) } catch { return null } }, 'owned Edge port')
  const pages = await waitFor(async () => { try { return await (await fetch(`http://127.0.0.1:${port}/json/list`)).json() } catch { return null } }, 'owned Edge')
  socket = new WebSocket(pages.find(page => page.type === 'page').webSocketDebuggerUrl)
  await new Promise((resolve, reject) => { socket.addEventListener('open', resolve, { once: true }); socket.addEventListener('error', reject, { once: true }) })
  socket.addEventListener('message', event => { const message = JSON.parse(event.data); const task = pending.get(message.id); if (!task) return; pending.delete(message.id); if (message.error) task.reject(new Error(JSON.stringify(message.error))); else task.resolve(message.result) })
  await call('Page.enable'); await call('Runtime.enable')
  if (!process.argv.includes('--interactions-only')) {
  for (const [width, height] of [[390, 844], [768, 1024], [1440, 900]]) {
    await call('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: width === 390 })
    for (const kind of ['balance', 'customer-directory', 'notes']) {
      await navigate(kind); const filters = await measure(`filters-${kind}-${width}x${height}`)
      check(filters.text.includes('Tu reporte aparecerá aquí'), 'Initial state missing')
      await screenshot(`cxc-design-${kind}-filters-${width}x${height}.png`)
      await generate(); const result = await measure(`result-${kind}-${width}x${height}`)
      check(result.alerts.length === 0, `Fixture contract failure: ${kind}`)
      await evaluate(`document.querySelector('.cxc-print-document').scrollIntoView()`)
      await screenshot(`cxc-design-${kind}-result-${width}x${height}.png`)
    }
    await navigate('balance')
    for (const [kind] of reports) { await selectReport(kind); await measure(`select-${kind}-${width}x${height}`) }
  }
  }
  await call('Emulation.setDeviceMetricsOverride', { width: 1440, height: 600, deviceScaleFactor: 1, mobile: false })
  await navigate('balance'); await selectReport('future-checks', true)
  const shortRail = await evaluate(`(() => { const rail = document.querySelector('.cxc-report-index'); const button = [...rail.querySelectorAll('button')].at(-1); const box = button.getBoundingClientRect(); const parent = rail.getBoundingClientRect(); return { scrollTop: rail.scrollTop, clientHeight: rail.clientHeight, scrollHeight: rail.scrollHeight, lastVisible: box.top >= parent.top && box.bottom <= Math.min(parent.bottom, innerHeight) }; })()`)
  check(shortRail.lastVisible, 'Last report inaccessible in a short desktop window')
  evidence.shortRail = shortRail; await measure('short-desktop-scrollable-rail')
  await screenshot('cxc-design-rail-1440x600.png')
  await call('Emulation.setDeviceMetricsOverride', { width: 1440, height: 900, deviceScaleFactor: 1, mobile: false })
  await navigate('balance')
  check(await evaluate(`document.querySelectorAll('.cxc-index-group').length === 3 && document.querySelectorAll('.cxc-index-item').length === 13`), 'Grouped report index incomplete')
  await selectReport('collections', true); await measure('keyboard-desktop-enter')
  await key('Tab'); const keyboardFocus = await evaluate(`({ tag: document.activeElement?.tagName, outline: getComputedStyle(document.activeElement).outlineStyle, shadow: getComputedStyle(document.activeElement).boxShadow })`)
  evidence.keyboardFocus = keyboardFocus
  check(keyboardFocus.tag !== 'BODY', 'Keyboard focus lost')
  await selectReport('customer-directory')
  await setField('Nombre', 'CONSERVAR DIRECTORIO')
  await selectReport('payment-agreements'); await setField('Nombre', 'CONSERVAR ACUERDOS')
  await selectReport('customer-directory')
  check((await measure('filters-retained-by-report')).fields.some(field => field.value === 'CONSERVAR DIRECTORIO'), 'Switching report lost filters')
  await evaluate(`[...document.querySelectorAll('button')].find(button => button.textContent.trim() === 'Restablecer').click()`)
  check(!(await measure('reset-current-report')).fields.some(field => field.value === 'CONSERVAR DIRECTORIO'), 'Reset did not clear current filters')
  await selectReport('payment-agreements')
  check((await measure('reset-preserves-other-report')).fields.some(field => field.value === 'CONSERVAR ACUERDOS'), 'Reset cleared another report')
  await selectReport('customer-directory'); await generate(); await setField('Nombre', 'FILTRO NUEVO')
  check((await measure('snapshot-changed-filters')).text.includes('Cambiaste los filtros'), 'Changed-filter notice missing')
  check(await evaluate(`document.querySelector('.cxc-print-document').innerText.includes('CLIENTE SINTETICO QA')`), 'Changed filters replaced generated document')
  await selectReport('notes')
  check(!(await measure('different-report-hides-result')).text.includes('CLIENTE SINTETICO QA'), 'Result from another report leaked')
  scenario.delayMs = 600; await navigate('balance')
  await evaluate(`document.querySelector('button[type=submit]').click()`)
  await waitFor(() => evaluate(`document.querySelector('form').getAttribute('aria-busy') === 'true'`), 'loading state')
  await measure('loading-state'); await selectReport('notes'); await delay(700)
  check(!(await measure('switch-during-request')).text.includes('CLIENTE SINTETICO QA'), 'Cancelled report appeared under new selection')
  await navigate('balance')
  await evaluate(`document.querySelector('button[type=submit]').click()`)
  await waitFor(() => evaluate(`document.querySelector('.cxc-filter-panel').getAttribute('aria-busy') === 'true'`), 'history loading state')
  await evaluate(`(() => { const state = { ...history.state, idx: (history.state?.idx ?? 0) + 1 }; history.pushState(state, '', '?reporte=notes'); dispatchEvent(new PopStateEvent('popstate', { state })); })()`)
  await waitFor(() => evaluate(`document.querySelector('#cxc-filters-title')?.textContent.includes('Notas')`), 'history notes')
  await evaluate(`history.back()`)
  await waitFor(() => evaluate(`document.querySelector('#cxc-filters-title')?.textContent.includes('Balance')`), 'history back balance')
  check(await evaluate(`!document.querySelector('button[type=submit]').disabled`), 'Back retained cancelled loading state')
  await measure('history-back-clears-loading')
  await evaluate(`document.querySelector('button[type=submit]').click()`)
  await waitFor(() => evaluate(`document.querySelector('.cxc-filter-panel').getAttribute('aria-busy') === 'true'`), 'history second loading state')
  await evaluate(`history.forward()`)
  await waitFor(() => evaluate(`document.querySelector('#cxc-filters-title')?.textContent.includes('Notas')`), 'history forward notes')
  await delay(700)
  check(!await evaluate(`Boolean(document.querySelector('.cxc-print-document'))`), 'Forward displayed cancelled balance')
  await measure('history-forward-cancels-result')
  scenario.delayMs = 400; await navigate('payment-agreements')
  await evaluate(`document.querySelector('button[type=submit]').click()`)
  await waitFor(() => evaluate(`document.querySelector('button[type=submit]').disabled`), 'disabled submit')
  await evaluate(`document.querySelector('button[type=submit]').click()`)
  await waitFor(() => evaluate(`Boolean(document.querySelector('.cxc-print-document'))`), 'delayed report')
  check(requests.filter(item => item.path.endsWith('/payment-agreements')).length === 1, 'Duplicate submit')
  await measure('duplicate-submit-blocked'); scenario.delayMs = 0
  scenario.empty = true; await navigate('payment-agreements'); await generate()
  check((await measure('empty-agreements')).text.includes('No hay'), 'Empty state missing')
  scenario.empty = false; scenario.error = true; await navigate('customer-directory'); await setField('Nombre', 'CONSERVAR ERROR')
  await generate(); const failed = await measure('error-directory')
  check(failed.alerts.length > 0 && failed.fields.some(field => field.value === 'CONSERVAR ERROR'), 'Read error lost filters')
  await evaluate(`(() => { const state = { ...history.state, idx: (history.state?.idx ?? 0) + 1 }; history.pushState(state, '', '?reporte=notes'); dispatchEvent(new PopStateEvent('popstate', { state })); })()`)
  await waitFor(() => evaluate(`document.querySelector('#cxc-filters-title')?.textContent.includes('Notas')`), 'history notes after directory error')
  check((await measure('error-scoped-to-report')).alerts.length === 0, 'Error from another report leaked')
  scenario.error = false; await navigate('customer-directory'); await setField('Código desde', '20'); await setField('Código hasta', '10')
  await generate(); const invalid = await measure('invalid-directory')
  check(invalid.alerts.some(alert => alert.includes('código inicial')), 'Invalid range missing')
  check(!requests.some(item => item.path.endsWith('/customer-directory')), 'Invalid filter reached API')
  await navigate('balance'); await generate()
  await evaluate(`(() => { const label = [...document.querySelectorAll('label')].find(label => label.textContent.trim() === 'Resumido por cliente'); if (!label) throw new Error('Format choice missing'); label.click(); })()`)
  check((await measure('snapshot-balance-format')).text.includes('Cambiaste los filtros'), 'Format change notice missing')
  await call('Browser.setDownloadBehavior', { behavior: 'deny' })
  await evaluate(`(() => { const original = URL.createObjectURL.bind(URL); URL.createObjectURL = blob => { blob.text().then(text => { window.__qaCsv = text }); return original(blob) }; [...document.querySelectorAll('.cxc-export-actions button')].find(button => button.textContent.includes('CSV')).click(); })()`)
  await waitFor(() => evaluate(`Boolean(window.__qaCsv)`), 'CSV export')
  const csv = await evaluate(`window.__qaCsv`)
  check(csv.includes('Código,Cliente,Vendedor,Fecha,Documento') && csv.includes('QA0001'), 'CSV used edited format instead of generated snapshot')
  evidence.csvSnapshot = { header: csv.split('\r\n')[0], rowCount: csv.split('\r\n').length - 1 }
  await call('Emulation.setEmulatedMedia', { media: 'print' })
  const print = await evaluate(`({ documentVisible: document.querySelector('.cxc-print-document').getBoundingClientRect().height > 0,
    indexVisible: document.querySelector('.cxc-report-index').getBoundingClientRect().height > 0,
    filtersVisible: document.querySelector('.cxc-filter-panel').getBoundingClientRect().height > 0,
    toolbarVisible: document.querySelector('.cxc-result-toolbar').getBoundingClientRect().height > 0,
    pageRules: [...document.querySelectorAll('style')].map(style => style.textContent).filter(text => text.includes('@page')) })`)
  check(print.documentVisible && !print.indexVisible && !print.filtersVisible && !print.toolbarVisible, 'Print includes workspace controls')
  check(print.pageRules.some(rule => rule.includes('letter landscape')), 'Print used edited format instead of generated snapshot')
  evidence.print = print; await screenshot('cxc-design-print-media-1440x900.png')
  await call('Emulation.setEmulatedMedia', { media: '' }); await measure('print-document-only')
  await call('Emulation.setDeviceMetricsOverride', { width: 390, height: 844, deviceScaleFactor: 1, mobile: true })
  await navigate('balance'); await selectReport('notes', true); await measure('keyboard-mobile-selector')
  await evaluate(`document.querySelector('button[aria-label^="Reporte"]').click()`)
  await waitFor(() => evaluate(`Boolean(document.querySelector('dialog[open]'))`), 'mobile report dialog')
  await screenshot('cxc-design-report-selector-390x844.png')
  await evaluate(`(() => { const input = document.querySelector('dialog[open] input'); Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, 'cheques'); input.dispatchEvent(new Event('input', { bubbles: true })); })()`)
  await waitFor(() => evaluate(`document.querySelectorAll('dialog[open] [role=option]').length === 2`), 'report search filters options')
  check(await evaluate(`document.querySelector('dialog[open]').innerText.includes('Cheques futuros') && document.querySelector('dialog[open]').innerText.includes('Cheques devueltos')`), 'Report search lost matching options')
  await screenshot('cxc-design-report-search-390x844.png'); await key('Escape')
  await waitFor(() => evaluate(`!document.querySelector('dialog[open]')`), 'Escape closes picker')
  await measure('mobile-picker-escape')
  await selectReport('balance')
  await evaluate(`(() => { const summary = [...document.querySelectorAll('summary')].find(summary => summary.textContent.includes('Clasificación del cliente')); if (!summary) throw new Error('Classification missing'); summary.focus(); })()`)
  await key('Enter')
  check(await evaluate(`[...document.querySelectorAll('details')].some(details => details.open && details.textContent.includes('Clasificación del cliente'))`), 'Keyboard details did not open')
  await evaluate(`document.querySelector('button[aria-label="Tipo de cliente"]').click()`)
  await waitFor(() => evaluate(`Boolean(document.querySelector('dialog[open]'))`), 'classification picker')
  await evaluate(`[...document.querySelectorAll('dialog[open] [role=option]')].find(option => option.textContent.includes('CATALOGO SINTETICO')).click()`)
  await waitFor(() => evaluate(`!document.querySelector('dialog[open]')`), 'classification selection')
  check(await evaluate(`[...document.querySelectorAll('summary')].find(summary => summary.textContent.includes('Clasificación del cliente')).textContent.includes('1')`), 'Classification active count missing')
  await measure('keyboard-classification-count')
  await selectReport('movements')
  await evaluate(`document.querySelector('button[aria-label="Cliente"]').click()`)
  await waitFor(() => evaluate(`Boolean(document.querySelector('dialog[open]'))`), 'customer picker')
  await evaluate(`(() => { const input = document.querySelector('dialog[open] input'); Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, '9001'); input.dispatchEvent(new Event('input', { bubbles: true })); })()`)
  await waitFor(() => evaluate(`Boolean([...document.querySelectorAll('dialog[open] [role=option]')].find(option => option.textContent.includes('CLIENTE SINTETICO QA')))`), 'remote customer result')
  await evaluate(`[...document.querySelectorAll('dialog[open] [role=option]')].find(option => option.textContent.includes('CLIENTE SINTETICO QA')).click()`)
  await waitFor(() => evaluate(`!document.querySelector('dialog[open]')`), 'customer selected')
  await generate(); const movement = await measure('movement-generation')
  check(movement.alerts.length === 0 && movement.text.includes('CLIENTE SINTETICO QA'), 'Movement contract or customer failed')
  await evaluate(`document.querySelector('.cxc-print-document').scrollIntoView()`)
  await screenshot('cxc-design-movements-result-390x844.png')
  scenario.codes = [50]; await navigate('customer-directory'); await generate()
  check(!(await measure('permission-50-only')).text.includes('Acuerdo de pagos'), 'Agreement visible without permission')
  scenario.codes = [118]; await evaluate(`window.dispatchEvent(new Event('focus'))`)
  await waitFor(() => evaluate(`!document.querySelector('.cxc-print-document') && document.querySelector('#cxc-filters-title')?.textContent.includes('Acuerdo')`), 'permission revocation')
  check(!(await measure('revoked-permission-hides-result')).text.includes('Directorio de clientes'), 'Revoked report remains visible')
  evidence.requests = requests.slice()
  evidence.status = 'completed'
} catch (error) {
  evidence.status = 'failed'; evidence.error = error.message; process.exitCode = 1
  try { evidence.failureState = await evaluate(`({ url: location.href, activeElement: document.activeElement?.outerHTML, title: document.querySelector('#cxc-filters-title')?.textContent, dialog: document.querySelector('dialog[open]')?.outerHTML })`) } catch { /* Preserve the original failure if the browser is unavailable. */ }
} finally {
  await writeFile(path.join(output, 'cxc-design-ui.json'), JSON.stringify(evidence, null, 2) + '\n')
  if (socket?.readyState === WebSocket.OPEN) { socket.send(JSON.stringify({ id: ++nextId, method: 'Browser.close' })); await delay(300) }
  socket?.close(); browser.kill(); await server.close()
  console.log(JSON.stringify({ status: evidence.status, checks: evidence.checks.length, error: evidence.error }))
}
