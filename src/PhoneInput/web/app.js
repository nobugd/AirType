(function () {
  'use strict';

  const byId = id => document.getElementById(id);
  const root = document.documentElement;
  const bridge = window.chrome && window.chrome.webview;

  const themeBtn = byId('themeBtn');
  const helpBtn = byId('help');
  const settingsBtn = byId('settingsBtn');
  const guide = byId('guide');
  const networkPill = byId('networkPill');
  const networkLabel = byId('networkLabel');
  const networkPopover = byId('networkPopover');
  const networkList = byId('networkList');
  const settingsPanel = byId('settingsPanel');
  const settingsBody = settingsPanel.querySelector('.panel-body');
  const settingsClose = byId('settingsClose');
  const statusEl = byId('status');
  const qr = byId('qrImg');
  const placeholder = byId('placeholder');
  const phTitle = byId('phTitle');
  const phSub = byId('phSub');
  const copyLink = byId('btnCopy');
  const refreshBtn = byId('refreshPill');
  const recentBody = byId('recentBody');
  const empty = byId('empty');
  const sentMeta = byId('sentMeta');
  const recentTip = byId('recentTip');
  const recentTipText = byId('recentTipText');
  const tipHint = recentTip.querySelector('.tip-hint');
  const recentCard = document.querySelector('.recent');
  const toast = byId('toast');
  const toastText = byId('toastText');
  const tooltip = byId('tooltip');

  const themeSeg = byId('themeSeg');
  const appearanceGroup = byId('appearanceGroup');
  const appearanceList = byId('appearanceList');
  const ballScale = byId('ballScale');
  const ballScaleValue = byId('ballScaleValue');
  const ballScaleReset = byId('ballScaleReset');
  const swTray = byId('swTray');
  const swBall = byId('swBall');
  const swRemote = byId('swRemote');
  const settingsNet = byId('settingsNet');
  const settingsAddr = byId('settingsAddr');
  const settingsRefresh = byId('settingsRefresh');

  const ICON_COPY = '<svg class="icon-copy" viewBox="0 0 24 24" aria-hidden="true"><rect x="8" y="8" width="12" height="13" rx="3"/><path d="M15.5 5v-.2A2.8 2.8 0 0 0 12.8 2H6a3 3 0 0 0-3 3v7a3 3 0 0 0 2 2.8"/></svg>';
  const ICON_CHECK = '<svg class="icon-check" viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>';
  const ICON_TEXT = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 7h14M5 12h11M5 17h7"/></svg>';
  const ICON_WIFI = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2 8a15 15 0 0 1 20 0M5.5 11.6a10 10 0 0 1 13 0M9 15.1a5 5 0 0 1 6 0M12 18.5v.15" stroke-width="2"/></svg>';
  const ICON_NET_CHECK = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5" stroke-width="2.2"/></svg>';

  const APPEARANCE_IDS = ['glass', 'cat', 'petcat', 'goldcat', 'lucky'];
  const DEFAULT_SCALE = 1.2;

  let activePanel = null; // { trigger, panel }
  let currentTheme = 'apple';
  let latestState = null;
  let networks = [];
  let lastTotal;
  let toastTimer;

  let scaleMin = 0.8;
  let scaleMax = 2;
  let scaleBusyUntil = 0;
  let scaleThrottleTimer = null;
  let scalePending = null;
  let scaleLastSentAt = 0;

  let recentTipAnchor = null;
  let recentHideTimer = null;
  let tipHintTimer = null;
  let activeTipText = '';
  let activeTipButton = null;
  let tooltipTimer = null;
  let tipTrigger = null;
  let tipVisible = false;
  let tipLastHide = 0;
  let tipLastRect = null;
  let lastPointerTime = 0;

  // -------------------------------------------------------------------------
  // Tiny DOM sync helpers (idempotent state application)
  // -------------------------------------------------------------------------

  function setText(el, text) {
    if (el.textContent !== text) el.textContent = text;
  }

  function setAttr(el, name, value) {
    if (el.getAttribute(name) !== value) el.setAttribute(name, value);
  }

  function setHidden(el, hidden) {
    if (el.hidden !== hidden) el.hidden = hidden;
  }

  function setDisabled(el, disabled) {
    if (el.disabled !== disabled) el.disabled = disabled;
  }

  function clamp(value, lo, hi) {
    return Math.max(lo, Math.min(hi, value));
  }

  // -------------------------------------------------------------------------
  // Bridge
  // -------------------------------------------------------------------------

  function send(action, payload) {
    if (!bridge) return;
    if (typeof payload === 'string') {
      bridge.postMessage({ action: action, address: payload });
    } else if (payload && typeof payload === 'object') {
      bridge.postMessage(Object.assign({ action: action }, payload));
    } else {
      bridge.postMessage({ action: action });
    }
  }

  // -------------------------------------------------------------------------
  // Theme
  // -------------------------------------------------------------------------

  function syncThemeControls(theme) {
    themeBtn.setAttribute('data-tip', theme === 'apple' ? '切换到晴空玻璃风格' : '切换到 Apple 极简风格');
    const items = themeSeg.querySelectorAll('[role="radio"]');
    Array.prototype.forEach.call(items, item => {
      const on = item.getAttribute('data-theme-choice') === theme;
      setAttr(item, 'aria-checked', on ? 'true' : 'false');
      const tab = on ? 0 : -1;
      if (item.tabIndex !== tab) item.tabIndex = tab;
    });
  }

  function applyTheme(theme) {
    // Unknown or missing theme keeps the Apple default; only an explicit
    // "aurora" request switches to the glass theme.
    const next = theme === 'aurora' ? 'aurora' : 'apple';
    if (next !== currentTheme || root.dataset.theme !== next) {
      currentTheme = next;
      root.dataset.theme = next;
      if (window.PhoneInputShadows) {
        window.PhoneInputShadows.applyShadowPalette(next);
      }
    }
    syncThemeControls(next);
  }

  function chooseTheme(next, message) {
    applyTheme(next);
    send('theme', { theme: next });
    showToast({ message: message || (next === 'apple' ? '已切换至 Apple 极简风格' : '已切换至晴空玻璃风格'), error: false });
  }

  // -------------------------------------------------------------------------
  // Panels (settings / help / network) — only one open at a time
  // -------------------------------------------------------------------------

  function setPanelOpen(panel, open) {
    if (panel.classList.contains('is-open') !== open) panel.classList.toggle('is-open', open);
    setAttr(panel, 'aria-hidden', open ? 'false' : 'true');
    if (open) panel.removeAttribute('inert');
    else if (!panel.hasAttribute('inert')) panel.setAttribute('inert', '');
  }

  function positionSettings() {
    const rect = settingsBtn.getBoundingClientRect();
    const margin = 10;
    const gap = 8;
    const vw = window.innerWidth || root.clientWidth;
    const vh = window.innerHeight || root.clientHeight;
    const width = settingsPanel.offsetWidth;
    let left = rect.right - width;
    left = Math.max(margin, Math.min(left, vw - margin - width));
    const top = Math.max(margin, rect.bottom + gap);
    settingsPanel.style.left = Math.round(left) + 'px';
    settingsPanel.style.top = Math.round(top) + 'px';
    settingsPanel.style.maxHeight = Math.max(180, vh - top - margin) + 'px';
    const ox = clamp(rect.left + rect.width / 2 - left, 0, width);
    const oy = rect.top + rect.height / 2 - top;
    settingsPanel.style.transformOrigin = Math.round(ox) + 'px ' + Math.round(oy) + 'px';
  }

  function focusFirstControl(panel) {
    if (panel === settingsPanel) {
      const selected = themeSeg.querySelector('[role="radio"][aria-checked="true"]');
      const target = selected || settingsClose;
      if (target) target.focus();
    } else if (panel === networkPopover) {
      const current = networkList.querySelector('[aria-current="true"]');
      const first = current || networkList.querySelector('button');
      if (first) first.focus();
      else panel.focus();
    } else {
      panel.focus();
    }
  }

  function openPanel(trigger, panel) {
    hideTooltip();
    hideRecentTip();
    if (activePanel && activePanel.panel === panel) {
      if (document.body.classList.contains('is-keyboard')) focusFirstControl(panel);
      else panel.focus();
      return;
    }
    closePanel(false);
    activePanel = { trigger: trigger, panel: panel };
    const viaKeyboard = document.body.classList.contains('is-keyboard');
    panel.classList.toggle('is-instant', viaKeyboard);
    if (trigger) setAttr(trigger, 'aria-expanded', 'true');
    if (panel === settingsPanel) {
      syncSettings(latestState);
      setPanelOpen(panel, true);
      settingsBody.scrollTop = 0;
      positionSettings();
    } else {
      setPanelOpen(panel, true);
    }
    // Mouse opens focus the dialog itself (no stray focus ring); keyboard opens
    // land directly on the first control.
    if (panel === settingsPanel && !viaKeyboard) panel.focus();
    else focusFirstControl(panel);
  }

  function closePanel(restoreFocus) {
    if (!activePanel) return;
    const trigger = activePanel.trigger;
    const panel = activePanel.panel;
    activePanel = null;
    panel.classList.toggle('is-instant', document.body.classList.contains('is-keyboard'));
    if (trigger) setAttr(trigger, 'aria-expanded', 'false');
    setPanelOpen(panel, false);
    if (restoreFocus && trigger && !trigger.disabled) trigger.focus();
  }

  function togglePanel(trigger, panel) {
    hideTooltip();
    if (activePanel && activePanel.panel === panel) {
      closePanel(true);
      return;
    }
    openPanel(trigger, panel);
  }

  // -------------------------------------------------------------------------
  // Settings sync
  // -------------------------------------------------------------------------

  function syncAppearance(id) {
    const items = appearanceList.querySelectorAll('[role="radio"]');
    Array.prototype.forEach.call(items, item => {
      const on = item.getAttribute('data-appearance') === id;
      setAttr(item, 'aria-checked', on ? 'true' : 'false');
      const tab = on ? 0 : -1;
      if (item.tabIndex !== tab) item.tabIndex = tab;
    });
  }

  function syncSwitch(el, on) {
    setAttr(el, 'aria-checked', on ? 'true' : 'false');
  }

  function syncScaleRange(min, max) {
    const nextMin = typeof min === 'number' && min > 0 ? min : scaleMin;
    const nextMax = typeof max === 'number' && max > nextMin ? max : scaleMax;
    scaleMin = nextMin;
    scaleMax = nextMax;
    const minPct = Math.round(scaleMin * 100);
    const maxPct = Math.round(scaleMax * 100);
    if (Number(ballScale.min) !== minPct) ballScale.min = String(minPct);
    if (Number(ballScale.max) !== maxPct) ballScale.max = String(maxPct);
  }

  function setScaleUI(value, updateInput) {
    const minPct = Math.round(scaleMin * 100);
    const maxPct = Math.round(scaleMax * 100);
    let pct = clamp(Math.round(value * 100), minPct, maxPct);
    if (updateInput && Number(ballScale.value) !== pct) ballScale.value = String(pct);
    if (!updateInput) pct = clamp(Number(ballScale.value), minPct, maxPct);
    setText(ballScaleValue, pct + '%');
    const fill = maxPct > minPct ? ((pct - minPct) / (maxPct - minPct)) * 100 : 0;
    ballScale.style.setProperty('--fill', Math.round(fill * 10) / 10 + '%');
    setDisabled(ballScaleReset, Math.abs(pct - DEFAULT_SCALE * 100) < 0.5);
  }

  function flushScale() {
    if (scaleThrottleTimer) {
      clearTimeout(scaleThrottleTimer);
      scaleThrottleTimer = null;
    }
    if (scalePending === null) return;
    const value = Math.round(scalePending * 100) / 100;
    scalePending = null;
    scaleLastSentAt = Date.now();
    send('scale', { value: value });
  }

  function queueScale(value) {
    scalePending = value;
    const wait = Math.max(0, 110 - (Date.now() - scaleLastSentAt));
    if (wait === 0) {
      flushScale();
    } else if (!scaleThrottleTimer) {
      scaleThrottleTimer = setTimeout(flushScale, wait);
    }
  }

  function syncSettings(s) {
    if (!s) return;
    if (typeof s.lite === 'boolean') setHidden(appearanceGroup, s.lite);
    if (typeof s.appearance === 'string' && APPEARANCE_IDS.indexOf(s.appearance) !== -1) {
      syncAppearance(s.appearance);
    }
    syncScaleRange(s.ballScaleMin, s.ballScaleMax);
    if (typeof s.ballScale === 'number' && Date.now() >= scaleBusyUntil) {
      setScaleUI(s.ballScale, true);
    }
    if (typeof s.closeToTray === 'boolean') syncSwitch(swTray, s.closeToTray);
    if (typeof s.ballVisible === 'boolean') syncSwitch(swBall, s.ballVisible);
    if (typeof s.remoteCompat === 'boolean') syncSwitch(swRemote, s.remoteCompat);

    const hasNetwork = !!s.hasNetwork;
    const netLabel = hasNetwork ? (s.networkLabel || '未找到局域网') : '未找到局域网';
    setText(settingsNet, netLabel);
    const addr = s.address ? String(s.address) : '';
    setText(settingsAddr, addr);
    setHidden(settingsAddr, !addr);
    setDisabled(settingsRefresh, !!s.starting);
  }

  function wireRadioGroup(group, onChoose) {
    group.addEventListener('keydown', event => {
      const items = Array.prototype.filter.call(
        group.querySelectorAll('[role="radio"]'),
        item => !item.disabled
      );
      if (!items.length) return;
      const current = items.indexOf(document.activeElement);
      let next = -1;
      if (event.key === 'ArrowRight' || event.key === 'ArrowDown') {
        next = current < 0 ? 0 : (current + 1) % items.length;
      } else if (event.key === 'ArrowLeft' || event.key === 'ArrowUp') {
        next = current < 0 ? items.length - 1 : (current - 1 + items.length) % items.length;
      } else if (event.key === 'Home') {
        next = 0;
      } else if (event.key === 'End') {
        next = items.length - 1;
      } else {
        return;
      }
      event.preventDefault();
      const target = items[next];
      target.focus();
      group.classList.toggle('is-instant', document.body.classList.contains('is-keyboard'));
      onChoose(target);
    });
    group.addEventListener('click', event => {
      const item = event.target.closest ? event.target.closest('[role="radio"]') : null;
      if (!item || !group.contains(item) || item.disabled) return;
      group.classList.toggle('is-instant', document.body.classList.contains('is-keyboard'));
      onChoose(item);
    });
  }

  function chooseAppearance(item) {
    const id = item.getAttribute('data-appearance');
    if (!id || APPEARANCE_IDS.indexOf(id) === -1) return;
    if (item.getAttribute('aria-checked') === 'true') return;
    syncAppearance(id);
    send('appearance', { id: id });
  }

  // -------------------------------------------------------------------------
  // Network list
  // -------------------------------------------------------------------------

  function renderNetwork(s) {
    const label = s.hasNetwork ? (s.networkLabel || '') + (s.port ? ':' + s.port : '') : '未找到局域网';
    setText(networkLabel, label);
    const canSwitch = !!s.canSwitch;
    setDisabled(networkPill, !canSwitch);
    const next = Array.isArray(s.networks) ? s.networks : [];
    const same = networks.length === next.length && next.every((net, i) => {
      const prev = networks[i];
      return net.label === prev.label && net.address === prev.address && !!net.current === !!prev.current;
    });
    if (same) return;

    const wasOpen = activePanel && activePanel.panel === networkPopover;
    networks = next;
    if (wasOpen) closePanel(true);
    networkList.replaceChildren();
    if (!canSwitch) return;

    next.forEach(net => {
      const item = document.createElement('button');
      item.type = 'button';
      item.className = 'network-item';
      item.setAttribute('aria-current', net.current ? 'true' : 'false');
      const main = document.createElement('span');
      main.className = 'network-item-main';
      main.innerHTML = ICON_WIFI;
      const text = document.createElement('span');
      text.className = 'network-item-text';
      const name = document.createElement('span');
      name.className = 'network-item-label';
      name.textContent = net.label;
      const addr = document.createElement('span');
      addr.className = 'network-item-addr';
      addr.textContent = net.address;
      text.append(name, addr);
      main.append(text);
      const check = document.createElement('span');
      check.className = 'network-item-check';
      check.innerHTML = ICON_NET_CHECK;
      item.append(main, check);
      item.addEventListener('click', () => {
        const doSwitch = !net.current;
        closePanel(true);
        if (doSwitch) send('switch', net.address);
      });
      networkList.append(item);
    });
  }

  // -------------------------------------------------------------------------
  // Clipboard + recent list
  // -------------------------------------------------------------------------

  function fallbackCopy(text) {
    const area = document.createElement('textarea');
    area.value = text;
    area.setAttribute('readonly', '');
    area.style.position = 'fixed';
    area.style.top = '0';
    area.style.left = '-9999px';
    area.style.opacity = '0';
    document.body.appendChild(area);
    let ok = false;
    try {
      area.select();
      area.setSelectionRange(0, text.length);
      ok = document.execCommand('copy');
    } catch (err) {
      ok = false;
    }
    document.body.removeChild(area);
    return ok;
  }

  function copyText(text) {
    if (navigator.clipboard && navigator.clipboard.writeText) {
      return navigator.clipboard.writeText(text).then(() => true, () => fallbackCopy(text));
    }
    return Promise.resolve(fallbackCopy(text));
  }

  function markCopied(btn) {
    if (!btn) return;
    btn.classList.add('is-copied');
    setAttr(btn, 'aria-label', '已复制');
    btn.setAttribute('data-tip', '已复制');
    if (tipTrigger === btn && tipVisible) tooltip.textContent = '已复制';
    clearTimeout(btn._copyTimer);
    btn._copyTimer = setTimeout(() => {
      btn.classList.remove('is-copied');
      setAttr(btn, 'aria-label', btn.getAttribute('data-copy-label') || '复制这条内容');
      btn.setAttribute('data-tip', '复制');
      if (tipTrigger === btn && tipVisible) tooltip.textContent = '复制';
    }, 1300);
  }

  function copyRecent(text, copyButton, onDone) {
    copyText(text).then(ok => {
      if (ok) {
        showToast({ message: '已复制', error: false });
        markCopied(copyButton);
        if (onDone) onDone();
      } else {
        showToast({ message: '复制失败，请重试', error: true });
      }
    });
  }

  function renderRecent(s) {
    const items = Array.isArray(s.recent) ? s.recent : [];
    hideRecentTip();
    const shown = items.length;
    setText(sentMeta, s.sentTotal > shown && shown > 0
      ? '共 ' + s.sentTotal + ' 条 · 最近 ' + shown + ' 条'
      : '共 ' + s.sentTotal + ' 条');
    const isEmpty = items.length === 0;
    setHidden(empty, !isEmpty);
    setHidden(recentBody, isEmpty);
    if (isEmpty) {
      recentBody.replaceChildren();
      return;
    }
    const addedCount = typeof lastTotal === 'number' && s.sentTotal > lastTotal
      ? Math.min(items.length, s.sentTotal - lastTotal)
      : 0;
    recentBody.replaceChildren();
    items.forEach((item, index) => {
      const fullText = item.text || item.preview || '';
      const row = document.createElement('li');
      row.className = 'recent-item' + (index < addedCount ? ' is-new' : '');
      const copyLabel = '复制这条内容：' + fullText;
      const main = document.createElement('button');
      main.type = 'button';
      main.className = 'recent-main';
      main.setAttribute('aria-label', copyLabel);
      const icon = document.createElement('span');
      icon.className = 'recent-icon';
      icon.innerHTML = ICON_TEXT;
      const content = document.createElement('span');
      content.className = 'recent-content';
      const preview = document.createElement('span');
      preview.className = 'recent-preview';
      preview.textContent = item.preview || '';
      const meta = document.createElement('span');
      meta.className = 'recent-time';
      meta.textContent = item.time + ' · ' + item.length + ' 字';
      content.append(preview, meta);
      main.append(icon, content);
      const copyButton = document.createElement('button');
      copyButton.type = 'button';
      copyButton.className = 'recent-copy';
      copyButton.setAttribute('data-copy-label', copyLabel);
      copyButton.setAttribute('aria-label', copyLabel);
      copyButton.setAttribute('data-tip', '复制');
      copyButton.innerHTML = ICON_COPY + ICON_CHECK;
      row.append(main, copyButton);

      row.addEventListener('click', event => {
        if (event.target.closest && event.target.closest('.recent-copy')) return;
        copyRecent(fullText, copyButton);
      });
      copyButton.addEventListener('click', () => copyRecent(fullText, copyButton));
      row.addEventListener('pointerover', () => {
        if (recentTipAnchor !== row) showRecentTip(row, fullText, copyButton);
      });
      row.addEventListener('pointerleave', scheduleHideRecentTip);
      main.addEventListener('focus', () => showRecentTip(row, fullText, copyButton));
      main.addEventListener('blur', () => {
        if (!recentTip.matches(':hover')) scheduleHideRecentTip();
      });
      recentBody.append(row);
    });
  }

  function hideRecentTip() {
    clearTimeout(recentHideTimer);
    recentHideTimer = null;
    clearTimeout(tipHintTimer);
    tipHintTimer = null;
    recentTipAnchor = null;
    activeTipText = '';
    activeTipButton = null;
    setText(tipHint, '点击复制');
    if (recentTip.classList.contains('is-visible')) recentTip.classList.remove('is-visible');
    setAttr(recentTip, 'aria-hidden', 'true');
  }

  function scheduleHideRecentTip() {
    clearTimeout(recentHideTimer);
    recentHideTimer = setTimeout(hideRecentTip, 160);
  }

  function flashTipHint() {
    setText(tipHint, '已复制');
    clearTimeout(tipHintTimer);
    tipHintTimer = setTimeout(() => {
      if (recentTip.classList.contains('is-visible')) setText(tipHint, '点击复制');
    }, 1200);
  }

  function showRecentTip(anchor, text, copyButton) {
    clearTimeout(recentHideTimer);
    clearTimeout(tipHintTimer);
    setText(tipHint, '点击复制');
    recentTipAnchor = anchor;
    activeTipText = text;
    activeTipButton = copyButton || null;
    setText(recentTipText, text);
    recentTip.classList.add('is-visible');
    setAttr(recentTip, 'aria-hidden', 'false');
    const margin = 10;
    const gap = 10;
    const vw = window.innerWidth || root.clientWidth;
    const vh = window.innerHeight || root.clientHeight;
    const rect = anchor.getBoundingClientRect();
    const card = recentCard.getBoundingClientRect();
    // Dock the readable panel beside the list card so it never covers any row.
    const leftSpace = card.left - gap - margin;
    const rightSpace = vw - card.right - gap - margin;
    const useRight = rightSpace > leftSpace;
    const space = Math.max(0, useRight ? rightSpace : leftSpace);
    const width = Math.max(120, Math.min(320, space));
    let left = useRight ? card.right + gap : card.left - gap - width;
    left = Math.max(margin, Math.min(left, vw - margin - width));
    recentTip.style.width = width + 'px';
    recentTip.style.maxHeight = 'none';
    const naturalHeight = recentTip.scrollHeight;
    const maxHeight = Math.max(120, Math.min(260, vh - margin * 2));
    const height = Math.min(naturalHeight, maxHeight);
    const top = Math.max(margin, Math.min(rect.top, vh - margin - height));
    recentTip.style.maxHeight = maxHeight + 'px';
    recentTip.style.left = Math.round(left) + 'px';
    recentTip.style.top = Math.round(top) + 'px';
    recentTip.style.transformOrigin = (useRight ? 'left' : 'right') + ' center';
  }

  // -------------------------------------------------------------------------
  // Tooltips (lightweight, replaces native title on icon-only controls)
  // -------------------------------------------------------------------------

  function hideTooltip() {
    clearTimeout(tooltipTimer);
    tooltipTimer = null;
    if (tipVisible) {
      tipVisible = false;
      tipLastHide = Date.now();
      if (tipTrigger) tipLastRect = tipTrigger.getBoundingClientRect();
      tooltip.classList.remove('is-visible');
      setAttr(tooltip, 'aria-hidden', 'true');
    }
    tipTrigger = null;
  }

  function isNearLastTip(el) {
    if (!tipLastRect) return false;
    const rect = el.getBoundingClientRect();
    const dx = Math.max(0, tipLastRect.left - rect.right, rect.left - tipLastRect.right);
    const dy = Math.max(0, tipLastRect.top - rect.bottom, rect.top - tipLastRect.bottom);
    return dx <= 24 && dy <= 24;
  }

  function showTooltip(el, instant) {
    const text = el.getAttribute('data-tip');
    if (!text) return;
    tipTrigger = el;
    tooltip.textContent = text;
    tooltip.classList.toggle('is-instant', !!instant);
    tooltip.classList.add('is-visible');
    setAttr(tooltip, 'aria-hidden', 'false');
    tipVisible = true;
    const rect = el.getBoundingClientRect();
    const tw = tooltip.offsetWidth;
    const th = tooltip.offsetHeight;
    const margin = 8;
    let left = rect.left + rect.width / 2 - tw / 2;
    left = Math.max(margin, Math.min(left, window.innerWidth - margin - tw));
    let top = rect.top - th - 6;
    if (top < margin) top = rect.bottom + 6;
    if (top + th > window.innerHeight - margin) top = Math.max(margin, window.innerHeight - margin - th);
    const placedAbove = top + th <= rect.top;
    tooltip.style.left = Math.round(left) + 'px';
    tooltip.style.top = Math.round(top) + 'px';
    tooltip.style.transformOrigin = Math.round(rect.left + rect.width / 2 - left) + 'px ' + (placedAbove ? th + 'px' : '0px');
  }

  function requestTooltip(el) {
    // While any panel is open, trigger/control tooltips stay suppressed so a
    // hover delay queued before the click can never surface over the panel.
    if (activePanel) {
      hideTooltip();
      return;
    }
    if (!el || !el.getAttribute('data-tip')) return;
    if (tipTrigger === el && (tipVisible || tooltipTimer)) return;
    const recent = tipVisible || (Date.now() - tipLastHide < 900 && isNearLastTip(el));
    clearTimeout(tooltipTimer);
    tooltipTimer = null;
    if (tipVisible) {
      tipVisible = false;
      tooltip.classList.remove('is-visible');
      setAttr(tooltip, 'aria-hidden', 'true');
    }
    tipTrigger = el;
    if (recent) {
      showTooltip(el, true);
    } else {
      tooltipTimer = setTimeout(() => {
        tooltipTimer = null;
        showTooltip(el, false);
      }, 450);
    }
  }

  // -------------------------------------------------------------------------
  // State
  // -------------------------------------------------------------------------

  function applyState(s) {
    if (!s || typeof s !== 'object') return;
    latestState = s;
    if (s.theme) applyTheme(s.theme);

    let mode, title, hint;
    if (s.serviceError) {
      mode = 'error';
      title = '服务启动失败';
      hint = '点击刷新重试';
    } else if (s.starting || !s.serviceReady) {
      mode = 'starting';
      title = '正在启动';
      hint = '正在准备局域网地址';
    } else if (!s.hasNetwork) {
      mode = 'error';
      title = '未找到局域网';
      hint = '连接网络后点击刷新';
    } else if (!s.qr) {
      mode = 'error';
      title = '二维码生成失败';
      hint = '点击刷新重试';
    } else if (s.phoneConnected) {
      mode = 'ready';
      title = '手机已连接';
    } else {
      mode = 'waiting';
      title = '等待手机扫码';
    }

    setText(statusEl, title);
    setAttr(statusEl, 'data-state', mode);
    const showQr = mode === 'ready' || mode === 'waiting';
    setHidden(placeholder, showQr);
    setHidden(qr, !showQr);
    if (!showQr) {
      if (qr.hasAttribute('src')) qr.removeAttribute('src');
      setText(phTitle, title);
      setText(phSub, hint);
    } else if (qr.getAttribute('src') !== s.qr) {
      qr.src = s.qr;
    }
    setDisabled(copyLink, !s.url);
    setDisabled(refreshBtn, !!s.starting);

    renderNetwork(s);
    if (lastTotal !== s.sentTotal) {
      renderRecent(s);
      lastTotal = s.sentTotal;
    }
    syncSettings(s);
  }

  function showToast(message) {
    clearTimeout(toastTimer);
    setText(toastText, message.message);
    toast.classList.toggle('is-error', !!message.error);
    toast.classList.add('is-visible');
    toastTimer = setTimeout(() => toast.classList.remove('is-visible'), message.error ? 4000 : 2100);
  }

  // -------------------------------------------------------------------------
  // Wiring
  // -------------------------------------------------------------------------

  themeBtn.addEventListener('click', () => {
    const next = currentTheme === 'apple' ? 'aurora' : 'apple';
    chooseTheme(next);
  });

  helpBtn.addEventListener('click', () => togglePanel(helpBtn, guide));
  helpBtn.addEventListener('pointerdown', hideTooltip);
  const guideClose = guide.querySelector('.popover-close');
  if (guideClose) guideClose.addEventListener('click', () => closePanel(true));

  settingsBtn.addEventListener('click', () => togglePanel(settingsBtn, settingsPanel));
  settingsBtn.addEventListener('pointerdown', hideTooltip);
  settingsClose.addEventListener('click', () => closePanel(true));

  networkPill.addEventListener('click', () => togglePanel(networkPill, networkPopover));
  networkPill.addEventListener('pointerdown', hideTooltip);

  wireRadioGroup(themeSeg, item => {
    const next = item.getAttribute('data-theme-choice') === 'aurora' ? 'aurora' : 'apple';
    if (next === currentTheme) {
      syncThemeControls(next);
      return;
    }
    chooseTheme(next);
  });
  wireRadioGroup(appearanceList, chooseAppearance);

  swTray.addEventListener('click', () => {
    const next = swTray.getAttribute('aria-checked') !== 'true';
    swTray.classList.toggle('is-instant', document.body.classList.contains('is-keyboard'));
    syncSwitch(swTray, next);
    send('close-behavior', { toTray: next });
  });
  swBall.addEventListener('click', () => {
    const next = swBall.getAttribute('aria-checked') !== 'true';
    swBall.classList.toggle('is-instant', document.body.classList.contains('is-keyboard'));
    syncSwitch(swBall, next);
    send('ball-visible', { visible: next });
  });
  swRemote.addEventListener('click', () => {
    const next = swRemote.getAttribute('aria-checked') !== 'true';
    swRemote.classList.toggle('is-instant', document.body.classList.contains('is-keyboard'));
    syncSwitch(swRemote, next);
    send('remote-compat', { enabled: next });
  });

  settingsRefresh.addEventListener('click', () => send('refresh'));

  ballScale.addEventListener('input', () => {
    const value = Number(ballScale.value) / 100;
    scaleBusyUntil = Date.now() + 700;
    setScaleUI(value, false);
    queueScale(value);
  });
  ballScale.addEventListener('change', () => {
    const value = Number(ballScale.value) / 100;
    scaleBusyUntil = Date.now() + 300;
    setScaleUI(value, false);
    scalePending = value;
    flushScale();
  });
  ballScaleReset.addEventListener('click', () => {
    const value = clamp(DEFAULT_SCALE, scaleMin, scaleMax);
    scaleBusyUntil = Date.now() + 300;
    setScaleUI(value, true);
    scalePending = value;
    flushScale();
  });

  copyLink.addEventListener('click', () => send('copy'));
  refreshBtn.addEventListener('click', () => send('refresh'));
  byId('btnMin').addEventListener('click', () => send('minimize'));
  byId('btnClose').addEventListener('click', () => send('close'));

  // Pointer: close panels & tooltips when clicking outside.
  document.addEventListener('pointerdown', event => {
    lastPointerTime = Date.now();
    document.body.classList.remove('is-keyboard');
    hideTooltip();
    if (activePanel) {
      const panel = activePanel.panel;
      const trigger = activePanel.trigger;
      if (!panel.contains(event.target) && !(trigger && trigger.contains(event.target))) {
        closePanel(false);
      }
    }
  }, true);

  document.addEventListener('pointerover', event => {
    if (event.pointerType === 'touch') return;
    const el = event.target.closest ? event.target.closest('[data-tip]') : null;
    if (el) requestTooltip(el);
    else if (tipTrigger && !tipTrigger.contains(event.target)) hideTooltip();
  });

  document.addEventListener('pointerout', event => {
    if (!tipTrigger) return;
    const related = event.relatedTarget;
    if (related && tipTrigger.contains(related)) return;
    if (related && related.closest && related.closest('[data-tip]')) return;
    hideTooltip();
  });

  document.addEventListener('focusin', event => {
    const el = event.target.closest ? event.target.closest('[data-tip]') : null;
    const viaKeyboard = document.body.classList.contains('is-keyboard');
    if (el && (viaKeyboard || Date.now() - lastPointerTime > 350)) requestTooltip(el);
    else if (tipTrigger && !tipTrigger.contains(event.target)) hideTooltip();
    if (activePanel) {
      const panel = activePanel.panel;
      const trigger = activePanel.trigger;
      if (!panel.contains(event.target) && !(trigger && trigger.contains(event.target))) {
        closePanel(false);
      }
    }
  });

  document.addEventListener('focusout', event => {
    if (!tipTrigger) return;
    const related = event.relatedTarget;
    if (related && tipTrigger.contains(related)) return;
    hideTooltip();
  });

  document.addEventListener('keydown', event => {
    document.body.classList.add('is-keyboard');
    if (event.key === 'Escape') {
      hideRecentTip();
      hideTooltip();
      if (activePanel) {
        event.preventDefault();
        closePanel(true);
      }
      return;
    }

    if (activePanel && activePanel.panel === settingsPanel && event.key === 'Tab') {
      const panel = settingsPanel;
      const items = Array.prototype.filter.call(
        panel.querySelectorAll('button, input'),
        el => !el.disabled && el.tabIndex >= 0 && el.offsetParent !== null && !el.closest('[hidden]')
      );
      if (!items.length) return;
      const first = items[0];
      const last = items[items.length - 1];
      const current = document.activeElement;
      if (event.shiftKey) {
        if (current === first || current === panel || !panel.contains(current)) {
          event.preventDefault();
          last.focus();
        }
      } else if (current === last || !panel.contains(current)) {
        event.preventDefault();
        first.focus();
      }
      return;
    }

    if (activePanel && activePanel.panel === networkPopover) {
      const items = Array.prototype.slice.call(networkList.querySelectorAll('.network-item'));
      if (!items.length) return;
      const index = items.indexOf(document.activeElement);
      if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
        event.preventDefault();
        const step = event.key === 'ArrowDown' ? 1 : -1;
        const next = index < 0 ? 0 : (index + step + items.length) % items.length;
        items[next].focus();
      } else if (event.key === 'Home') {
        event.preventDefault();
        items[0].focus();
      } else if (event.key === 'End') {
        event.preventDefault();
        items[items.length - 1].focus();
      }
    }
  });

  recentTip.addEventListener('pointerenter', () => clearTimeout(recentHideTimer));
  recentTip.addEventListener('pointerleave', scheduleHideRecentTip);
  recentTip.addEventListener('click', () => {
    clearTimeout(recentHideTimer);
    if (!activeTipText) return;
    copyRecent(activeTipText, activeTipButton, flashTipHint);
  });
  recentBody.addEventListener('scroll', hideRecentTip, { passive: true });
  document.addEventListener('scroll', event => {
    if (event.target === recentTip) return;
    hideRecentTip();
  }, true);
  document.addEventListener('wheel', event => {
    if (recentTip.contains(event.target)) return;
    hideRecentTip();
  }, { passive: true });
  window.addEventListener('blur', () => {
    hideRecentTip();
    hideTooltip();
  });
  window.addEventListener('resize', () => {
    hideRecentTip();
    hideTooltip();
    if (activePanel && activePanel.panel === settingsPanel) positionSettings();
  });

  byId('titlebar').addEventListener('mousedown', event => {
    if (event.button !== 0 || event.target.closest('button')) return;
    event.preventDefault();
    send('drag');
  });

  applyTheme(root.dataset.theme || 'apple');
  setScaleUI(Number(ballScale.value) / 100, false);
  syncSettings(null);

  if (bridge) {
    bridge.addEventListener('message', ({ data }) => {
      if (!data || typeof data !== 'object') return;
      if (data.type === 'state') applyState(data);
      if (data.type === 'toast') showToast(data);
      if (data.type === 'open-panel' && data.panel === 'settings') {
        openPanel(settingsBtn, settingsPanel);
      }
    });
    send('ready');
  }
})();
