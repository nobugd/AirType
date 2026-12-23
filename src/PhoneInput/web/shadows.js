(function () {
  'use strict';

  /**
   * Physically-inspired multi-layer shadow generator.
   *
   * Models dual-light elevation (tight ambient-occlusion contact shadow +
   * directional key umbra + diffuse ambient penumbra) using exponential
   * offset/blur progression and surface-tinted HSL shadow colors.
   */
  const PRESETS = {
    aurora: {
      tint: [214, 52, 22],      // Cool slate-blue derived from sky backdrop
      ctaTint: [215, 90, 34],   // Saturated cobalt for primary CTA glow
      hairline: 'rgba(255, 255, 255, 0.72)',
      levels: {
        1: { layers: 2, y: 5,  blur: 10, spread: -2, alpha: 0.13, py: 1.9, pb: 1.8 },
        2: { layers: 3, y: 14, blur: 32, spread: -10, alpha: 0.17, py: 2.1, pb: 2.0 },
        3: { layers: 4, y: 24, blur: 48, spread: -12, alpha: 0.23, py: 2.15, pb: 2.05 },
        4: { layers: 5, y: 30, blur: 60, spread: -14, alpha: 0.28, py: 2.2, pb: 2.1 }
      }
    },
    apple: {
      tint: [220, 14, 14],      // Neutral Apple charcoal-slate
      ctaTint: [211, 100, 36],  // Apple System Blue glow
      hairline: 'rgba(0, 0, 0, 0.06)',
      levels: {
        1: { layers: 2, y: 3,  blur: 7,  spread: -1, alpha: 0.09, py: 1.8, pb: 1.8 },
        2: { layers: 3, y: 10, blur: 24, spread: -8, alpha: 0.11, py: 2.1, pb: 2.0 },
        3: { layers: 4, y: 18, blur: 38, spread: -10, alpha: 0.15, py: 2.15, pb: 2.05 },
        4: { layers: 5, y: 24, blur: 52, spread: -12, alpha: 0.22, py: 2.2, pb: 2.1 }
      }
    }
  };

  function round1(n) {
    return Math.round(n * 10) / 10;
  }

  function buildLayeredShadow(cfg, hsl) {
    const [h, s, l] = hsl;
    const parts = [];
    // Compute layer weights: crisp contact layer + smooth bell distribution
    const weights = [];
    let weightSum = 0;
    for (let i = 1; i <= cfg.layers; i++) {
      const t = i / cfg.layers;
      const w = i === 1 ? 0.72 : (0.65 + 0.55 * Math.sin(t * Math.PI));
      weights.push(w);
      weightSum += w;
    }

    for (let i = 1; i <= cfg.layers; i++) {
      const t = i / cfg.layers;
      const y = i === 1 ? 1 : Math.max(1, round1(cfg.y * Math.pow(t, cfg.py)));
      const blur = i === 1 ? Math.max(2, round1(cfg.blur * 0.06)) : Math.max(2, round1(cfg.blur * Math.pow(t, cfg.pb)));
      const spread = i === 1 ? 0 : round1(cfg.spread * Math.pow(t, 1.8));
      const alpha = Math.max(0.015, Math.min(0.45, Math.round((cfg.alpha * (weights[i - 1] / weightSum)) * 1000) / 1000));
      parts.push(`0 ${y}px ${blur}px ${spread}px hsl(${h} ${s}% ${l}% / ${alpha})`);
    }
    return parts.join(', ');
  }

  function applyShadowPalette(themeName) {
    const preset = PRESETS[themeName] || PRESETS.aurora;
    const root = document.documentElement;
    for (const [level, cfg] of Object.entries(preset.levels)) {
      root.style.setProperty(`--shadow-${level}`, buildLayeredShadow(cfg, preset.tint));
    }
    // Primary CTA chromatic elevation
    root.style.setProperty(
      '--shadow-cta',
      buildLayeredShadow({ layers: 3, y: 10, blur: 22, spread: -5, alpha: 0.34, py: 2.0, pb: 1.9 }, preset.ctaTint)
    );
    root.style.setProperty(
      '--shadow-cta-hover',
      buildLayeredShadow({ layers: 3, y: 13, blur: 28, spread: -5, alpha: 0.40, py: 2.0, pb: 1.9 }, preset.ctaTint)
    );
  }

  window.PhoneInputShadows = {
    PRESETS,
    buildLayeredShadow,
    applyShadowPalette
  };

  applyShadowPalette('aurora');
})();
