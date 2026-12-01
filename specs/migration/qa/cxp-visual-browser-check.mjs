// Isolated visual QA: current React source + synthetic HTTP fixtures only.
// No ASP.NET process, SQL client, real credentials, or upstream API is used.
import http from 'node:http';
import { spawn } from 'node:child_process';
import { mkdtemp, readFile, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { pathToFileURL } from 'node:url';
import { setTimeout as delay } from 'node:timers/promises';

const origin = 'http://127.0.0.1:5197';
const fixtureOrigin = 'http://127.0.0.1:5196';
const webRoot = path.resolve('src/Presentation/Web');
const output = path.resolve('specs/migration/evidence');
process.env.VITE_API_BASE_URL = origin;
process.env.VITE_API_URL = origin;
process.env.API_PROXY_TARGET = fixtureOrigin;
const requests = [];
const scenario = { empty: false, fail: false, delay: 0 };
const supplier = {
  codSup: 9001, nomSup: 'SUPLIDOR SINTÉTICO QA', dirSup: 'Dirección de prueba', telSup: '000-000-0000',
  codCiu: 1, codTip: 1, codCon: 1, rncSup: '', celSup: '', faxSup: '', emaSup: 'qa@example.invalid', repSup: '',
  noItbi: 0, balSup: 25000, codGas: 1, nulo: 0, fecIng: '2026-10-30', cueCon: '', cueGas: '',
  retIsr: null, retItbis: null, refSup: null, codTipRet: null, supTar: null, obsSup: null,
  desCiu: '', desTip: '', desCon: 'Contado', desGas: 'Servicios QA', desTipRet: '', desCueCon: '', desCueGas: '',
};
const invoices = Array.from({ length: 2 }, (_, index) => ({
  numreg: `REG-QA-${index + 1}`, fecreg: '2026-10-20T00:00:00', fecven: '2026-10-30T00:00:00',
  refreg: `REFERENCIA-QA-${index + 1}`, codsup: 9001, totreg: 25000, balreg: index ? 500 : 25000,
  ncfreg: 'QA00000001', codgas: 1, totitb: 0, totretisr: 0, totretitb: 0, codcon: 1, nulo: 0,
}));
const invoiceData = { codcon: 1, descon: 'Concepto de prueba', estadoConcepto: 0, codusu: 9001, nomemp: 'USUARIO QA', coditb: 0, codtip: 0, destip: '', estadoRetenciones: 0, tasa1: '', tasa2: '', codgas: 1, desgas: 'Servicios QA', desmon: 'Peso dominicano', abrmon: 'DOP', codalm: 1, nomsup: supplier.nomSup, dessuc: 'SUCURSAL QA', usucan: 0, usuarioCancelacionNombre: '' };
const notes = Array.from({ length: 23 }, (_, index) => ({ numreg: `ND-QA-${String(index + 1).padStart(2, '0')}`, fecreg: '2026-10-30T00:00:00', codsup: 9001, totreg: 1250.25, ncf: 'QA00000001', tipreg: 1, refreg: `REF-QA-${index + 1}`, totitb: 0, moneda: 1, nulo: index ? 0 : 7, conreg: 'Nota sintética de prueba', debcom: 0, totimp: 0, nomsup: supplier.nomSup }));
const advances = Array.from({ length: 23 }, (_, index) => ({ numpag: `PA-QA-${String(index + 1).padStart(2, '0')}`, fecpag: '2026-10-30T00:00:00', refpag: `REF-QA-${index + 1}`, codsup: 9001, totpag: 2500.25, totdep: 2500.25, balsup: 1250.25, moneda: 1, nulo: index ? 0 : 7, nomsuplidor: supplier.nomSup, totalAplicado: 1250, cantidadDocs: 1 }));
const page = (items, url) => {
  const search = (url.searchParams.get('search') || '').toLowerCase();
  const filtered = scenario.empty ? [] : items.filter(item => JSON.stringify(item).toLowerCase().includes(search));
  const current = Number(url.searchParams.get('page') || 1);
  const pageSize = Number(url.searchParams.get('pageSize') || 10);
  return { items: filtered.slice((current - 1) * pageSize, current * pageSize), page: current, pageSize, totalItems: filtered.length, totalPages: Math.ceil(filtered.length / pageSize) };
};
const session = { employeeCode: 9001, username: 'qa-synthetic', displayName: 'QA SIN SQL', mustChangePassword: false, expiresAt: new Date(Date.now() + 3600000).toISOString(), permissions: [68, 79, 71, 82, 39].map(code => ({ code, description: `PERMISO QA ${code}`, consult: true, create: true, modify: true, cancel: true, print: true })) };
const fixture = http.createServer(async (request, response) => {
  const url = new URL(request.url, fixtureOrigin);
  requests.push({ method: request.method, path: url.pathname, query: url.search });
  const json = (status, body) => { response.writeHead(status, { 'Content-Type': 'application/json' }); response.end(JSON.stringify(body)); };
  if (request.method !== 'GET') return json(405, { title: 'QA.ReadOnly', status: 405 });
  if (url.pathname === '/api/users/session') return json(200, session);
  if (url.pathname === '/api/users/csrf') return json(200, { token: 'synthetic-csrf' });
  if (url.pathname.startsWith('/api/cxp/')) {
    if (scenario.delay) await delay(scenario.delay);
    if (scenario.fail) return json(503, { status: 503, title: 'QA.ReadFailure', detail: 'Fallo de consulta sintético QA.' });
  }
  if (url.pathname === '/api/suplidores') return json(200, page([supplier], url));
  if (url.pathname === '/api/suplidores/9001') return json(200, supplier);
  if (url.pathname === '/api/cxp/cxpregistrosbysupli/9001') return json(200, scenario.empty ? [] : invoices);
  if (url.pathname === '/api/cxp/registros') return json(200, page(invoices.map(registro => ({ registro, datos: invoiceData, calculo: { suplidoresSaldo: 25500, vencer: 25500, vencido: 0, totalPagar: 25500 } })), url));
  if (url.pathname === '/api/cxp/notas-debito-credito') return json(200, page(notes, url));
  if (url.pathname === '/api/cxp/pagos-adelantados') return json(200, page(advances, url));
  if (url.pathname.startsWith('/api/cxp/notas-debito-credito/') && url.pathname.endsWith('/detalles')) return json(200, [{ numreg: 'ND-QA-01', numfac: 'REG-QA-1', monreg: 1250.25, monitb: 0, monimp: 0, monbalreg: 25000 }]);
  if (url.pathname.startsWith('/api/cxp/pagos-adelantados/') && url.pathname.endsWith('/detalles')) return json(200, [{ numpag: 'PA-QA-01', numreg: 'REG-QA-1', numpagade: 'PA-QA-01', monpag: 1250, mondes: 0, moncar: 0, balreg: 23750, monretitb: 0, monretisr: 0 }]);
  if (url.pathname.startsWith('/api/cxp/compras-by-registro/')) return json(200, { compra: { numfac: 'COMP-QA-1', fecfac: '2026-10-20T00:00:00', reffac: 'REF-QA', totfac: 25000, totdes: 0, codsup: 9001, totitb: 0, totfle: 0, ncffac: 'QA00000001', subtot: 25000, refreg: 'REG-QA-1' }, detalles: [{ numfac: 'COMP-QA-1', codpro: 9001, cancom: 1, precom: 25000, mondes: 0, coduni: 1, monitb: 0, moncos: 25000, monimp: 25000, numord: 1, pordes: 0, despro: 'ARTÍCULO SINTÉTICO QA', desuni: 'Unidad' }] });
  return json(501, { title: 'QA.UnmockedRoute', status: 501, detail: `No fixture for ${url.pathname}` });
});

let vite, browser, socket;
const evidence = { checkedUtc: new Date().toISOString(), syntheticOnly: true, sql: false, browser: 'Microsoft Edge headless; CDP via Node WebSocket', checks: [], requests, errors: [] };
const pending = new Map();
let nextId = 0;
async function waitFor(check, name) { for (let attempt = 0; attempt < 120; attempt++) { const value = await check(); if (value) return value; await delay(100); } throw new Error(`Timed out: ${name}`); }
function call(method, params = {}) { return new Promise((resolve, reject) => { const id = ++nextId; pending.set(id, { resolve, reject }); socket.send(JSON.stringify({ id, method, params })); }); }
async function evaluate(expression) { const result = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true }); if (result.exceptionDetails) throw new Error(JSON.stringify(result.exceptionDetails)); return result.result.value; }
const assert = (condition, message) => { if (!condition) throw new Error(message); };
async function clickText(text, selector = 'button') { const result = await evaluate(`(() => { const item = [...document.querySelectorAll(${JSON.stringify(selector)})].find(x => x.textContent.trim() === ${JSON.stringify(text)}); if (!item) return false; item.click(); return true; })()`); assert(result, `Cannot click ${text}`); await delay(100); }
async function fill(selector, value) { await evaluate(`(() => { const item = document.querySelector(${JSON.stringify(selector)}); if (!item) throw new Error('Missing input'); Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(item,${JSON.stringify(value)}); item.dispatchEvent(new Event('input',{bubbles:true})); item.dispatchEvent(new Event('change',{bubbles:true})); })()`); await delay(180); }
async function measure(label, screenshot = true) {
  const result = await evaluate(`(() => ({ width: innerWidth, height: innerHeight, scrollWidth: document.documentElement.scrollWidth, overflow: document.documentElement.scrollWidth > innerWidth, headings: [...document.querySelectorAll('main h1, main h2, main h3')].map(x=>x.textContent), activeNav: document.querySelector('nav[aria-label="Opciones de cuentas por pagar"] [aria-current=page]')?.textContent, alerts: [...document.querySelectorAll('[role=alert]')].map(x=>x.textContent), openDialogs: document.querySelectorAll('dialog[open]').length, total: document.querySelector('#pago-total')?.value, selectedSupplier: document.querySelector('#suplidor-nombre')?.value, application: document.querySelector('input[aria-label="Monto a aplicar a factura REG-QA-1"]')?.value, fullBalance: document.querySelector('input[aria-label="Pagar balance completo de factura REG-QA-1"]')?.checked, text: document.querySelector('main')?.innerText || document.body.innerText }))()`);
  evidence.checks.push({ label, ...result });
  assert(!result.overflow, `Document overflow: ${label} (${result.scrollWidth}/${result.width})`);
  if (screenshot) { const shot = await call('Page.captureScreenshot', { format: 'png', captureBeyondViewport: false }); await writeFile(path.join(output, `qa-cxp-${label}.png`), Buffer.from(shot.data, 'base64')); }
  return result;
}
async function closeDialog() { await call('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 }); await call('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 }); await delay(150); }
async function selectSupplier(width, height) {
  const sheet = width < 1280;
  await evaluate(`document.querySelector(${JSON.stringify(sheet ? 'button[aria-label="Suplidor"]' : '.ss-main[aria-label="Suplidor"]')}).click()`);
  await waitFor(() => evaluate(`Boolean(document.querySelector(${JSON.stringify(sheet ? 'dialog[open] input[type=search]' : '.ss-content.ss-open-below input[type=search], .ss-content.ss-open-above input[type=search]')}))`), 'supplier search control');
  await fill(sheet ? 'dialog[open] input[type=search]' : '.ss-content.ss-open-below input[type=search], .ss-content.ss-open-above input[type=search]', 'QA');
  await waitFor(() => evaluate(`Boolean([...document.querySelectorAll(${JSON.stringify(sheet ? 'dialog[open] [role=option]' : '.ss-option')})].find(x=>x.textContent.includes('SUPLIDOR SINTÉTICO QA')))`), 'supplier search result');
  await measure(`suplidor-selector-${width}x${height}`);
  await evaluate(`(() => { [...document.querySelectorAll(${JSON.stringify(sheet ? 'dialog[open] [role=option]' : '.ss-option')})].find(x=>x.textContent.includes('SUPLIDOR SINTÉTICO QA')).click(); })()`);
  await waitFor(() => evaluate(`document.querySelector('#suplidor-nombre')?.value === 'SUPLIDOR SINTÉTICO QA' && Boolean(document.querySelector('input[aria-label="Monto a aplicar a factura REG-QA-1"]'))`), 'supplier and invoices loaded');
}

