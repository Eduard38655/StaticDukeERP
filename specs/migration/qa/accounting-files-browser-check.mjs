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
  await waitFor(() => evaluate(`Boolean(document.querySelector('#contabilidad-title') || document.querySelector('.accounting-report-page') || document.body?.innerText.includes('Acceso denegado'))`), 'accounting page');
}
async function settled() {
  await waitFor(() => evaluate(`Boolean(document.body) && !document.body.innerText.includes('Cargando')`), 'accounting reads');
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
    activeElement: { tag: document.activeElement?.tagName, label: document.activeElement?.getAttribute('aria-label'), popup: document.activeElement?.getAttribute('aria-haspopup'), text: document.activeElement?.textContent?.slice(0, 160) },
    openDialogs: document.querySelectorAll('dialog[open]').length,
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
  const requests = async () => ((await (await fetch(`${ui}/__qa/state`)).json()).requests).filter(r => r.path.startsWith('/api/accounting/'));
  const open = async title => {
    await evaluate(`(() => { const button=document.querySelector('button[aria-label="Abrir ${title}"]'); button.focus(); button.click(); })()`);
    await waitFor(() => evaluate(`Boolean(document.querySelector('dialog[open]'))`), 'open ' + title);
    await settled();
  };
  const close = async () => {
    await evaluate(`[...document.querySelectorAll('dialog[open] button')].find(x => x.textContent === 'Cerrar pantalla').click()`);
    await waitFor(() => evaluate(`document.querySelectorAll('dialog[open]').length === 0`), 'closed modal');
    try {
      await waitFor(() => evaluate(`document.activeElement?.getAttribute('aria-haspopup') === 'dialog'`), 'launcher focus restored');
    } catch (error) {
      await measure('focus-restoration-failure');
      throw error;
    }
  };
  for (const [width, height] of [[390, 844], [768, 1024], [1440, 900]]) {
    await call('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: width === 390 });
    await configure({}); await navigate(); await settled();
    check((await requests()).length === 0, 'Dashboard queried business endpoints before opening');
    const dashboard = await measure(`launcher-${width}x${height}`);
    check(!dashboard.bodyOverflow, 'Launcher overflow');
    await screenshot(`qa-accounting-files-launcher-${width}x${height}.png`);
    for (const [title, endpoint] of [
      ['Catálogo de cuentas', '/api/accounting/catalog'],
      ['Tipos de transacción', '/api/accounting/entry-type-catalog'],
      ['Períodos contables', '/api/accounting/periods'],
      ['Configuración de cuentas', '/api/accounting/account-configurations'],
      ['Entradas de diario', '/api/accounting/journal-history'],
      ['Cierres fiscales', '/api/accounting/fiscal-closes'],
      ['Reportes contables', null],
    ]) {
      await configure({}); await navigate(); await settled();
      await open(title);
      const current = await requests();
      check(current.every(r => r.path === endpoint), 'Unrelated modal request: ' + title);
      if (endpoint) check(current.length > 0, 'Missing request: ' + title);
      const measurement = await measure(`${title}-${width}x${height}`);
      check(!measurement.bodyOverflow && measurement.dialogWidth <= width, 'Modal overflow: ' + title);
      const scroll = await evaluate(`(() => { const d=document.querySelector('dialog[open]'); return {w:d.clientWidth,s:d.scrollWidth}; })()`);
      check(scroll.s <= scroll.w + 1, 'Modal horizontal content overflow: ' + title);
      if (title === 'Configuración de cuentas') {
        check(await evaluate(`document.querySelector('dialog[open]').innerText.includes('001101') && document.querySelector('dialog[open]').innerText.includes('Descripción no disponible')`), 'Configuration fields missing');
        await screenshot(`qa-accounting-files-configurations-${width}x${height}.png`);
      }
      if (title === 'Entradas de diario') {
        await screenshot(`qa-accounting-files-history-${width}x${height}.png`);
        await evaluate(`document.querySelector('button[aria-label^="Ver entrada"]').click()`);
        await waitFor(() => evaluate(`document.querySelectorAll('dialog[open]').length === 2 && [...document.querySelectorAll('dialog[open]')].at(-1).innerText.includes('Totales de cabecera')`), 'nested journal detail');
        await measure(`journal-detail-${width}x${height}`);
        await evaluate(`[...document.querySelectorAll('dialog[open]')].at(-1).querySelector('button[aria-label="Cerrar"]').click()`);
      }
      await close();
      check(await evaluate(`document.activeElement?.getAttribute('aria-label') === ${JSON.stringify('Abrir ' + title)}`), 'Focus did not return to launcher');
    }
  }
  await configure({ permissionCodes: [18] }); await navigate(); await settled();
  check(await evaluate(`document.querySelectorAll('button[aria-haspopup="dialog"]').length === 1`), 'Only18 has other launchers');
  check((await requests()).length === 0, 'Only18 eagerly queried');
  await open('Configuración de cuentas');
  check((await requests()).every(r => r.path === '/api/accounting/account-configurations'), 'Only18 leaked queries');
  await evaluate(`(() => { const input=document.querySelector('input[placeholder="Código, descripción o cuenta"]'); Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, 'NOEXISTE'); input.dispatchEvent(new Event('input', {bubbles:true})); })()`);
  await waitFor(() => evaluate(`document.body.innerText.includes('No hay configuraciones para estos filtros.')`), 'local search empty');
  await measure('configurations-only18-local-filter');
  await configure({ permissionCodes: [18], failAccountingReads: true }); await navigate(); await settled(); await open('Configuración de cuentas');
  check(await evaluate(`Boolean(document.querySelector('dialog[open] [role=alert]'))`), 'Missing error state');
  await measure('configurations-error');
  await configure({ permissionCodes: [18], emptyAccounting: true }); await navigate(); await settled(); await open('Configuración de cuentas');
  check(await evaluate(`document.body.innerText.includes('No hay configuraciones para estos filtros.')`), 'Missing empty state');
  await measure('configurations-empty');
  await call('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
  await call('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
  await waitFor(() => evaluate(`document.querySelectorAll('dialog[open]').length === 0`), 'Escape closes section');
  await waitFor(() => evaluate(`document.activeElement?.getAttribute('aria-haspopup') === 'dialog'`), 'Escape launcher focus restored');
  check(await evaluate(`document.activeElement?.getAttribute('aria-label') === 'Abrir Configuración de cuentas'`), 'Escape did not restore launcher focus');
  await measure('escape-restores-launcher-focus');
  evidence.status = 'completed';
} catch (error) {
  evidence.status = 'failed'; evidence.error = error.message; process.exitCode = 1;
} finally {
  await writeFile(path.join(output, 'accounting-files-modal-ui-2026-10-23.json'), JSON.stringify(evidence, null, 2) + '\n');
  if (socket?.readyState === WebSocket.OPEN) { socket.send(JSON.stringify({ id: ++id, method: 'Browser.close' })); await delay(300); }
  socket?.close(); browser.kill();
  console.log(JSON.stringify({ status: evidence.status, checks: evidence.checks.length, error: evidence.error }));
}
