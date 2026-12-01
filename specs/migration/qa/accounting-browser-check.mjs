// Synthetic-only browser QA. Starts an owned headless Edge profile and closes it.
// The harness has no SQL client/upstream; all business responses are in memory.
import { spawn } from 'node:child_process';
import { mkdtemp, readFile, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';

const ui = 'http://127.0.0.1:5199';
const output = path.resolve('specs/migration/evidence');
const profile = await mkdtemp(path.join(tmpdir(), 'duke-accounting-qa-'));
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
    body: JSON.stringify({ reset: true, authenticated: true, permissions: 'consultOnly', permissionCodes: [600, 601, 602, 676], emptyAccounting: false, failAccountingReads: false, invalidAccountingResponse: false, delayMs: 0, ...overrides }),
  });
  if (!response.ok) throw new Error('Synthetic configuration failed');
}
async function navigate() {
  await call('Page.navigate', { url: `${ui}/contabilidad` });
  await waitFor(() => evaluate(`Boolean(document.querySelector('#contabilidad-title'))`), 'accounting page');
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
    bodyText: document.querySelector('section[aria-labelledby=contabilidad-title]')?.innerText,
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
  for (const [width, height] of [[390, 844], [768, 1024], [1440, 900]]) {
    await call('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: width === 390 });
    await configure({}); await navigate(); await settled();
    await measure(`loaded-${width}x${height}`);
    await screenshot(`qa-accounting-${width}x${height}.png`);
    await evaluate(`document.querySelector('input[type=date]').closest('article').scrollIntoView()`);
    await screenshot(`qa-accounting-journal-${width}x${height}.png`);
  }
  await configure({ permissionCodes: [600] }); await navigate(); await settled(); await measure('catalog-permission-only');
  await configure({ permissionCodes: [676], emptyAccounting: true }); await navigate(); await settled(); await measure('journal-empty');
  await configure({ permissionCodes: [676], failAccountingReads: true }); await navigate(); await settled(); await measure('journal-error');
  await configure({ permissionCodes: [600], invalidAccountingResponse: true }); await navigate(); await settled(); await measure('catalog-invalid-response');
  await configure({ permissionCodes: [676], delayMs: 1800 }); await navigate();
  await waitFor(() => evaluate(`document.body.innerText.includes('Cargando')`), 'loading state'); await measure('journal-loading'); await settled();
  await call('Emulation.setDeviceMetricsOverride', { width: 390, height: 844, deviceScaleFactor: 1, mobile: true });
  await configure({ permissionCodes: [676] }); await navigate(); await settled();
  await evaluate(`(() => {
    const input = document.querySelector('input[type=date]');
    const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set;
    setter.call(input, '2026-12-31'); input.dispatchEvent(new Event('input', { bubbles: true })); input.dispatchEvent(new Event('change', { bubbles: true }));
  })()`);
  await delay(300); await measure('journal-invalid-range'); await screenshot('qa-accounting-invalid-range-mobile.png');
  evidence.status = 'completed';
} catch (error) {
  evidence.status = 'failed'; evidence.error = error.message;
  process.exitCode = 1;
} finally {
  await writeFile(path.join(output, 'accounting-ui-2026-10-23.json'), JSON.stringify(evidence, null, 2) + '\n');
  if (socket?.readyState === WebSocket.OPEN) {
    socket.send(JSON.stringify({ id: ++id, method: 'Browser.close' }));
    await delay(300);
  }
  socket?.close(); browser.kill();
  console.log(JSON.stringify({ status: evidence.status, checks: evidence.checks.length, error: evidence.error }));
}