try {
  await new Promise((resolve, reject) => { fixture.once('error', reject); fixture.listen(5196, '127.0.0.1', resolve); });
  const { createServer } = await import(pathToFileURL(path.join(webRoot, 'node_modules/vite/dist/node/index.js')));
  vite = await createServer({ root: webRoot, configFile: path.join(webRoot, 'vite.config.ts'), mode: 'qa', server: { host: '127.0.0.1', port: 5197, strictPort: true, headers: { 'Content-Security-Policy': `connect-src 'self' ${origin} ws://127.0.0.1:5197; form-action 'self'; object-src 'none'` }, proxy: Object.fromEntries(['/api', '/employees', '/health'].map(prefix => [prefix, { target: fixtureOrigin, changeOrigin: false }])) } });
  await vite.listen();
  const profile = await mkdtemp(path.join(tmpdir(), 'duke-cxp-qa-'));
  browser = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--disable-gpu', '--no-first-run', '--no-default-browser-check', '--remote-debugging-port=0', `--user-data-dir=${profile}`, 'about:blank'], { windowsHide: true, stdio: 'ignore' });
  const port = await waitFor(async () => { try { return Number((await readFile(path.join(profile, 'DevToolsActivePort'), 'utf8')).split(/\r?\n/)[0]); } catch { return null; } }, 'owned browser port');
  const pages = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
  socket = new WebSocket(pages.find(item => item.type === 'page').webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { socket.addEventListener('open', resolve, { once: true }); socket.addEventListener('error', reject, { once: true }); });
  socket.addEventListener('message', event => { const data = JSON.parse(event.data); if (data.id) { const entry = pending.get(data.id); pending.delete(data.id); if (data.error) entry?.reject(new Error(JSON.stringify(data.error))); else entry?.resolve(data.result); } if (data.method === 'Runtime.exceptionThrown') evidence.errors.push(data.params.exceptionDetails); });
  await call('Page.enable'); await call('Runtime.enable');
  for (const [width, height] of [[390,844],[768,1024],[1440,900]]) {
    await call('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: false });
    await call('Page.navigate', { url: `${origin}/cuentas-x-pagar` });
    await waitFor(() => evaluate(`Boolean(document.querySelector('#cxp-title') || document.querySelector('#cuentas-por-pagar-title') || document.querySelector('nav[aria-label="Opciones de cuentas por pagar"]'))`), 'CxP page');
    await delay(500);
    await measure(`pagos-${width}x${height}`);
    await selectSupplier(width, height);
    let measured = await measure(`pagos-con-facturas-${width}x${height}`);
    assert(measured.total === '25500.00', 'Initial total must be fixture sum');
    await evaluate(`document.querySelector('input[aria-label="Pagar balance completo de factura REG-QA-1"]').click()`);
    await fill('input[aria-label="Monto a aplicar a factura REG-QA-1"]', '15000');
    measured = await measure(`pago-parcial-${width}x${height}`, false);
    assert(measured.fullBalance === false && measured.application === '15000' && measured.total === '15500.00', 'Manual edit must uncheck complete balance and update total');
    await evaluate(`document.querySelector('input[aria-label="Pagar balance completo de factura REG-QA-1"]').click()`);
    await delay(100);
    measured = await measure(`pago-balance-completo-${width}x${height}`, false);
    assert(measured.fullBalance === true && measured.application === '25000' && measured.total === '25500.00', 'Reselecting must restore balance');
    await fill('input[aria-label="Monto a aplicar a factura REG-QA-1"]', '25000.01');
    await waitFor(() => evaluate(`Boolean(document.querySelector('input[aria-label="Monto a aplicar a factura REG-QA-1"][aria-invalid=true]'))`), 'over-balance field error');
    measured = await measure(`pago-error-importe-${width}x${height}`, false);
    assert(measured.alerts.some(text=>text.includes('superar')), 'Over-balance message must be actionable');
    await evaluate(`document.querySelector('input[aria-label="Pagar balance completo de factura REG-QA-1"]').click()`);
    await evaluate(`document.querySelector('button[aria-label="Ver artículos de la factura REG-QA-1"]').click()`);
    await waitFor(() => evaluate(`document.body.innerText.includes('ARTÍCULO SINTÉTICO QA')`), 'invoice detail');
    await measure(`factura-detalle-${width}x${height}`);
    await closeDialog();
    assert(await evaluate(`!document.querySelector('dialog[open]')`), 'Escape closes invoice detail');
    for (const [tab, label] of [['Registro de facturas','registros'],['Notas de crédito y débito','notas'],['Pagos adelantados','adelantos']]) {
      await clickText(tab); await delay(350); await measure(`${label}-${width}x${height}`);
      if (label === 'registros') continue;
      await evaluate(`document.querySelector('button[aria-label="Página siguiente"]').click()`);
      const prefix = label === 'notas' ? 'ND' : 'PA';
      await waitFor(() => evaluate(`document.querySelector('#cxp-panel').innerText.includes('${prefix}-QA-11')`), `${label} page 2`);
      await measure(`${label}-pagina2-${width}x${height}`, false);
      await fill('#cxp-panel input[type=search]', '23');
      await waitFor(() => evaluate(`document.querySelector('#cxp-panel').innerText.includes('${prefix}-QA-23') && document.querySelector('#cxp-panel').innerText.includes('Página 1 de 1')`), `${label} filtered page reset`);
      await measure(`${label}-busqueda-${width}x${height}`, false);
      await clickText('Ver detalle');
      await waitFor(() => evaluate(`Boolean(document.querySelector('dialog[open]')) && !document.querySelector('dialog[open]').innerText.includes('Cargando')`), `${label} detail`);
      await measure(`${label}-detalle-${width}x${height}`);
      await closeDialog();
      assert(await evaluate(`!document.querySelector('dialog[open]')`), `Escape closes ${label} detail`);
      scenario.empty = true;
      await fill('#cxp-panel input[type=search]', 'VACÍO');
      await waitFor(() => evaluate(`document.querySelector('#cxp-panel').innerText.includes('No hay')`), `${label} empty`);
      await measure(`${label}-vacio-${width}x${height}`, false);
      scenario.empty = false; scenario.fail = true;
      await fill('#cxp-panel input[type=search]', 'ERROR');
      await waitFor(() => evaluate(`Boolean(document.querySelector('#cxp-panel [role=alert]'))`), `${label} read error`);
      measured = await measure(`${label}-error-${width}x${height}`, false);
      assert(measured.alerts.some(text=>text.includes('sintético')), 'Synthetic read error rendered');
      scenario.fail = false; scenario.delay = 500;
      await fill('#cxp-panel input[type=search]', 'QA');
      assert(await evaluate(`document.querySelector('#cxp-panel').innerText.includes('Cargando')`), 'Loading state visible');
      await measure(`${label}-cargando-${width}x${height}`, false);
      await waitFor(() => evaluate(`document.querySelector('#cxp-panel').innerText.includes('${prefix}-QA-01')`), `${label} recovery`);
      scenario.delay = 0;
      await measure(`${label}-recuperado-${width}x${height}`, false);
    }
  }
  assert(evidence.errors.length === 0, 'No browser runtime exceptions');
  assert(requests.every(request=>request.method === 'GET'), 'Only GET business requests');
  console.log(`${evidence.checks.length} visual/interaction checks completed at three viewports; synthetic GET requests only.`);
} catch (error) {
  evidence.failure = error.stack;
  console.error(error.stack);
  process.exitCode = 1;
} finally {
  await writeFile(path.join(output, 'qa-cxp-visual-results.json'), JSON.stringify(evidence, null, 2));
  socket?.close();
  if (browser) browser.kill();
  await vite?.close();
  fixture.closeAllConnections();
  await new Promise(resolve => fixture.close(resolve));
}
