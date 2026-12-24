import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import puppeteer from 'puppeteer-core';
import ffmpegPath from 'ffmpeg-static';

const ROOT = path.dirname(fileURLToPath(import.meta.url));
const CFG = JSON.parse(fs.readFileSync(path.join(ROOT, 'config.json'), 'utf8'));

const argv = process.argv.slice(2);
const arg = (name, def = null) => {
  const i = argv.indexOf('--' + name);
  return i >= 0 && argv[i + 1] ? argv[i + 1] : def;
};
const format = arg('format', 'landscape');
const mode = arg('mode', 'stills');
const F = CFG[format];
if (!F) throw new Error('bad format: ' + format);
const FPS = Number(arg('fps', CFG.fps));

const MIME = {
  '.html': 'text/html; charset=utf-8', '.css': 'text/css; charset=utf-8', '.js': 'text/javascript; charset=utf-8',
  '.png': 'image/png', '.jpg': 'image/jpeg', '.svg': 'image/svg+xml', '.ttf': 'font/ttf', '.woff2': 'font/woff2', '.json': 'application/json',
};
const server = http.createServer((req, res) => {
  try {
    const u = new URL(req.url, 'http://x');
    let rel = decodeURIComponent(u.pathname);
    if (rel === '/') rel = '/index.html';
    const file = path.resolve(ROOT, '.' + rel);
    if (!file.startsWith(ROOT)) throw new Error('forbidden');
    if (!fs.existsSync(file) || fs.statSync(file).isDirectory()) { res.writeHead(404); res.end('not found'); return; }
    res.writeHead(200, { 'Content-Type': MIME[path.extname(file).toLowerCase()] || 'application/octet-stream', 'Cache-Control': 'no-store' });
    fs.createReadStream(file).pipe(res);
  } catch (e) { res.writeHead(500); res.end(String(e)); }
});
await new Promise(r => server.listen(0, '127.0.0.1', r));
const port = server.address().port;

const chrome = ['C:/Program Files/Google/Chrome/Application/chrome.exe', 'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p => fs.existsSync(p));
if (!chrome) throw new Error('No Chrome/Edge found');
const browser = await puppeteer.launch({
  executablePath: chrome,
  headless: true,
  args: ['--font-render-hinting=none', '--force-color-profile=srgb', '--disable-lcd-text', '--hide-scrollbars', '--disable-gpu', '--disable-dev-shm-usage'],
});
const page = await browser.newPage();
await page.setViewport({ width: F.width, height: F.height, deviceScaleFactor: 1 });
page.on('console', msg => { if (msg.type() === 'error') console.error('[page]', msg.text()); });
page.on('pageerror', err => console.error('[pageerror]', err.message));
const cover = arg('cover', '') === '1' ? '&cover=1' : '';
await page.goto(`http://127.0.0.1:${port}/index.html?format=${format}${cover}`, { waitUntil: 'networkidle0', timeout: 60000 });
await page.evaluate(async () => {
  await document.fonts.ready;
  for (let i = 0; i < 120 && !window.PROMO?.ready; i++) await new Promise(r => setTimeout(r, 50));
  await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
});
const info = await page.evaluate(() => ({ ready: window.PROMO?.ready, duration: window.PROMO?.duration, format: window.PROMO?.format }));
console.log('ready:', JSON.stringify(info));

if (mode === 'stills') {
  const times = arg('times', '0').split(',').map(Number);
  const outdir = path.resolve(ROOT, arg('outdir', 'assets/out/stills'));
  fs.mkdirSync(outdir, { recursive: true });
  const prefix = arg('prefix', format);
  for (const t of times) {
    await page.evaluate(tt => window.PROMO.seek(tt), t);
    const buf = await page.screenshot({ type: 'png' });
    const file = path.join(outdir, `${prefix}-${t.toFixed(2).padStart(5, '0')}.png`);
    fs.writeFileSync(file, buf);
    console.log('still', path.relative(ROOT, file), (buf.length / 1024).toFixed(0) + 'KB');
  }
} else if (mode === 'video') {
  const out = path.resolve(ROOT, arg('out', F.video));
  fs.mkdirSync(path.dirname(out), { recursive: true });
  const startT = Number(arg('start', 0));
  const endT = Number(arg('end', F.duration));
  const total = Math.round((endT - startT) * FPS);
  console.log(`rendering ${total} frames (${startT}s → ${endT}s) at ${F.width}x${F.height} @${FPS} → ${path.relative(ROOT, out)}`);
  const shot = arg('shot', 'jpeg');
  const vcodec = shot === 'png' ? 'png' : 'mjpeg';
  const ff = spawn(ffmpegPath, [
    '-y', '-loglevel', 'error', '-f', 'image2pipe', '-vcodec', vcodec, '-framerate', String(FPS), '-i', '-',
    '-an', '-vf', 'scale=in_range=full:out_range=tv:in_color_matrix=bt601:out_color_matrix=bt709,format=yuv420p',
    '-c:v', 'libx264', '-preset', arg('preset', 'medium'), '-crf', arg('crf', '15'), '-profile:v', 'high',
    '-color_range', 'tv', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709',
    '-r', String(FPS), '-movflags', '+faststart', out,
  ], { stdio: ['pipe', 'ignore', 'pipe'] });
  let errLog = '';
  ff.stderr.on('data', d => { errLog += d.toString(); });
  const t0 = Date.now();
  for (let i = 0; i < total; i++) {
    const t = startT + i / FPS;
    await page.evaluate(tt => window.PROMO.seek(tt), t);
    const buf = shot === 'png' ? await page.screenshot({ type: 'png' }) : await page.screenshot({ type: 'jpeg', quality: Number(arg('quality', '96')) });
    if (!ff.stdin.write(buf)) await once(ff.stdin, 'drain');
    if (i % 60 === 0 || i === total - 1) {
      const el = ((Date.now() - t0) / 1000).toFixed(1);
      console.log(`frame ${i + 1}/${total}  t=${t.toFixed(2)}s  elapsed ${el}s`);
    }
  }
  ff.stdin.end();
  const [code] = await once(ff, 'close');
  if (errLog.trim()) console.error(errLog.trim());
  if (code !== 0) throw new Error('ffmpeg exited ' + code);
  console.log('done', path.relative(ROOT, out), fs.statSync(out).size, 'bytes');
}

await browser.close();
server.close();
