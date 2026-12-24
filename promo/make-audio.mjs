/* ============================================================
   轻语 AirType · Original soundtrack for the promo film
   90 BPM · D major · airy pads, soft plucks, mellow groove
   ============================================================ */
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = path.dirname(fileURLToPath(import.meta.url));
const CFG = JSON.parse(fs.readFileSync(path.join(ROOT, 'config.json'), 'utf8'));
const format = process.argv[2] || 'landscape';
const F = CFG[format];
if (!F) throw new Error('unknown format ' + format);
const SR = 44100;
const SPB = 60 / CFG.bpm;
const DUR = F.duration;
const N = Math.round(DUR * SR);
const L = new Float32Array(N), R = new Float32Array(N);
const S = F.beats.map(b => b * SPB);

/* deterministic noise */
let seed = 0x9e3779b9;
const rnd = () => { seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0; return seed / 4294967296; };
const noise = () => rnd() * 2 - 1;

const midi = m => 440 * Math.pow(2, (m - 69) / 12);
const clamp = (x, a = 0, b = 1) => Math.max(a, Math.min(b, x));
const smooth = x => x * x * (3 - 2 * x);
const TAU = Math.PI * 2;

function panGains(pan) {
  const p = clamp(pan, -1, 1) * 0.5 + 0.5;
  return [Math.cos(p * Math.PI / 2), Math.sin(p * Math.PI / 2)];
}
function write(i, l, r) { if (i >= 0 && i < N) { L[i] += l; R[i] += r; } }
function addMono(t0, dur, pan, fn) {
  const i0 = Math.round(t0 * SR), n = Math.round(dur * SR);
  const [gl, gr] = panGains(pan);
  for (let k = 0; k < n; k++) {
    const u = k / SR;
    const s = fn(u, k, n);
    const i = i0 + k;
    if (i >= 0 && i < N) { L[i] += s * gl; R[i] += s * gr; }
  }
}

/* ---------- harmony ---------- */
const CH = {
  D:    { bass: 38, pad: [50, 57, 61, 64, 66, 69], arp: [62, 66, 69, 73, 76, 78] },
  Bm:   { bass: 35, pad: [47, 54, 57, 61, 64, 66], arp: [59, 62, 66, 69, 73, 76] },
  G:    { bass: 31, pad: [43, 50, 54, 57, 59, 62], arp: [55, 59, 62, 66, 69, 71] },
  A:    { bass: 33, pad: [45, 52, 54, 57, 59, 64], arp: [57, 61, 64, 66, 69, 73] },
  Dadd: { bass: 38, pad: [38, 50, 57, 62, 64, 66, 69], arp: [62, 66, 69, 74, 76, 78] },
};
const PROG = ['D', 'Bm', 'G', 'A'];
const BAR = SPB * 4;
function chordAt(t) {
  const bar = Math.floor((t + 1e-6) / BAR);
  const barStart = bar * BAR;
  if (barStart >= S[7] - 1.0) return CH.Dadd;
  return CH[PROG[((bar % 4) + 4) % 4]];
}
function sectionAt(t) {
  for (let i = 0; i < S.length - 1; i++) if (t >= S[i] - 1e-6 && t < S[i + 1] - 1e-6) return i;
  return S.length - 2;
}

