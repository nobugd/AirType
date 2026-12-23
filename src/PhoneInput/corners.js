(function () {
  'use strict';

  // Same profile as Ui.RoundRect. Each transition starts at zero curvature
  // and meets a circular arc at 27 degrees with the arc's tangent and curvature.
  function outline(width, height, radius, inset) {
    const r = radius - inset;
    const reach = Math.min(radius * 1.5, width / 2, height / 2) - radius;
    const cx = [width - radius, width - radius, radius, radius];
    const cy = [radius, height - radius, height - radius, radius];
    let path = '';
    for (let i = 0; i < 4; i++) {
      const dx = [1, 0, -1, 0][i];
      const dy = [0, 1, 0, -1][i];
      const point = (x, y) => `${cx[i] + dx * x - dy * y} ${cy[i] + dy * x + dx * y}`;
      const a = .04964148 * r, b = .24007876 * r;
      const x = .4539905 * r, y = .89100652 * r;
      path += (i ? 'L' : 'M') + point(-reach, -r);
      path += `C${point(a, -r)} ${point(b, -r)} ${point(x, -y)}`;
      path += `A${r} ${r} 0 0 1 ${point(y, -x)}`;
      path += `C${point(r, -b)} ${point(r, -a)} ${point(r, reach)}`;
    }
    return `path("${path}Z")`;
  }

  if (!window.ResizeObserver || !CSS.supports('clip-path', 'path("M0 0Z")')) return;
  const observer = new ResizeObserver(entries => {
    for (const entry of entries) {
      const el = entry.target;
      const box = entry.borderBoxSize && entry.borderBoxSize[0];
      const w = box ? box.inlineSize : el.offsetWidth;
      const h = box ? box.blockSize : el.offsetHeight;
      const r = Math.min(+el.dataset.radius, w / 2, h / 2);
      if (!r) continue;
      el.style.setProperty('--outline', outline(w, h, r, 0));
      if (el.dataset.inset) el.style.setProperty('--inside', outline(w, h, r, +el.dataset.inset));
    }
  });
  document.querySelectorAll('[data-radius]').forEach(el => observer.observe(el, { box: 'border-box' }));
})();
