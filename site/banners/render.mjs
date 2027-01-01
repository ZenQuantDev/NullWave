// Makes every banner from banner.html with Firefox: node site/banners/render.mjs [start of a name]   (PNG for screens, PDF for paper, in artifacts/banners)
import http from 'node:http'; import fs from 'node:fs'; import os from 'node:os'; import path from 'node:path'; import { spawn } from 'node:child_process';

const root = path.resolve(import.meta.dirname, '../..'), out = path.join(root, 'artifacts/banners');
const firefox = process.env.FIREFOX ?? (process.platform === 'win32' ? 'C:/Program Files/Mozilla Firefox/firefox.exe' : 'firefox');
const screen = (name, w, h, rest) => ({ name: `${name}-${w}x${h}.png`, w, h, unit: 'px', bleed: 0, ...rest });
const paper = (name, w, h, bleed, rest) => ({ name: `print-${name}.pdf`, w, h, unit: 'mm', bleed, ...rest });
const jobs = [
  ...[['street', 'dark'], ['quiet', 'black'], ['app', 'dark']].flatMap(([design, look]) => [
    screen(`${design}-square`, 1080, 1080, { design, look }),
    screen(`${design}-portrait`, 1080, 1350, { design, look }),
    screen(`${design}-story`, 1080, 1920, { design, look })]),
  ...[['street', 'dark'], ['quiet', 'black']].map(([design, look]) => screen(`${design}-landscape`, 1200, 675, { design, look })),
  screen('street-header', 1500, 500, { design: 'street', look: 'dark', qr: 0 }),
  paper('poster-A3-shop', 297, 420, 3, { design: 'street', look: 'dark' }),
  paper('poster-A4-shop', 210, 297, 3, { design: 'street', look: 'dark' }),
  paper('poster-A4-home', 210, 297, 0, { design: 'street', look: 'paper' }),
  paper('poster-A4-tear-off', 210, 297, 0, { design: 'street', look: 'paper', tabs: 1 }),
  paper('sticker-10cm-shop', 100, 100, 3, { design: 'street', look: 'dark' }),
  ...['0.7.1', '0.7.2', '0.7.3'].map((v) => screen(`release-${v}`, 3000, 1000, { page: 'release-painting.html', v })),
].filter((job) => job.name.startsWith(process.argv[2] ?? ''));

const types = { '.html': 'text/html', '.jpg': 'image/jpeg', '.svg': 'image/svg+xml', '.webp': 'image/webp', '.woff2': 'font/woff2' };
const server = http.createServer((q, r) => {
  const file = path.join(root, decodeURIComponent(q.url.split('?')[0]));
  // Only the files a banner needs, so nothing else of the folder can be read while this runs.
  if (![path.join(root, 'site'), path.join(root, 'Assets/Logo'), path.join(root, 'Assets/Art')].some((d) => file.startsWith(d + path.sep)) || !fs.existsSync(file)) { r.writeHead(404); return r.end(); }
  r.writeHead(200, { 'content-type': types[path.extname(file)] ?? 'application/octet-stream' });
  fs.createReadStream(file).pipe(r);
});
await new Promise((ok) => server.listen(0, '127.0.0.1', ok));
const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'nw-banners-'));
const browser = spawn(firefox, ['--headless', '--no-remote', '--profile', profile, '--remote-debugging-port', '0', 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
const address = await new Promise((ok, no) => {
  browser.stderr.on('data', (d) => { const m = /ws:\/\/\S+/.exec(d); if (m) ok(m[0].replace(/\/$/, '')); });
  browser.on('error', no); setTimeout(() => no(new Error('Firefox did not start')), 30000);
});
const socket = new WebSocket(`${address}/session`), waiting = new Map();
await new Promise((ok, no) => { socket.onopen = ok; socket.onerror = no; });
socket.onmessage = (m) => { const d = JSON.parse(m.data), w = waiting.get(d.id); if (w) d.type === 'error' ? w[1](new Error(d.message)) : w[0](d.result); };
let id = 0;
const call = (method, params) => new Promise((ok, no) => { waiting.set(++id, [ok, no]); socket.send(JSON.stringify({ id, method, params })); });
try {
  await call('session.new', { capabilities: {} });
  const context = (await call('browsingContext.getTree', {})).contexts[0].context;
  fs.mkdirSync(out, { recursive: true });
  for (const { name, page = 'banner.html', ...job } of jobs) {
    if (job.unit === 'px') await call('browsingContext.setViewport', { context, viewport: { width: job.w, height: job.h }, devicePixelRatio: 1 });
    await call('browsingContext.navigate', { context, url: `http://127.0.0.1:${server.address().port}/site/banners/${page}?${new URLSearchParams(job)}`, wait: 'complete' });
    const done = await call('script.evaluate', { expression: `new Promise((ok) => { const t = setInterval(() => { if ('ready' in document.body.dataset) { clearInterval(t); ok(true); } }, 20); setTimeout(() => ok(false), 10000); })`, target: { context }, awaitPromise: true });
    if (!done.result.value) throw new Error(`${name} was not drawn`);
    const size = { width: (job.w + 2 * job.bleed) / 10, height: (job.h + 2 * job.bleed) / 10 };
    const file = job.unit === 'px' ? await call('browsingContext.captureScreenshot', { context })
      : await call('browsingContext.print', { context, background: true, margin: { top: 0, right: 0, bottom: 0, left: 0 }, page: size, shrinkToFit: false });
    fs.writeFileSync(path.join(out, name), Buffer.from(file.data, 'base64'));
    console.log(name);
  }
} finally {
  await call('browser.close', {}).catch(() => {});
  server.close();
  await new Promise((ok) => setTimeout(ok, 1500)); // Firefox still writes to its profile while it closes
  browser.kill();
  fs.rmSync(profile, { recursive: true, force: true, maxRetries: 5 });
}
process.exit(0);