/* ---------- instruments ---------- */
function padNote(t0, dur, freq, amp, pan, attack = 0.95, release = 1.35) {
  const w = TAU * freq;
  const vib = 0.0018;
  addMono(t0, dur, pan, (u) => {
    const env = smooth(clamp(Math.min(u / attack, (dur - u) / release)));
    const trem = 0.86 + 0.14 * Math.sin(TAU * 0.17 * u + freq * 0.01);
    const v = vib * Math.sin(TAU * 0.23 * u + freq * 0.02);
    return amp * env * trem * (
      Math.sin(w * (1 + v) * u) + 0.26 * Math.sin(2 * w * u + 0.4) + 0.09 * Math.sin(3 * w * u + 1.1)
    );
  });
}
function addPadChord(t0, chord, ampMul) {
  const dur = BAR + 1.45;
  chord.pad.forEach((m, i) => {
    const f = midi(m);
    const pan = (i / (chord.pad.length - 1) - 0.5) * 1.15;
    const a = 0.020 * ampMul * (i === 0 ? 0.8 : 1);
    padNote(t0 - 0.05, dur, f * 1.0007, a * 0.60, pan, 0.95, 1.35);
    padNote(t0 - 0.05, dur, f * 0.9994, a * 0.46, -pan * 0.9, 0.95, 1.35);
    if (i === chord.pad.length - 1) padNote(t0 - 0.05, dur, f * 2, a * 0.16, pan * 0.5, 1.4, 1.5);
  });
}
function bassNote(t0, freq, amp, dur = 1.1) {
  const w = TAU * freq;
  addMono(t0, dur, 0, (u) => {
    const env = (1 - Math.exp(-u / 0.025)) * Math.exp(-u / (dur * 0.72)) * smooth(clamp((dur - u) / 0.18));
    return amp * env * (Math.sin(w * u) + 0.32 * Math.sin(2 * w * u) + 0.1 * Math.sin(3 * w * u));
  });
}
function pluck(t0, freq, amp, pan, decay = 0.34, echo = true) {
  const w = TAU * freq;
  const dur = decay * 5.2;
  addMono(t0, dur, pan, (u) => {
    const env = (1 - Math.exp(-u / 0.0035)) * Math.exp(-u / decay);
    return amp * env * (
      Math.sin(w * u) + 0.32 * Math.sin(2 * w * u) * Math.exp(-u / (decay * 0.55)) + 0.1 * Math.sin(3 * w * u) * Math.exp(-u / (decay * 0.3))
    );
  });
  if (echo) {
    pluck(t0 + SPB * 0.5, freq, amp * 0.28, -pan, decay * 0.85, false);
    pluck(t0 + SPB * 1.0, freq, amp * 0.11, pan, decay * 0.75, false);
  }
}
function bell(t0, freq, amp, pan, decay = 1.5) {
  const parts = [[1, 1, 1], [2.76, 0.22, 0.42], [5.4, 0.07, 0.22]];
  const dur = decay * 3.2;
  addMono(t0, dur, pan, (u) => {
    let s = 0;
    for (const [r, a, d] of parts) {
      const w = TAU * freq * r;
      s += a * Math.sin(w * u) * Math.exp(-u / (decay * d));
    }
    return amp * (1 - Math.exp(-u / 0.004)) * s;
  });
}
function kick(t0, amp) {
  const dur = 0.5;
  let ph = 0;
  addMono(t0, dur, 0, (u, k) => {
    const f = 46 + 120 * Math.exp(-u / 0.026);
    ph += TAU * f / SR;
    const env = Math.exp(-u / 0.145) * (1 - Math.exp(-u / 0.002));
    const click = k < 180 ? noise() * 0.08 * (1 - k / 180) : 0;
    return amp * env * Math.sin(ph) + click * amp;
  });
}
function hat(t0, amp, pan, open = false) {
  const dur = open ? 0.24 : 0.09;
  let prev = 0;
  addMono(t0, dur, pan, (u) => {
    const n = noise();
    const hp = n - prev; prev = n;
    return amp * hp * Math.exp(-u / (open ? 0.075 : 0.024)) * (1 - Math.exp(-u / 0.001));
  });
}
function clap(t0, amp, pan) {
  const dur = 0.3;
  let lp = 0;
  addMono(t0, dur, pan, (u) => {
    const n = noise();
    const hp = n - lp; lp = n;
    let env = 0;
    for (const d of [0, 0.011, 0.022]) { const x = u - d; if (x >= 0) env += Math.exp(-x / 0.012); }
    env += 0.5 * Math.exp(-u / 0.09) * (u > 0.022 ? 1 : 0);
    return amp * hp * env * 0.5;
  });
}
function riser(t0, dur, amp, panFrom, panTo) {
  const i0 = Math.round(t0 * SR), n = Math.round(dur * SR);
  let prev = 0, lp = 0;
  for (let k = 0; k < n; k++) {
    const p = k / n;
    const env = Math.pow(p, 2.6) * (1 - smooth(clamp((p - 0.94) / 0.06)));
    const x = noise();
    const hp = x - prev; prev = x;
    const hp2 = hp - lp; lp = hp;
    const s = amp * env * (hp * (0.35 + 0.65 * p) + hp2 * 0.4 * p);
    const pan = panFrom + (panTo - panFrom) * p;
    const [gl, gr] = panGains(pan);
    const i = i0 + k;
    if (i >= 0 && i < N) { L[i] += s * gl; R[i] += s * gr; }
  }
}
function boom(t0, amp) {
  const dur = 1.4;
  let ph = 0;
  addMono(t0, dur, 0, (u) => {
    const f = 42 + 55 * Math.exp(-u / 0.11);
    ph += TAU * f / SR;
    return amp * (1 - Math.exp(-u / 0.004)) * Math.exp(-u / 0.36) * Math.sin(ph);
  });
}

/* ============================================================
   ARRANGEMENT
   ============================================================ */
const totalBeats = Math.round(DUR / SPB);

