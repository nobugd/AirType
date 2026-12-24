import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawnSync } from 'node:child_process';
import ffmpegPath from 'ffmpeg-static';

const ROOT = path.dirname(fileURLToPath(import.meta.url));
const CFG = JSON.parse(fs.readFileSync(path.join(ROOT, 'config.json'), 'utf8'));
const formats = process.argv.slice(2).filter(a => CFG[a]);
for (const format of (formats.length ? formats : ['landscape', 'portrait'])) {
  const F = CFG[format];
  const video = path.resolve(ROOT, F.video);
  const audio = path.resolve(ROOT, F.audio);
  const out = path.resolve(ROOT, F.out);
  if (!fs.existsSync(video)) throw new Error('missing video: ' + video);
  if (!fs.existsSync(audio)) throw new Error('missing audio: ' + audio);
  const filter = 'volume=4.5dB,alimiter=limit=0.891:attack=5:release=60:level=disabled,aresample=48000';
  const args = [
    '-y', '-hide_banner', '-loglevel', 'error',
    '-i', video, '-i', audio,
    '-filter_complex', `[1:a]${filter}[a]`,
    '-map', '0:v:0', '-map', '[a]',
    '-c:v', 'copy', '-c:a', 'aac', '-b:a', '192k', '-ar', '48000', '-ac', '2',
    '-metadata', 'title=轻语 AirType · 把手机变成 Windows 的无线语音键盘',
    '-shortest', '-movflags', '+faststart', out,
  ];
  const r = spawnSync(ffmpegPath, args, { encoding: 'utf8' });
  if (r.status !== 0) throw new Error(r.stderr || 'ffmpeg failed');
  console.log('muxed', format, '→', path.relative(ROOT, out), (fs.statSync(out).size / 1048576).toFixed(2) + ' MB');
}
