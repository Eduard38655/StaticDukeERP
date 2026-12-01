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
const origin = 'http://127.0.0.1:5207'
const output = path.join(repository, 'specs/migration/evidence')
process.env.VITE_API_BASE_URL = origin
process.env.VITE_API_URL = origin
const { createServer } = await import(pathToFileURL(path.join(webRoot, 'node_modules/vite/dist/node/index.js')))
let scenario = { codes: [50, 55, 118], empty: false, error: false, delayMs: 0 }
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
const session = () => ({ employeeCode: 9001, username: 'qa-synthetic', displayName: 'QA SIN SQL', mustChangePassword: false,
  expiresAt: new Date(Date.now() + 3600000).toISOString(), permissions: scenario.codes.map(code => ({ code, description: 'QA', consult: true, create: false, modify: false, cancel: false, print: false })) })
const server = await createServer({ root: webRoot, server: { host: '127.0.0.1', port: 5207, strictPort: true }, plugins: [{
  name: 'cxc-phase4-synthetic-api', configureServer(vite) {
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
      const fixture = url.pathname.endsWith('/customer-directory') ? directory : url.pathname.endsWith('/payment-agreements') ? agreements : null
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
const profile = await mkdtemp(path.join(tmpdir(), 'duke-cxc-phase4-ui-'))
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
  await waitFor(() => evaluate(`Boolean(document.querySelector('.cxc-report-page') || document.body.innerText.includes('Acceso denegado'))`), kind)
  await waitFor(() => evaluate(`!document.body.innerText.includes('Cargando')`), 'settled')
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
try {
  const port = await waitFor(async () => { try { return Number((await readFile(path.join(profile, 'DevToolsActivePort'), 'utf8')).split(/\r?\n/)[0]) } catch { return null } }, 'owned Edge port')
  const pages = await waitFor(async () => { try { return await (await fetch(`http://127.0.0.1:${port}/json/list`)).json() } catch { return null } }, 'owned Edge')
  socket = new WebSocket(pages.find(page => page.type === 'page').webSocketDebuggerUrl)
  await new Promise((resolve, reject) => { socket.addEventListener('open', resolve, { once: true }); socket.addEventListener('error', reject, { once: true }) })
  socket.addEventListener('message', event => { const message = JSON.parse(event.data); const task = pending.get(message.id); if (!task) return; pending.delete(message.id); if (message.error) task.reject(new Error(JSON.stringify(message.error))); else task.resolve(message.result) })
  await call('Page.enable'); await call('Runtime.enable')
  for (const [width, height] of [[390, 844], [768, 1024], [1440, 900]]) {
    await call('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: width === 390 })
    for (const kind of ['customer-directory', 'payment-agreements']) {
      await navigate(kind); await measure(`filters-${kind}-${width}x${height}`)
      await screenshot(`cxc-phase4-${kind}-filters-${width}x${height}.png`)
      await generate(); await measure(`result-${kind}-${width}x${height}`)
      await evaluate(`document.querySelector('.cxc-print-document').scrollIntoView()`)
      await screenshot(`cxc-phase4-${kind}-result-${width}x${height}.png`)
      check(requests.filter(item => item.path.startsWith('/api/cxc/')).every(item => item.method === 'GET'), 'Unexpected CxC mutation')
    }
  }
  scenario.empty = true; await navigate('payment-agreements'); await generate()
  check((await measure('empty-agreements')).text.includes('No hay'), 'Empty state missing')
  scenario.empty = false; scenario.error = true; await navigate('customer-directory')
  await setField('Nombre', 'CONSERVAR')
  await generate(); const failed = await measure('error-directory')
  check(failed.alerts.length > 0, 'Read error missing')
  check(failed.fields.some(field => field.value === 'CONSERVAR'), 'Failed read lost filters')
  scenario.error = false; await navigate('customer-directory')
  await setField('Código desde', '20'); await setField('Código hasta', '10')
  await generate(); const invalid = await measure('invalid-directory')
  check(invalid.alerts.some(alert => alert.includes('código inicial')), 'Invalid range missing')
  check(!requests.some(item => item.path.endsWith('/customer-directory')), 'Invalid filter reached API')
  scenario.delayMs = 500; await navigate('payment-agreements')
  await evaluate(`document.querySelector('button[type=submit]').click()`)
  await waitFor(() => evaluate(`document.querySelector('button[type=submit]').disabled`), 'disabled submit')
  await evaluate(`document.querySelector('button[type=submit]').click()`)
  await waitFor(() => evaluate(`Boolean(document.querySelector('.cxc-print-document'))`), 'delayed report')
  check(requests.filter(item => item.path.endsWith('/payment-agreements')).length === 1, 'Duplicate submit')
  await measure('duplicate-submit-blocked'); scenario.delayMs = 0
  await call('Emulation.setDeviceMetricsOverride', { width: 390, height: 844, deviceScaleFactor: 1, mobile: true })
  await navigate('customer-directory')
  await evaluate(`document.querySelector('button[aria-label="Condición"]').click()`)
  await waitFor(() => evaluate(`Boolean(document.querySelector('dialog[open]'))`), 'mobile catalog sheet')
  check(await evaluate(`document.querySelector('dialog[open]').innerText.includes('CATALOGO SINTETICO')`), 'Catalog options missing')
  await screenshot('cxc-phase4-catalog-sheet-390x844.png')
  await measure('mobile-searchable-catalog')
  scenario.codes = [50]; await navigate('customer-directory')
  check(!(await measure('permission-50-only')).text.includes('Acuerdo de pagos'), 'Agreement visible without its permission')
  scenario.codes = [118]; await navigate('payment-agreements')
  check(!(await measure('permission-118-only')).text.includes('Directorio de clientes'), 'Directory visible without permission50')
  evidence.requests = requests.slice()
  evidence.status = 'completed'
} catch (error) {
  evidence.status = 'failed'; evidence.error = error.message; process.exitCode = 1
} finally {
  await writeFile(path.join(output, 'cxc-phase4-ui.json'), JSON.stringify(evidence, null, 2) + '\n')
  if (socket?.readyState === WebSocket.OPEN) { socket.send(JSON.stringify({ id: ++nextId, method: 'Browser.close' })); await delay(300) }
  socket?.close(); browser.kill(); await server.close()
  console.log(JSON.stringify({ status: evidence.status, checks: evidence.checks.length, error: evidence.error }))
}
