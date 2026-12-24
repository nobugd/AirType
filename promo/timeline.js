/* ============================================================
   轻语 AirType · Promo film timeline (deterministic, frame-seekable)
   ============================================================ */
(() => {
  'use strict';

  const BEATS = {
    landscape: [0, 7, 14, 21, 34, 43, 50, 57, 66],
    portrait:  [0, 6, 13, 20, 31, 39, 46, 53, 60],
  };
  const BEAT = 2 / 3;
  const FPS = 30;
  const format = new URLSearchParams(location.search).get('format') === 'portrait' ? 'portrait' : 'landscape';
  const IS_P = format === 'portrait';
  const COVER = new URLSearchParams(location.search).get('cover') === '1';
  const S = BEATS[format].map(b => b * BEAT);
  const DUR = S[S.length - 1];

  const DEMO_TEXT = '帮我把明天的日程整理成一份清单，重要的事放最前面。';
  const S3_TEXT = '明早九点，把周报发给客户。';
  const S5A_TEXT = '好的，收到。\n周报 18:00 前发您。';
  const S5B_TEXT = '周五下午三点，同步项目进展。';

  const stage = document.getElementById('stage');
  stage.classList.toggle('portrait', IS_P);
  stage.classList.toggle('landscape', !IS_P);

  const $ = id => document.getElementById(id);
  const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];

  /* ---------- math ---------- */
  const clamp = (x, a = 0, b = 1) => Math.max(a, Math.min(b, x));
  const P = (t, a, b) => clamp((t - a) / (b - a));
  const lerp = (a, b, p) => a + (b - a) * p;
  const easeOut = x => 1 - Math.pow(1 - x, 3);
  const easeOutQuint = x => 1 - Math.pow(1 - x, 5);
  const smooth = x => x * x * (3 - 2 * x);
  const easeInOut = x => x < 0.5 ? 4 * x * x * x : 1 - Math.pow(-2 * x + 2, 3) / 2;
  const back = x => { const c1 = 1.70158, c3 = c1 + 1; return 1 + c3 * Math.pow(x - 1, 3) + c1 * Math.pow(x - 1, 2); };
  const blink = u => (Math.sin(u * 6.6) > -0.15 ? 1 : 0.08);
  const typed = (text, t, start, dur) => {
    const p = clamp((t - start) / dur);
    if (p <= 0) return 0;
    if (p >= 1) return text.length;
    return Math.floor(text.length * p + 0.0001);
  };

  /* ---------- DOM helpers ---------- */
  function setText(el, text) {
    if (el && el._txt !== text) { el.textContent = text; el._txt = text; }
  }
  function put(el, { o = 1, x = 0, y = 0, s = 1, r = 0, b = 0 } = {}) {
    if (!el) return;
    el.style.opacity = o.toFixed(3);
    el.style.transform = `translate3d(${x.toFixed(2)}px,${y.toFixed(2)}px,0) rotate(${r.toFixed(2)}deg) scale(${s.toFixed(4)})`;
    if (b > 0.01) el.style.filter = `blur(${b.toFixed(2)}px)`;
    else if (el.style.filter) el.style.filter = '';
  }
  function putCenter(el, { o = 1, x = 0, y = 0, s = 1 } = {}) {
    if (!el) return;
    el.style.opacity = o.toFixed(3);
    el.style.transform = `translate(-50%,-50%) translate3d(${x.toFixed(2)}px,${y.toFixed(2)}px,0) scale(${s.toFixed(4)})`;
  }
  function riseMask(el, p) {
    if (!el) return;
    el.style.transform = `translate3d(0,${((1 - p) * 112).toFixed(2)}%,0)`;
  }

  /* ---------- waves ---------- */
  let waves = [];
  const WAVE_COUNTS = { hook: 26, chip: 11, step: 12, live: 18, mode: 13, end: 12 };
  function initWaves() {
    $$('[data-wave]').forEach(w => {
      const n = WAVE_COUNTS[w.dataset.wave] || 12;
      for (let i = 0; i < n; i++) {
        const bar = document.createElement('i');
        bar.style.transform = 'scaleY(.22)';
        w.appendChild(bar);
      }
    });
    waves = $$('[data-wave]').map(w => ({ name: w.dataset.wave, bars: [...w.children] }));
  }
  function wave(name, u, amp, speed, seed = 0, floor = 0.2) {
    for (const w of waves) {
      if (w.name !== name) continue;
      const n = w.bars.length;
      for (let i = 0; i < n; i++) {
        const env = 0.55 + 0.45 * Math.pow(Math.abs(Math.sin(u * speed * 0.43 + i * 0.23 + seed)), 0.8);
        let v = floor + (1 - floor) * amp * Math.pow(Math.abs(Math.sin(u * speed + i * 0.71 + seed + Math.sin(i * 1.3 + seed) * 0.8)), 1.15) * env;
        v = clamp(v, 0.12, 1);
        w.bars[i].style.transform = `scaleY(${v.toFixed(3)})`;
      }
    }
  }

  /* ---------- scene visibility ---------- */
  const sceneEls = $$('.scene');
  function updateScenes(t) {
    if (COVER) {
      for (let i = 0; i < sceneEls.length; i++) {
        const el = sceneEls[i];
        el.style.visibility = i === 0 ? 'visible' : 'hidden';
        el.style.opacity = i === 0 ? '1' : '0';
        el.style.zIndex = i === 0 ? '1' : '0';
      }
      return;
    }
    for (let i = 0; i < sceneEls.length; i++) {
      const el = sceneEls[i];
      const st = S[i];
      const en = i === sceneEls.length - 1 ? DUR : S[i + 1];
      let vis = false, op = 1;
      if (i === 0) {
        vis = t <= en + 0.1;
        op = 1 - easeInOut(P(t, en - 0.22, en + 0.08));
      } else if (i === sceneEls.length - 1) {
        vis = t >= st - 0.24;
        op = easeInOut(P(t, st - 0.22, st + 0.08));
      } else {
        vis = t >= st - 0.24 && t <= en + 0.1;
        op = t < st ? easeInOut(P(t, st - 0.22, st + 0.08)) : 1 - easeInOut(P(t, en - 0.22, en + 0.08));
      }
      el.style.visibility = vis ? 'visible' : 'hidden';
      el.style.opacity = op.toFixed(3);
      el.style.zIndex = vis ? String(i + 1) : '0';
    }
  }

  /* ---------- cached nodes ---------- */
  let keycaps = [], proofItems = [], petCards = [], petFeats = [], proofSpans = [];
  let net = null;

  function computeNet() {
    const vis = document.querySelector('.s6-visual');
    const hub = $('s6Hub'), phone = document.querySelector('.net-node.n-phone'), pc = document.querySelector('.net-node.n-pc');
    if (!vis || !hub || !phone || !pc) return;
    net = {
      phone: { x: phone.offsetLeft + phone.offsetWidth / 2, y: phone.offsetTop + phone.offsetHeight / 2 },
      pc: { x: pc.offsetLeft + pc.offsetWidth / 2, y: pc.offsetTop + pc.offsetHeight / 2 },
      hub: { x: hub.offsetLeft, y: hub.offsetTop, w: hub.offsetWidth, h: hub.offsetHeight },
    };
  }

  /* ============================================================
     SCENE 1 · HOOK
     ============================================================ */
  function scene1(t) {
    const u = t;
    const k = $('s1Kicker');
    const pk = easeOut(P(u, 0.1, 0.62));
    put(k, { o: pk, y: (1 - pk) * 16 });

    riseMask($('s1L1'), easeOut(P(u, 0.22, 0.95)));
    riseMask($('s1L2'), easeOut(P(u, 0.38, 1.12)));

    const ps = easeOut(P(u, 0.82, 1.32));
    put($('s1Sub'), { o: ps, y: (1 - ps) * 18 });

    const ph = easeOut(P(u, 2.5, 3.02));
    put($('s1Hint'), { o: ph, y: (1 - ph) * 14 + Math.sin(u * 2) * 2 });

    const pt = easeOut(P(u, 2.72, 3.28));
    put($('s1Tag'), { o: pt, y: (1 - pt) * 16 });

    keycaps.forEach((el, i) => {
      const p = easeOut(P(u, 0.86 + i * 0.08, 1.46 + i * 0.08));
      const drift = Math.sin(u * 1.25 + i * 1.7) * 5;
      const dx = Math.sin(u * 0.72 + i * 2.1) * 5;
      put(el, { o: p, x: dx, y: (1 - p) * 28 + drift, r: Math.sin(u * 0.9 + i) * 2 - (i % 2 ? 3.5 : -3.5) });
    });

    const pp = easeOut(P(u, 0.12, 1.05));
    put($('s1Phone'), { o: pp, x: (1 - pp) * 220, y: Math.sin(u * 1.25) * 9 });

    const wAmp = P(u, 0.45, 1.15) * (1 - 0.2 * P(u, 4.3, 4.6));
    wave('hook', u, wAmp, 4.4, 0.3, 0.18);

    const a1 = (u * 0.72) % 1, a2 = (u * 0.72 + 0.5) % 1;
    const r1 = document.querySelector('.orb-ring.r1'), r2 = document.querySelector('.orb-ring.r2');
    if (r1) { r1.style.transform = `scale(${(1 + a1 * 0.5).toFixed(3)})`; r1.style.opacity = ((1 - a1) * 0.55 * wAmp).toFixed(3); }
    if (r2) { r2.style.transform = `scale(${(1 + a2 * 0.5).toFixed(3)})`; r2.style.opacity = ((1 - a2) * 0.4 * wAmp).toFixed(3); }

    const n = typed(DEMO_TEXT, u, 1.32, COVER ? (IS_P ? 2.45 : 3.0) : 3.0);
    setText($('hookPhoneText'), DEMO_TEXT.slice(0, n));
    const caret = $('hookPhoneText').nextElementSibling;
    caret.style.opacity = u < 1.32 ? '0' : (n < DEMO_TEXT.length ? '1' : blink(u).toFixed(2));
  }

  /* ============================================================
     SCENE 2 · REVEAL
     ============================================================ */
  let ribbonPaths = [];
  function scene2(t) {
    const u = t - S[1];

    const pBrand = P(u, 0.06, 0.62);
    put($('s2Brand'), { o: easeOut(P(u, 0.04, 0.46)), y: (1 - easeOut(pBrand)) * 24, s: lerp(0.86, 1, back(pBrand)) });

    const pk = easeOut(P(u, 0.32, 0.82));
    put($('s2Kicker'), { o: pk, y: (1 - pk) * 14 });

    riseMask($('s2L1'), easeOut(P(u, 0.42, 1.0)));
    riseMask($('s2L2'), easeOut(P(u, 0.56, 1.14)));

    const psub = easeOut(P(u, 0.92, 1.45));
    put($('s2Sub'), { o: psub, y: (1 - psub) * 18 });

    [...$('s2Chips').children].forEach((el, i) => {
      const p = easeOut(P(u, 1.12 + i * 0.09, 1.62 + i * 0.09));
      put(el, { o: p, y: (1 - p) * 18 });
    });

    const floats = [
      [$('s2f1'), 0.88, 0],
      [$('s2f3'), 1.04, 1.6],
      [$('s2f2'), 1.18, 3.1],
    ];
    floats.forEach(([el, st, ph]) => {
      const p = easeOut(P(u, st, st + 0.6));
      put(el, { o: p, x: Math.sin(u * 0.78 + ph * 2) * 5, y: (1 - p) * 26 + Math.sin(u * 1.12 + ph) * 7 });
    });

    const wm = $('s2Watermark');
    const pwm = easeOut(P(u, 0.12, 0.95));
    wm.style.opacity = (pwm * 0.95).toFixed(3);
    wm.style.transform = `translate(-50%,-50%) scale(${lerp(1.06, 1, pwm).toFixed(4)})`;

    ribbonPaths.forEach((path, i) => {
      const p = easeOut(P(u, 0.02 + i * 0.12, 1.45 + i * 0.16));
      path.style.strokeDashoffset = (1 - p).toFixed(4);
      path.style.opacity = p.toFixed(3);
    });

    wave('chip', u, P(u, 0.85, 1.15), 3.9, 1.1, 0.22);
  }

  /* ============================================================
     SCENE 3 · STEPS
     ============================================================ */
  function scene3(t) {
    const u = t - S[2];

    const pk = easeOut(P(u, 0.04, 0.5));
    put($('s3Kicker'), { o: pk, y: (1 - pk) * 12 });
    riseMask($('s3Title'), easeOut(P(u, 0.08, 0.86)));
    const pn = easeOut(P(u, 0.32, 0.8));
    put($('s3Note'), { o: pn, y: (1 - pn) * 12 });

    const steps = [$('step1'), $('step2'), $('step3')];
    const wins = [[0.95, 2.0], [1.95, 3.05], [3.0, 4.35]];
    steps.forEach((el, i) => {
      const pe = easeOut(P(u, 0.22 + i * 0.13, 0.86 + i * 0.13));
      const hi = smooth(P(u, wins[i][0], wins[i][0] + 0.28)) * (1 - smooth(P(u, wins[i][1] - 0.28, wins[i][1])));
      put(el, { o: pe, y: (1 - pe) * 64 - hi * 6 });
      el.style.borderColor = `rgba(18,104,255,${(0.02 + hi * 0.62).toFixed(3)})`;
      el.style.boxShadow = `0 ${(26 + hi * 10).toFixed(1)}px ${(64 + hi * 18).toFixed(1)}px rgba(22,74,170,${(0.08 + hi * 0.13).toFixed(3)}),0 0 0 1px rgba(10,40,100,.04)`;
    });

    $('s3Rail').style.width = (easeInOut(P(u, 0.8, 4.15)) * 100).toFixed(2) + '%';

    /* step 2 : scan */
    const sp = P(u, 1.92, 3.0);
    const scan = $('s3Scan');
    scan.style.top = (7 + 84 * (0.5 - 0.5 * Math.cos(sp * Math.PI * 2))).toFixed(2) + '%';
    scan.style.opacity = (P(u, 1.9, 2.05) * (1 - P(u, 2.94, 3.12))).toFixed(3);
    const qrOk = $('s3QrOk');
    const qok = P(u, 2.84, 3.22);
    qrOk.style.opacity = easeOut(P(u, 2.84, 3.12)).toFixed(3);
    qrOk.style.transform = `translateX(-50%) translateY(${((1 - easeOut(qok)) * 10).toFixed(2)}px) scale(${lerp(0.8, 1, back(qok)).toFixed(3)})`;

    /* step 3 : dictate -> cursor */
    const n = typed(S3_TEXT, u, 2.9, 1.0);
    const nc = typed(S3_TEXT, u, 3.02, 1.0);
    setText($('s3Type'), S3_TEXT.slice(0, n));
    setText($('s3PcType'), S3_TEXT.slice(0, nc));
    const pcCaret = $('s3PcType').nextElementSibling;
    pcCaret.style.opacity = u < 2.9 ? '0' : (nc < S3_TEXT.length ? '1' : blink(u).toFixed(2));
    const ok3 = easeOut(P(u, 4.02, 4.25));
    put($('s3Ok'), { o: ok3, y: (1 - ok3) * 6 });
    wave('step', u, P(u, 2.78, 3.04) * (1 - P(u, 4.12, 4.38)), 5.0, 0.7, 0.18);
  }

  /* ============================================================
     SCENE 4 · LIVE DEMO
     ============================================================ */
  let bridgePackets = [], thinkDots = [];
  function scene4(t) {
    const u = t - S[3];

    const pk = easeOut(P(u, 0.04, 0.5));
    put($('s4Kicker'), { o: pk, y: (1 - pk) * 12 });
    riseMask($('s4Title'), easeOut(P(u, 0.08, 0.88)));
    const psub = easeOut(P(u, 0.4, 0.95));
    put($('s4Sub'), { o: psub, y: (1 - psub) * 14 });

    const ppill = P(u, 0.5, 0.96);
    put($('s4Pill'), { o: easeOut(P(u, 0.48, 0.85)), y: (1 - easeOut(ppill)) * 14, s: lerp(0.9, 1, back(ppill)) });
    setText($('s4Timer'), '00:0' + Math.floor(clamp(u, 0, 8.9)));

    const pph = easeOut(P(u, 0.2, 1.0));
    put($('s4Phone'), { o: pph, x: (1 - pph) * -70, y: Math.sin(u * 1.25) * 7 });
    const ppc = easeOut(P(u, 0.3, 1.1));
    put($('s4Pc'), { o: ppc, x: (1 - ppc) * 80, y: Math.sin(u * 1.2 + 1) * 5 });

    const pbr = easeOut(P(u, 0.78, 1.25));
    put($('s4Bridge'), { o: pbr, y: (1 - pbr) * 16 });
    bridgePackets.forEach((el, i) => {
      const pos = ((u * 0.52 + i / 3) % 1);
      el.style.left = (pos * 100).toFixed(2) + '%';
      el.style.opacity = (Math.sin(Math.PI * pos) * pbr).toFixed(3);
    });
    const bwBars = $$('.bridge-wave i');
    bwBars.forEach((el, i) => {
      const v = 0.25 + 0.75 * Math.abs(Math.sin(u * 4.5 + i * 0.8));
      el.style.transform = `scaleY(${v.toFixed(3)})`;
    });

    const sentAt = 4.95;
    const sentP = easeOut(P(u, sentAt, sentAt + 0.45));
    const nP = typed(DEMO_TEXT, u, 1.0, 3.25);
    const nC = typed(DEMO_TEXT, u, 1.12, 3.25);
    setText($('livePhoneText'), u < sentAt ? DEMO_TEXT.slice(0, nP) : '');
    setText($('livePcText'), u < sentAt ? DEMO_TEXT.slice(0, nC) : '');

    const phCaret = $('livePhoneText').nextElementSibling;
    phCaret.style.opacity = (u < 1.0 || u > sentAt) ? '0' : (nP < DEMO_TEXT.length ? '1' : blink(u).toFixed(2));
    const pcCaret = $('livePcText').nextElementSibling;
    pcCaret.style.opacity = (u < 1.12 || u > sentAt) ? '0' : (nC < DEMO_TEXT.length ? '1' : blink(u + 0.2).toFixed(2));

    const ld = $('liveDone');
    ld.style.opacity = sentP.toFixed(3);
    ld.style.transform = `scale(${lerp(0.94, 1, sentP).toFixed(4)})`;

    const ubp = easeOut(P(u, sentAt + 0.08, sentAt + 0.52));
    put($('s4Sent'), { o: ubp, y: (1 - ubp) * 18 });
    const aip = easeOut(P(u, sentAt + 0.45, sentAt + 0.85));
    put($('s4Ai'), { o: aip, y: (1 - aip) * 12 });

    const d1 = 0.5 + 0.5 * Math.sin(u * 6.2);
    thinkDots.forEach((el, i) => {
      const ph = u * 6.2 - i * 0.95;
      el.style.opacity = (0.25 + 0.75 * (0.5 + 0.5 * Math.sin(ph))).toFixed(3);
      el.style.transform = `translateY(${(-2.6 * Math.sin(ph)).toFixed(2)}px)`;
    });

    const ppress = Math.sin(Math.PI * P(u, sentAt - 0.12, sentAt + 0.3));
    put($('s4EnterHint'), { s: 1 + ppress * 0.09 });
    put($('s4SendBtn'), { s: 1 + ppress * 0.08 });

    const rowLabel = $('s4Phone').querySelector('.ph-voice-row span:last-child');
    setText(rowLabel, '手机键盘语音输入');

    wave('live', u, P(u, 0.85, 1.15) * (1 - P(u, sentAt - 0.22, sentAt + 0.18)), 4.8, 1.4, 0.18);
  }

  /* ============================================================
     SCENE 5 · MODES
     ============================================================ */
  function cardGlow(el, hi) {
    el.style.borderColor = `rgba(18,104,255,${(0.02 + hi * 0.55).toFixed(3)})`;
    el.style.boxShadow = `0 ${(28 + hi * 10).toFixed(1)}px ${(70 + hi * 20).toFixed(1)}px rgba(22,74,170,${(0.09 + hi * 0.12).toFixed(3)}),0 0 0 1px rgba(10,40,100,.04)`;
  }
  function scene5(t) {
    const u = t - S[4];

    const pk = easeOut(P(u, 0.04, 0.5));
    put($('s5Kicker'), { o: pk, y: (1 - pk) * 12 });
    riseMask($('s5Title'), easeOut(P(u, 0.08, 0.86)));
    const psw = easeOut(P(u, 0.24, 0.72));
    put($('s5Switch'), { o: psw, y: (1 - psw) * 14 });

    const sw = $('s5Switch').children;
    const bOn = u >= 1.55;
    sw[0].classList.toggle('on', !bOn);
    sw[1].classList.toggle('on', bOn);

    const A = $('modeA'), B = $('modeB');
    const peA = easeOut(P(u, 0.2, 0.86));
    const peB = easeOut(P(u, 0.38, 1.04));
    const hiA = smooth(P(u, 0.8, 1.05)) * (1 - smooth(P(u, 1.9, 2.15)));
    const hiB = smooth(P(u, 2.35, 2.6)) * (1 - smooth(P(u, 4.35, 4.6)));
    put(A, { o: peA, y: (1 - peA) * 62 - hiA * 6 });
    put(B, { o: peB, y: (1 - peB) * 62 - hiB * 6 });
    cardGlow(A, hiA); cardGlow(B, hiB);

    /* card A : click to send */
    const pSend = Math.sin(Math.PI * P(u, 1.02, 1.4));
    put($('s5aSend'), { s: 1 + pSend * 0.075 });
    const nA = typed(S5A_TEXT, u, 1.35, 0.95);
    setText($('s5aPcText'), S5A_TEXT.slice(0, nA));
    const vaCaret = $('s5aPcText').nextElementSibling;
    vaCaret.style.opacity = u < 1.3 ? '0' : (nA < S5A_TEXT.length ? '1' : blink(u).toFixed(2));
    const dot = $('s5aArrow').querySelector('.va-dot');
    dot.style.transform = `scale(${(1 + 0.55 * Math.sin(Math.PI * P(u, 1.06, 1.62))).toFixed(3)})`;
    dot.style.opacity = easeOut(P(u, 0.96, 1.2)).toFixed(3);
    const sentA = easeOut(P(u, 2.34, 2.66));
    put($('s5aSent'), { o: sentA, y: (1 - sentA) * 6 });
    put($('s5aPhoneText'), { s: 1 + 0.018 * pSend });

    /* card B : live sync */
    const nBp = typed(S5B_TEXT, u, 2.5, 1.9);
    const nBc = typed(S5B_TEXT, u, 2.64, 1.9);
    setText($('s5bPhoneText'), S5B_TEXT.slice(0, nBp));
    setText($('s5bPcText'), S5B_TEXT.slice(0, nBc));
    const vbCaret = $('s5bPhoneText').nextElementSibling;
    vbCaret.style.opacity = u < 2.5 ? '0' : (nBp < S5B_TEXT.length ? '1' : blink(u).toFixed(2));
    const vbPcCaret = $('s5bPcText').nextElementSibling;
    vbPcCaret.style.opacity = u < 2.64 ? '0' : (nBc < S5B_TEXT.length ? '1' : blink(u + 0.2).toFixed(2));
    const safeP = easeOut(P(u, 4.78, 5.08));
    put($('s5bSafe'), { o: safeP, y: (1 - safeP) * 8 });
    wave('mode', u, P(u, 2.42, 2.68) * (1 - P(u, 4.48, 4.78)), 5.0, 0.9, 0.2);
  }

  /* ============================================================
     SCENE 6 · PRIVACY
     ============================================================ */
  let netPaths = [], netPulses = [], netPackets = [], netOrbits = [];
  function scene6(t) {
    const u = t - S[5];

    const pk = easeOut(P(u, 0.04, 0.5));
    put($('s6Kicker'), { o: pk, y: (1 - pk) * 12 });
    riseMask($('s6L1'), easeOut(P(u, 0.1, 0.8)));
    riseMask($('s6L2'), easeOut(P(u, 0.24, 0.98)));
    const pl = easeOut(P(u, 0.55, 1.08));
    put($('s6Lead'), { o: pl, y: (1 - pl) * 16 });
    proofItems.forEach((el, i) => {
      const p = easeOut(P(u, 0.82 + i * 0.12, 1.34 + i * 0.12));
      put(el, { o: p, x: (1 - p) * -24 });
    });
    const pf = easeOut(P(u, 1.35, 1.8));
    put($('s6Foot'), { o: pf, y: (1 - pf) * 8 });

    /* orbits */
    netOrbits.forEach((el, i) => {
      const p = easeOut(P(u, 0.3 + i * 0.08, 1.05 + i * 0.1));
      const sc = (1 + 0.035 * Math.sin(u * 1.15 + i * 1.4)) * lerp(0.86, 1, p);
      el.style.opacity = (p * (0.95 - i * 0.14)).toFixed(3);
      el.style.transform = `translate(-50%,-50%) scale(${sc.toFixed(4)})`;
    });

    /* hub */
    const ph = P(u, 0.24, 1.0);
    putCenter($('s6Hub'), {
      o: easeOut(P(u, 0.24, 0.7)),
      y: (1 - easeOut(ph)) * 26,
      s: lerp(0.8, 1, back(ph)) + 0.022 * Math.sin(u * 1.9),
    });

    /* nodes */
    const pp = easeOut(P(u, 0.55, 1.12));
    put($('s6Phone'), { o: pp, y: (1 - pp) * 24 + Math.sin(u * 1.4) * 4 });
    const pc = easeOut(P(u, 0.7, 1.27));
    put($('s6Pc'), { o: pc, y: (1 - pc) * 24 + Math.sin(u * 1.4 + 1.6) * 4 });
    const pcl = easeOut(P(u, 1.0, 1.45));
    put($('s6Cloud'), { o: pcl, y: (1 - pcl) * 14 + Math.sin(u * 2.6) * 3, s: 1 + 0.035 * Math.sin(u * 3.1) });

    /* dashed paths + pulses */
    netPaths.forEach((el, i) => {
      const dashed = el.classList.contains('dashed');
      el.style.strokeDashoffset = ((dashed ? 1 : -1) * u * (dashed ? 11 : 28)).toFixed(2);
    });
    netPulses.forEach((el, i) => {
      el.style.opacity = (0.35 + 0.65 * (0.5 + 0.5 * Math.sin(u * 3.2 + i * 1.5))).toFixed(3);
    });

    /* packets : phone -> hub -> pc */
    if (net) {
      const { phone, pc: pcN, hub } = net;
      const hxL = hub.x - hub.w / 2 - 10, hxR = hub.x + hub.w / 2 + 10;
      netPackets.forEach((el, i) => {
        const a = ((u * 0.42 + i / 3) % 1 + 1) % 1;
        let x, y, op;
        if (a < 0.52) {
          const p = smooth(a / 0.52);
          x = lerp(phone.x, hxL, p);
          y = lerp(phone.y, hub.y, p) + Math.sin(Math.PI * p) * 14;
          op = Math.sin(Math.PI * p);
        } else {
          const p = smooth((a - 0.52) / 0.48);
          x = lerp(hxR, pcN.x, p);
          y = lerp(hub.y, pcN.y, p) + Math.sin(Math.PI * p) * 12;
          op = Math.sin(Math.PI * p);
        }
        el.style.opacity = (op * easeOut(P(u, 0.7, 1.05)) * 0.95).toFixed(3);
        el.style.transform = `translate3d(${(x - 6).toFixed(2)}px,${(y - 6).toFixed(2)}px,0)`;
      });
    }
  }

  /* ============================================================
     SCENE 7 · PETS
     ============================================================ */
  function scene7(t) {
    const u = t - S[6];

    const pk = easeOut(P(u, 0.04, 0.5));
    put($('s7Kicker'), { o: pk, y: (1 - pk) * 12 });
    riseMask($('s7Title'), easeOut(P(u, 0.08, 0.86)));
    const psub = easeOut(P(u, 0.36, 0.88));
    put($('s7Sub'), { o: psub, y: (1 - psub) * 16 });

    petCards.forEach((el, i) => {
      const st = 0.26 + i * 0.085;
      const p = easeOut(P(u, st, st + 0.72));
      let y = (1 - p) * 82 + Math.sin(u * 1.45 + i * 0.9) * 4.5 * p;
      let s = 1;
      if (i === 3) {
        const hop = Math.sin(Math.PI * P(u, 2.0, 2.62));
        y -= 22 * hop;
        s = 1 + 0.026 * hop;
      }
      put(el, { o: p, y, s });
    });

    const hp = P(u, 2.14, 2.72);
    put($('petHeart'), { o: easeOut(P(u, 2.14, 2.42)), y: -(1 - easeOut(hp)) * 18 - Math.sin(u * 2.2) * 3, s: lerp(0.3, 1, back(hp)) });

    /* portrait hero cat */
    const hero = $('s7Hero');
    if (hero) {
      const phero = easeOut(P(u, 0.55, 1.25));
      put(hero, { o: phero, y: (1 - phero) * 28 });
      const cat = hero.querySelector('.hero-cat');
      if (cat) cat.style.transform = `translate3d(0,${(Math.sin(u * 1.35) * 7).toFixed(2)}px,0) rotate(${(Math.sin(u * 0.9) * 1.5).toFixed(2)}deg)`;
      const bubble = $('s7Bubble');
      if (bubble) {
        const pb = P(u, 1.72, 2.14);
        bubble.style.opacity = easeOut(P(u, 1.7, 1.96)).toFixed(3);
        bubble.style.transform = `translate3d(0,${((1 - easeOut(pb)) * 12 + Math.sin(u * 1.8) * 3).toFixed(2)}px,0) scale(${lerp(0.7, 1, back(pb)).toFixed(3)})`;
      }
      $$('.s7-spark', hero).forEach((el, i) => {
        el.style.opacity = (P(u, 1.2 + i * 0.2, 1.7 + i * 0.2) * (0.38 + 0.62 * (0.5 + 0.5 * Math.sin(u * 2.6 + i * 1.7)))).toFixed(3);
        el.style.transform = `translate3d(0,${(Math.sin(u * 1.8 + i) * 5).toFixed(2)}px,0) scale(${(0.85 + 0.2 * Math.sin(u * 2.2 + i * 1.3)).toFixed(3)})`;
      });
    }

    petFeats.forEach((el, i) => {
      const p = easeOut(P(u, 0.95 + i * 0.1, 1.5 + i * 0.1));
      put(el, { o: p, y: (1 - p) * 26 });
    });
  }

  /* ============================================================
     SCENE 8 · FINALE
     ============================================================ */
  let s8Rings = [];
  function scene8(t) {
    const u = t - S[7];

    const pb = P(u, 0.06, 0.66);
    put($('s8Brand'), { o: easeOut(P(u, 0.04, 0.46)), y: (1 - easeOut(pb)) * 24, s: lerp(0.84, 1, back(pb)) });

    riseMask($('s8L1'), easeOut(P(u, 0.2, 0.95)));
    riseMask($('s8L2'), easeOut(P(u, 0.34, 1.1)));

    const psub = easeOut(P(u, 0.68, 1.18));
    put($('s8Sub'), { o: psub, y: (1 - psub) * 16 });

    const pcta = P(u, 0.92, 1.36);
    const beat = u > 2.05 ? 0.013 * Math.sin((u - 2.05) * 2.3) : 0;
    put($('s8Cta'), { o: easeOut(P(u, 0.9, 1.3)), y: (1 - easeOut(pcta)) * 28, s: lerp(0.9, 1, back(pcta)) + beat });

    const pmeta = easeOut(P(u, 1.2, 1.72));
    put($('s8Meta'), { o: pmeta, y: (1 - pmeta) * 12 });

    const pf1 = easeOut(P(u, 1.32, 1.86));
    put($('s8f1'), { o: pf1, y: (1 - pf1) * 18 + Math.sin(u * 1.25) * 7 });
    const pf2 = easeOut(P(u, 1.44, 1.98));
    put($('s8f2'), { o: pf2, y: (1 - pf2) * 18 + Math.sin(u * 1.25 + 1.7) * 7 });

    s8Rings.forEach((el, i) => {
      const p = easeOut(P(u, 0.08 + i * 0.08, 0.95 + i * 0.1));
      el.style.opacity = (p * (0.95 - i * 0.2)).toFixed(3);
      el.style.transform = `translate(-50%,-50%) scale(${(lerp(0.9, 1, p) + 0.012 * Math.sin(u * 0.75 + i * 1.4)).toFixed(4)})`;
    });

    wave('end', u, P(u, 1.35, 1.7), 4.2, 2.2, 0.2);
  }

  /* ============================================================
     MASTER SEEK
     ============================================================ */
  const progressBar = $('progressBar');
  function seek(time) {
    const t = clamp(time, 0, DUR);
    updateScenes(t);
    scene1(t);
    scene2(t);
    scene3(t);
    scene4(t);
    scene5(t);
    scene6(t);
    scene7(t);
    scene8(t);
    progressBar.style.width = (clamp(t / DUR) * 100).toFixed(2) + '%';
    return t;
  }

  function prepare() {
    if (COVER) {
      $('s1L1').textContent = '把手机变成';
      $('s1L2').textContent = '电脑语音键盘。';
      $('s1Kicker').innerHTML = '<span class="pulse-dot"></span>轻语 AirType · Windows 无线语音键盘';
      $('s1Sub').textContent = '扫码即用 · 免装 App · 纯局域网';
      $('s1Tag').innerHTML = '<b>轻语 AirType</b><span>完整版约 5MB · Windows 10 / 11</span>';
      $('s1Hint').style.display = 'none';
      $('progress').style.display = 'none';
    }
    initWaves();
    keycaps = $$('.keycap');
    proofItems = $$('#s6Proofs li');
    petCards = $$('.pet-card');
    petFeats = $$('#s7Feats .feat');
    bridgePackets = $$('.bridge-line .pkt');
    thinkDots = $$('.tdot');
    ribbonPaths = $$('.s2-ribbon path');
    ribbonPaths.forEach(p => { p.style.strokeDasharray = '1'; p.style.strokeDashoffset = '1'; p.style.opacity = '0'; p.setAttribute('pathLength', '1'); });
    netPaths = $$('.net-path');
    netPulses = $$('.net-pulse');
    netPackets = $$('.net-packet');
    netOrbits = $$('.net-orbit');
    s8Rings = $$('.s8-rings i');
    computeNet();
    seek(0);
  }

  window.PROMO = {
    format, fps: FPS, duration: DUR, beats: S,
    prepare, seek,
    ready: false,
  };

  document.fonts.ready.then(() => {
    prepare();
    window.PROMO.ready = true;
  });
})();
