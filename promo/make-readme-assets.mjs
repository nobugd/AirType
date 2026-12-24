/* Builds the README assets:
   1) a <10 MB copy of the X film for direct download / later web upload
   2) a 720p, 10 fps animated preview that starts on the poster frame */
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawnSync } from 'node:child_process';
import ffmpegPath from 'ffmpeg-static';

const ROOT = path.dirname(fileURLToPath(import.meta.url));
const SRC = path.resolve(ROOT, 'assets/out/airtype-promo-x-16x9.mp4');
const POSTER = path.resolve(ROOT, 'assets/out/poster-x-16x9.jpg');
const OUT_MP4 = path.resolve(ROOT, '../docs/media/airtype-promo-x-16x9.mp4');
const OUT_GIF = path.resolve(ROOT, '../docs/images/airtype-promo-x-16x9-preview.gif');
for (const f of [SRC, POSTER]) if (!fs.existsSync(f)) throw new Error('missing input: ' + f);
fs.mkdirSync(path.dirname(OUT_MP4), { recursive: true });
fs.mkdirSync(path.dirname(OUT_GIF), { recursive: true });

function run(args, label) {
  const r = spawnSync(ffmpegPath, args, { encoding: 'utf8' });
  if (r.status !== 0) throw new Error(label + ' failed:\n' + (r.stderr || ''));
  console.log(label, '→', (fs.statSync(args[args.length - 1]).size / 1048576).toFixed(2) + ' MB');
}

/* 1 · lighter README/download encode of the X master */
run([
  '-y', '-hide_banner', '-loglevel', 'error', '-i', SRC,
  '-c:v', 'libx264', '-preset', 'slow', '-crf', '20', '-pix_fmt', 'yuv420p', '-profile:v', 'high',
  '-color_primaries', 'bt709', '-color_trc', 'bt709', '-colorspace', 'bt709', '-color_range', 'tv',
  '-c:a', 'aac', '-b:a', '160k', '-ar', '48000', '-movflags', '+faststart', OUT_MP4,
], 'mp4 (CRF20, 160k audio)');

/* 2 · poster 1.3 s + full film as an inline animated preview */
run([
  '-y', '-hide_banner', '-loglevel', 'error',
  '-loop', '1', '-framerate', '10', '-t', '1.3', '-i', POSTER,
  '-i', OUT_MP4,
  '-filter_complex',
  '[0:v]fps=10,scale=720:404:flags=lanczos,setsar=1,format=rgb24,trim=duration=1.3,setpts=PTS-STARTPTS[a];' +
  '[1:v]fps=10,scale=720:404:flags=lanczos,setsar=1,format=rgb24,setpts=PTS-STARTPTS[b];' +
  '[a][b]concat=n=2:v=1:a=0,split[s0][s1];' +
  '[s0]palettegen=max_colors=48:stats_mode=diff[p];' +
  '[s1][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle',
  '-loop', '0', OUT_GIF,
], 'gif preview (poster + film)');