/* 1 · evolving pad bed (one chord per bar, overlapping release) */
for (let bar = 0; bar * BAR < DUR - 0.15; bar++) {
  const t = bar * BAR;
  const sec = sectionAt(t + 0.01);
  const ampMul = [1.0, 1.0, 1.02, 1.0, 1.0, 1.16, 0.98, 1.04][sec];
  addPadChord(t, chordAt(t), ampMul);
}

/* 2 · sub bass, enters at the reveal */
for (let k = 0; k < totalBeats; k++) {
  const t = k * SPB;
  const sec = sectionAt(t + 0.001);
  const fadeTail = clamp((DUR - 1.6 - t) / 1.2);
  if (fadeTail <= 0) continue;
  const amp = [0.3, 0.4, 0.54, 0.78, 0.78, 0.74, 0.6, 0.82][sec] * 0.17 * fadeTail;
  const root = chordAt(t).bass;
  bassNote(t, midi(root + 12), amp, SPB * 1.75);
  // occasional octave lift for movement
  if (sec !== 5 && k % 4 === 3) bassNote(t + SPB * 0.5, midi(root + 24), amp * 0.3, SPB * 0.8);
}

/* 3 · drums + percussion */
const KICK_AMP = [0.16, 0.13, 0.3, 0.52, 0.52, 0.24, 0.36, 0.54];
const CLAP_AMP = [0, 0, 0, 0.082, 0.082, 0, 0.075, 0.09];
for (let k = 0; k < totalBeats; k++) {
  const t = k * SPB;
  const sec = sectionAt(t + 0.001);
  const tailOK = t < DUR - 1.9;
  const halfTime = (sec === 1 || sec === 5) && k % 2 === 1;
  if (tailOK && KICK_AMP[sec] > 0 && !halfTime) kick(t, KICK_AMP[sec]);
  if (tailOK && CLAP_AMP[sec] > 0 && (k % 4 === 1 || k % 4 === 3) && sec !== 2) clap(t, CLAP_AMP[sec], k % 4 === 1 ? -0.18 : 0.18);

  // offbeat hats
  if (tailOK && [0, 2, 3, 4, 5, 6, 7].includes(sec)) {
    hat(t + SPB * 0.5, [0.014, 0, 0.032, 0.04, 0.04, 0.02, 0.034, 0.04][sec], k % 2 ? 0.24 : -0.2);
    if ([3, 4].includes(sec)) {
      hat(t + SPB * 0.25, 0.012, -0.3);
      hat(t + SPB * 0.75, 0.014, 0.3);
    }
  }
  // soft heartbeat in the reveal
  if (sec === 1 && k % 2 === 0) hat(t + SPB * 0.5, 0.016, 0.2);
}

/* 4 · arpeggio / plucks, delayed and panned */
const PAT8 = [0, 2, 1, 3, 2, 4, 3, 2];
const PAT16 = [0, -1, 2, 1, 3, -1, 2, 4, 3, 2, 4, 3, 5, -1, 4, 2];
const ARP_AMP = [0, 0.036, 0.044, 0.045, 0.045, 0.05, 0.048, 0.048];
for (let k = 0; k < totalBeats; k++) {
  const tBeat = k * SPB;
  const sec = sectionAt(tBeat + 0.001);
  if (sec === 0) continue;
  if (tBeat > DUR - 1.5) continue;
  const ch = chordAt(tBeat);
  if ([3, 4].includes(sec)) {
    for (let s = 0; s < 4; s++) {
      const t = tBeat + s * SPB / 4;
      if (t > DUR - 1.5) continue;
      const idx = PAT16[(k * 4 + s) % 16];
      if (idx < 0) continue;
      const m = ch.arp[idx];
      const accent = (s === 0 ? 1 : s === 2 ? 0.82 : 0.62);
      pluck(t, midi(m + 12), ARP_AMP[sec] * accent, (s % 2 ? 0.38 : -0.38));
    }
  } else if (sec === 5) {
    // sparse glassy notes in the privacy section
    for (let s = 0; s < 2; s++) {
      const t = tBeat + s * SPB / 2;
      if (t > DUR - 1.5) continue;
      if (s === 1 && k % 2 === 1) continue;
      const idx = PAT8[(k * 2 + s) % 8];
      pluck(t, midi(ch.arp[idx] + 12), ARP_AMP[5] * (s ? 0.6 : 1), (s ? 0.3 : -0.3), 0.55);
    }
  } else {
    for (let s = 0; s < 2; s++) {
      const t = tBeat + s * SPB / 2;
      if (t > DUR - 1.5) continue;
      const idx = PAT8[(k * 2 + s) % 8];
      const accent = s === 0 ? 1 : 0.72;
      pluck(t, midi(ch.arp[idx] + 12), ARP_AMP[sec] * accent, (s ? 0.36 : -0.36));
    }
  }
}

