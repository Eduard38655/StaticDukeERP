// Synthetic-only browser QA. Starts an owned headless Edge profile and closes it.
// The harness has no SQL client/upstream; all business responses are in memory.
import { spawn } from 'node:child_process';
import { mkdtemp, readFile, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';

const ui = 'http://127.0.0.1:5199';
const output = path.resolve('specs/migration/evidence');
const profile = await mkdtemp(path.join(tmpdir(), 'duke-accounting-read-qa-'));
const browser = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', [
  '--headless=new', '--disable-gpu', '--no-first-run', '--no-default-browser-check',
  '--remote-debugging-port=0', `--user-data-dir=${profile}`, 'about:blank',
], { windowsHide: true, stdio: 'ignore' });
let socket;
let id = 0;
const pending = new Map();
const evidence = { checkedUtc: new Date().toISOString(), syntheticOnly: true, sql: false, browser: 'Microsoft Edge headless; CDP via Node WebSocket', checks: [] };
async function waitFor(check, name) {
  for (let attempt = 0; attempt < 100; attempt++) {
    const result = await check();
    if (result) return result;
    await delay(100);
  }
  throw new Error(`Timed out: ${name}`);
}
function call(method, params = {}) {
  return new Promise((resolve, reject) => {
    const requestId = ++id;
    pending.set(requestId, { resolve, reject });
    socket.send(JSON.stringify({ id: requestId, method, params }));
  });
}
async function evaluate(expression) {
  const result = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
  if (result.exceptionDetails) throw new Error(JSON.stringify(result.exceptionDetails));
  return result.result.value;
}
async function configure(overrides) {
  const response = await fetch(`${ui}/__qa/configure`, {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ reset: true, authenticated: true, permissions: 'all', permissionCodes: [18, 600, 601, 602, 631, 651, 654, 676], emptyAccounting: false, failAccountingReads: false, invalidAccountingResponse: false, delayMs: 0, accountingDetailStatus: 200, accountingReportTooLarge: false, ...overrides }),
  });
  if (!response.ok) throw new Error('Synthetic configuration failed');
}
async function navigate(route = '/contabilidad') {
  await call('Page.navigate', { url: `${ui}${route}` });
  await waitFor(() => evaluate(`Boolean(document.querySelector('#contabilidad-title') || document.querySelector('.accounting-report-page') || document.body.innerText.includes('Acceso denegado'))`), 'accounting page');
}
async function settled() {
  await waitFor(() => evaluate(`!document.body.innerText.includes('Cargando')`), 'accounting reads');
}
async function measure(label) {
  const result = await evaluate(`(() => ({
    width: innerWidth, height: innerHeight, scrollWidth: document.documentElement.scrollWidth,
    bodyOverflow: document.documentElement.scrollWidth > innerWidth,
    title: document.querySelector('#contabilidad-title')?.textContent,
    sections: [...document.querySelectorAll('article h2')].map(x => x.textContent),
    dates: [...document.querySelectorAll('input[type=date]')].map(x => x.value),
    alerts: [...document.querySelectorAll('[role=alert]')].map(x => x.textContent),
    dateControls: [...document.querySelectorAll('input[type=date]')].map(x => ({ width: x.getBoundingClientRect().width, height: x.getBoundingClientRect().height, invalid: x.getAttribute('aria-invalid') })),
    bodyText: document.querySelector('main')?.innerText || document.body.innerText,
    dialogWidth: document.querySelector('dialog[open]')?.getBoundingClientRect().width,
  }))()`);
  const state = await (await fetch(`${ui}/__qa/state`)).json();
  evidence.checks.push({ label, ...result, requests: state.requests });
  return result;
}
async function screenshot(name) {
  const result = await call('Page.captureScreenshot', { format: 'png', captureBeyondViewport: false });
  await writeFile(path.join(output, name), Buffer.from(result.data, 'base64'));
}
try {
  const port = await waitFor(async () => {
    try {
      const activePort = await readFile(path.join(profile, 'DevToolsActivePort'), 'utf8');
      const value = Number(activePort.split(/\r?\n/)[0]);
      return Number.isInteger(value) && value > 0 && value < 65536 ? value : null;
    } catch { return null; }
  }, 'owned browser port file');
  const pages = await waitFor(async () => {
    try { return await (await fetch(`http://127.0.0.1:${port}/json/list`)).json(); } catch { return null; }
  }, 'owned browser');
  socket = new WebSocket(pages.find(page => page.type === 'page').webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { socket.addEventListener('open', resolve, { once: true }); socket.addEventListener('error', reject, { once: true }); });
  socket.addEventListener('message', event => {
    const message = JSON.parse(event.data);
    if (!pending.has(message.id)) return;
    const item = pending.get(message.id); pending.delete(message.id);
    if (message.error) item.reject(new Error(JSON.stringify(message.error))); else item.resolve(message.result);
  });
  await call('Page.enable');
  await call('Runtime.enable');
  const check = (value, message) => { if (!value) throw new Error(message); };
  const accountingRequests = async () => ((await (await fetch(`${ui}/__qa/state`)).json()).requests).filter(r => r.path.startsWith('/api/accounting/'));
  const record = async label => {
    const measurement = await measure(label);
    check(!measurement.bodyOverflow, 'Page overflow: ' + label);
    return measurement;
  };
  const clickText = async (text, scope = 'document') => evaluate(`(() => {
    const root = ${scope}; const button = [...root.querySelectorAll('button')].find(x => x.textContent.trim() === ${JSON.stringify(text)});
    if (!button) throw new Error('Button missing'); button.click();
  })()`);
  if (!process.argv.includes('--print-only')) {
  for (const [width, height] of [[390, 844], [768, 1024], [1440, 900]]) {
    await call('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: width === 390 });
    await configure({}); await navigate(); await settled();
    await record(`loaded-${width}x${height}`);
    await screenshot(`qa-accounting-read-${width}x${height}.png`);
    await evaluate(`document.querySelector('#accounting-configurations-title').closest('article').scrollIntoView()`);
    await record(`configurations-${width}x${height}`);
    await screenshot(`qa-accounting-configurations-${width}x${height}.png`);
    await evaluate(`document.querySelector('#accounting-history-title').closest('article').scrollIntoView()`);
    await screenshot(`qa-accounting-read-history-${width}x${height}.png`);
    await evaluate(`document.querySelector('button[aria-label^="Ver entrada"]').click()`);
    await waitFor(() => evaluate(`Boolean(document.querySelector('dialog[open]')) && document.querySelector('dialog').innerText.includes('Totales de cabecera')`), 'loaded detail');
    const detail = await record(`detail-${width}x${height}`);
    check(detail.dialogWidth <= width, 'Dialog overflow');
    check(await evaluate(`document.querySelector('dialog').innerText.includes('Los totales guardados no coinciden')`), 'Integrity warning absent');
    await screenshot(`qa-accounting-read-detail-${width}x${height}.png`);
  }
  await configure({ permissionCodes: [18] }); await navigate(); await settled();
  check((await accountingRequests()).every(r => r.path === '/api/accounting/account-configurations'), 'Configuration permission leaked a request');
  check(await evaluate(`document.body.innerText.includes('001101') && document.body.innerText.includes('Descripción no disponible') && document.body.innerText.includes('Sin cuenta asignada')`), 'Configuration fields or warning unavailable');
  await record('configurations-only18');
  await evaluate(`(() => { const input = document.querySelector('input[placeholder="Código, descripción o cuenta"]'); Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, 'NOEXISTE'); input.dispatchEvent(new Event('input', { bubbles: true })); })()`);
  await waitFor(() => evaluate(`document.body.innerText.includes('No hay configuraciones para estos filtros.')`), 'configuration local filter');
  await record('configurations-local-empty');
  await configure({ permissionCodes: [18], failAccountingReads: true }); await navigate(); await settled();
  check(await evaluate(`document.querySelector('[role=alert]')?.innerText.includes('Fallo contable')`), 'Configuration error missing');
  await record('configurations-error');
  await configure({ permissionCodes: [676] }); await navigate(); await settled();
  await clickText('Siguiente');
  await waitFor(() => evaluate(`document.body.innerText.includes('Página 2 de 2')`), 'next page');
  await record('journal-page-two');
  await configure({ permissionCodes: [600] }); await navigate(); await settled();
  check((await accountingRequests()).every(r => r.path === '/api/accounting/catalog'), 'Catalogue permission leaked a request');
  await record('catalog-only');
  await configure({ permissionCodes: [631] }); await navigate(); await settled();
  check((await accountingRequests()).every(r => r.path === '/api/accounting/fiscal-closes'), 'Close permission leaked a request');
  await record('fiscal-closes-only');
  await configure({ permissionCodes: [676], emptyAccounting: true }); await navigate(); await settled();
  check(await evaluate(`document.body.innerText.includes('No hay entradas para estos filtros')`), 'Empty state missing');
  await record('journal-empty');
  await configure({ permissionCodes: [676], failAccountingReads: true }); await navigate(); await settled(); await record('journal-error');
  await configure({ permissionCodes: [600], invalidAccountingResponse: true }); await navigate(); await settled(); await record('catalog-invalid-response');
  await configure({ permissionCodes: [676], delayMs: 1800 }); await navigate();
  await waitFor(() => evaluate(`document.body.innerText.includes('Cargando')`), 'loading state');
  await record('journal-loading'); await settled();
  await call('Emulation.setDeviceMetricsOverride', { width: 390, height: 844, deviceScaleFactor: 1, mobile: true });
  await configure({ permissionCodes: [676] }); await navigate(); await settled();
  const beforeInvalid = (await accountingRequests()).length;
  await evaluate(`(() => {
    const input = document.querySelector('input[type=date]');
    const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set;
    setter.call(input, '2026-12-31'); input.dispatchEvent(new Event('input', { bubbles: true })); input.dispatchEvent(new Event('change', { bubbles: true }));
  })()`);
  await clickText('Consultar entradas');
  await delay(250);
  check((await accountingRequests()).length === beforeInvalid, 'Invalid range queried the API');
  const invalid = await record('journal-invalid-range');
  check(invalid.alerts.length > 0, 'Invalid range alert missing');
  await screenshot('qa-accounting-read-invalid-range-mobile.png');
  await configure({ permissionCodes: [676], accountingDetailStatus: 409 }); await navigate(); await settled();
  await evaluate(`document.querySelector('button[aria-label^="Ver entrada"]').click()`);
  await waitFor(() => evaluate(`document.querySelector('dialog[open]')?.innerText.includes('Conflicto sintético')`), 'detail conflict');
  await record('journal-detail-conflict');
  }
  await call('Emulation.setDeviceMetricsOverride', { width: 1440, height: 1000, deviceScaleFactor: 1, mobile: false });
  for (const [kind, code, route] of [
    ['catalog', 651, '/contabilidad/reportes/catalogo/imprimir?includeInactive=true'],
    ['journal', 654, '/contabilidad/reportes/diario/imprimir?from=2026-10-01&to=2026-10-31&status=all'],
  ]) {
    await configure({ permissionCodes: [code] }); await navigate(route); await settled();
    check(await evaluate(`Boolean(document.querySelector('.accounting-print-document'))`), 'Print document missing: ' + kind);
    check((await accountingRequests()).every(r => r.path === '/api/accounting/reports/' + kind), 'Print used unrelated read permission');
    await record('print-' + kind);
    await screenshot('qa-accounting-read-print-' + kind + '.png');
    const pdf = await call('Page.printToPDF', { printBackground: true, preferCSSPageSize: true });
    await writeFile(path.join(output, 'qa-accounting-read-' + kind + '.pdf'), Buffer.from(pdf.data, 'base64'));
  }
  if (!process.argv.includes('--print-only')) {
  await configure({ permissionCodes: [654], accountingReportTooLarge: true });
  await navigate('/contabilidad/reportes/diario/imprimir?from=2026-10-01&to=2026-10-31'); await settled();
  const tooLarge = await record('print-report-too-large');
  check(tooLarge.alerts.length > 0, 'Report limit error missing');
  check(await evaluate(`[...document.querySelectorAll('button')].find(x => x.textContent.includes('Imprimir /')).disabled`), 'Failed report allowed print');
  await configure({ permissions: 'consultOnly', permissionCodes: [651] });
  await navigate('/contabilidad/reportes/catalogo/imprimir'); await settled();
  check(await evaluate(`document.body.innerText.includes('Acceso denegado')`), 'Print without print permission allowed');
  check((await accountingRequests()).length === 0, 'Unauthorized print made API requests');
  await record('print-permission-denied');
  await configure({ permissionCodes: [654] }); await navigate(); await settled();
  check((await accountingRequests()).length === 0, 'Report-only root loaded an unrelated catalogue');
  await record('report-only-root');
  }
  evidence.status = 'completed';
} catch (error) {
  evidence.status = 'failed'; evidence.error = error.message;
  process.exitCode = 1;
} finally {
  await writeFile(path.join(output, process.argv.includes('--print-only') ? 'accounting-read-print-ui-2026-10-23.json' : 'accounting-read-ui-2026-10-23.json'), JSON.stringify(evidence, null, 2) + '\n');
  if (socket?.readyState === WebSocket.OPEN) {
    socket.send(JSON.stringify({ id: ++id, method: 'Browser.close' }));
    await delay(300);
  }
  socket?.close(); browser.kill();
  console.log(JSON.stringify({ status: evidence.status, checks: evidence.checks.length, error: evidence.error }));
}