/* 5 · chimes, risers and scene impacts */
for (let i = 1; i < S.length; i++) {
  const st = S[i];
  const ch = chordAt(st + 0.01);
  // riser 2 beats before each scene boundary
  riser(st - SPB * 2, SPB * 2, [0, 0.05, 0.055, 0.07, 0.055, 0.048, 0.06, 0.078][i], i % 2 ? -0.5 : 0.5, i % 2 ? 0.2 : -0.2);
  // low impact
  const bAmp = [0, 0.24, 0.3, 0.42, 0.32, 0.26, 0.34, 0.44][i];
  boom(st, bAmp);
  // soft noise thump
  riser(st, 0.35, 0.04, 0, 0);
  // bell bloom
  const bAmp2 = [0, 0.045, 0.052, 0.065, 0.052, 0.05, 0.058, 0.072][i];
  bell(st, midi(ch.arp[3]), bAmp2, -0.28, 1.7);
  bell(st + 0.055, midi(ch.arp[5]), bAmp2 * 0.72, 0.28, 1.5);
  if (i === 3 || i === 7) bell(st, midi(ch.arp[1] - 12), bAmp2 * 0.5, 0, 2.0);
  // extra sparkle halfway through longer scenes
  if ([3, 4, 6, 7].includes(i)) {
    bell(st + SPB * 4, midi(ch.arp[4] + 12), 0.026, 0.35, 1.1);
    bell(st + SPB * 6, midi(ch.arp[2] + 12), 0.022, -0.35, 1.0);
  }
}
/* opening sparkle in the hook */
bell(0.66, midi(81), 0.042, -0.25, 1.8);
bell(1.66, midi(86), 0.03, 0.3, 1.5);
bell(2.66, midi(78), 0.036, -0.1, 1.6);
/* tiny transition accent at 2 beats before reveal */
riser(S[1] - SPB * 2, SPB * 2, 0.05, 0.4, -0.3);

/* 6 · gentle hi shimmer in finale */
for (let k = 0; k < 4; k++) {
  bell(S[7] + 0.33 + k * SPB * 2, midi([74, 78, 81, 86][k]), 0.024 - k * 0.002, k % 2 ? 0.35 : -0.35, 2.0);
}

/* ============================================================
   MASTER
   ============================================================ */
const fadeInN = Math.round(0.22 * SR);
const fadeOutStart = Math.round((DUR - 1.7) * SR);
for (let i = 0; i < N; i++) {
  let g = 1;
  if (i < fadeInN) g *= smooth(i / fadeInN);
  if (i > fadeOutStart) g *= Math.pow(smooth(clamp((N - 1 - i) / (N - 1 - fadeOutStart))), 1.15);
  // gentle bus saturation
  L[i] = Math.tanh(L[i] * 1.12) * g;
  R[i] = Math.tanh(R[i] * 1.12) * g;
}
let peak = 0;
for (let i = 0; i < N; i++) peak = Math.max(peak, Math.abs(L[i]), Math.abs(R[i]));
const norm = 0.9 / (peak || 1);
let rms = 0;
for (let i = 0; i < N; i++) { L[i] *= norm; R[i] *= norm; rms += L[i] * L[i] + R[i] * R[i]; }
rms = Math.sqrt(rms / (2 * N));

/* WAV (16-bit stereo) */
const out = path.resolve(ROOT, F.audio);
fs.mkdirSync(path.dirname(out), { recursive: true });
const dataSize = N * 4;
const buf = Buffer.alloc(44 + dataSize);
buf.write('RIFF', 0); buf.writeUInt32LE(36 + dataSize, 4); buf.write('WAVE', 8);
buf.write('fmt ', 12); buf.writeUInt32LE(16, 16); buf.writeUInt16LE(1, 20); buf.writeUInt16LE(2, 22);
buf.writeUInt32LE(SR, 24); buf.writeUInt32LE(SR * 4, 28); buf.writeUInt16LE(4, 32); buf.writeUInt16LE(16, 34);
buf.write('data', 36); buf.writeUInt32LE(dataSize, 40);
let o = 44;
for (let i = 0; i < N; i++) {
  buf.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(L[i] * 32767))), o); o += 2;
  buf.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(R[i] * 32767))), o); o += 2;
}
fs.writeFileSync(out, buf);
console.log(`${format}: ${DUR}s, peak ${(20 * Math.log10(0.9)).toFixed(2)} dBFS → ${path.relative(ROOT, out)} (${(buf.length / 1048576).toFixed(1)} MB)`);
