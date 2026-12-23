(function () {
  'use strict';

  const byId = id => document.getElementById(id);
  const network = byId('networkPill');
  const menu = byId('networkPopover');
  const networkList = byId('networkList');
  const help = byId('help');
  const guide = byId('guide');
  const themeBtn = byId('themeBtn');
  const settingsBtn = byId('settingsBtn');
  const qr = byId('qrImg');
  const copy = byId('btnCopy');
  const refresh = byId('refreshPill');
  const toast = byId('toast');
  const toastText = byId('toastText');
  const recentTip = byId('recentTip');
  const recentTipText = byId('recentTipText');
  const bridge = window.chrome && window.chrome.webview;
  let expanded = null;
  let toastTimer;
  let tipTimer;
  let lastTotal;
  let networks = [];
  let currentTheme = 'apple';
  let activeTipText = '';

  function applyTheme(theme) {
    // Unknown or missing theme keeps the Apple default; only an explicit
    // "aurora" request switches to the glass theme.
    const next = theme === 'aurora' ? 'aurora' : 'apple';
    currentTheme = next;
    document.documentElement.dataset.theme = next;
    if (window.PhoneInputShadows) {
      window.PhoneInputShadows.applyShadowPalette(next);
    }
    if (themeBtn) {
      themeBtn.title = next === 'apple'
        ? '切换到晴空玻璃风格'
        : '切换到 Apple 极简风格';
    }
  }

  function hideRecentTip() {
    clearTimeout(tipTimer);
    recentTip.classList.remove('is-visible');
    recentTip.setAttribute('aria-hidden', 'true');
  }

  function scheduleHideRecentTip() {
    clearTimeout(tipTimer);
    tipTimer = setTimeout(hideRecentTip, 160);
  }

  function showRecentTip(anchor, text) {
    clearTimeout(tipTimer);
    activeTipText = text;
    recentTipText.textContent = text;
    recentTip.style.maxHeight = 'none';
    recentTip.classList.add('is-visible');
    recentTip.setAttribute('aria-hidden', 'false');
    const margin = 14, maxHeightLimit = 260;
    const rect = anchor.getBoundingClientRect();
    const naturalHeight = recentTip.scrollHeight;
    const width = recentTip.offsetWidth;
    const below = innerHeight - rect.bottom - margin;
    const above = rect.top - margin;
    const maxHeight = Math.max(88, Math.min(maxHeightLimit, Math.max(below, above)));
    const showBelow = below >= Math.min(naturalHeight, 180) || below >= above;
    const height = Math.min(naturalHeight, maxHeight);
    // Overlap the source row by one pixel so the pointer never crosses another row.
    const top = Math.max(margin, Math.min(showBelow ? rect.bottom - 1 : rect.top + 1 - height, innerHeight - margin - height));
    const left = Math.max(margin, Math.min(rect.right - width, innerWidth - margin - width));
    recentTip.style.maxHeight = maxHeight + 'px';
    recentTip.style.left = Math.round(left) + 'px';
    recentTip.style.top = Math.round(top) + 'px';
  }

  function send(action, payload) {
    if (!bridge) return;
    if (typeof payload === 'string') {
      bridge.postMessage({ action, address: payload });
    } else if (payload && typeof payload === 'object') {
      bridge.postMessage(Object.assign({ action }, payload));
    } else {
      bridge.postMessage({ action });
    }
  }

  function closePopover(restoreFocus) {
    if (!expanded) return;
    const panel = byId(expanded.getAttribute('aria-controls'));
    if (panel) {
      panel.classList.remove('is-open');
      panel.setAttribute('aria-hidden', 'true');
    }
    expanded.setAttribute('aria-expanded', 'false');
    if (restoreFocus) expanded.focus();
    expanded = null;
  }

  function togglePopover(button) {
    const closing = expanded === button;
    closePopover(false);
    if (closing) return;
    expanded = button;
    button.setAttribute('aria-expanded', 'true');
    const panel = byId(button.getAttribute('aria-controls'));
    if (panel) {
      panel.classList.add('is-open');
      panel.setAttribute('aria-hidden', 'false');
      if (panel === menu) {
        const cur = panel.querySelector('[aria-current=true]');
        if (cur) cur.focus();
      }
    }
  }

  function renderNetwork(s) {
    const label = s.hasNetwork ? s.networkLabel + (s.port ? ':' + s.port : '') : '未找到局域网';
    byId('networkLabel').textContent = label;
    network.title = s.canSwitch ? '切换网络 · ' + label : label;
    network.disabled = !s.canSwitch;
    if (networks.length === s.networks.length && s.networks.every((net, i) =>
        net.label === networks[i].label && net.current === networks[i].current)) return;
    networks = s.networks;
    if (expanded === network) closePopover(!network.disabled);
    networkList.replaceChildren();
    if (!s.canSwitch) return;
    s.networks.forEach(net => {
      const btn = document.createElement('button');
      btn.className = 'network-item';
      btn.setAttribute('aria-current', net.current);
      const main = document.createElement('span');
      main.className = 'network-item-main';
      main.innerHTML = '<svg viewBox="0 0 24 24"><path d="M2 8a15 15 0 0 1 20 0M5.5 11.6a10 10 0 0 1 13 0M9 15.1a5 5 0 0 1 6 0M12 18.5v.15" stroke-width="2"/></svg>';
      const text = document.createElement('span');
      text.textContent = net.label;
      main.append(text);
      const check = document.createElement('span');
      check.className = 'network-item-check';
      check.innerHTML = '<svg viewBox="0 0 24 24"><path d="m5 12.5 4.5 4.5L19 7.5" stroke-width="2.2"/></svg>';
      btn.append(main, check);
      btn.onclick = () => {
        closePopover(true);
        if (!net.current) send('switch', net.address);
      };
      networkList.append(btn);
    });
  }

  function renderRecent(s) {
    const list = byId('recentBody');
    hideRecentTip();
    byId('sentMeta').textContent = '共 ' + s.sentTotal + ' 条';
    byId('empty').hidden = s.recent.length !== 0;
    list.hidden = !s.recent.length;
    list.replaceChildren();
    s.recent.forEach(item => {
      const row = document.createElement('li');
      const preview = document.createElement('span');
      preview.className = 'recent-preview';
      preview.textContent = item.preview;
      preview.tabIndex = 0;
      const fullText = item.text || item.preview;
      row.addEventListener('mouseenter', () => showRecentTip(row, fullText));
      row.addEventListener('mouseleave', scheduleHideRecentTip);
      preview.addEventListener('focus', () => showRecentTip(row, fullText));
      preview.addEventListener('blur', scheduleHideRecentTip);
      const meta = document.createElement('span');
      meta.className = 'recent-time';
      meta.textContent = item.time + ' · ' + item.length + ' 字';
      row.append(preview, meta);
      list.append(row);
    });
  }

  function applyState(s) {
    if (s.theme && s.theme !== currentTheme) {
      applyTheme(s.theme);
    }
    let mode = 'error';
    let title, hint;
    if (s.serviceError) {
      title = '服务启动失败';
      hint = '点击刷新重试';
    } else if (s.starting || !s.serviceReady) {
      mode = 'starting';
      title = '正在启动';
      hint = '正在准备局域网地址';
    } else if (!s.hasNetwork) {
      title = '未找到局域网';
      hint = '连接网络后点击刷新';
    } else if (!s.qr) {
      title = '二维码生成失败';
      hint = '点击刷新重试';
    } else {
      mode = 'ready';
      title = '服务运行中';
    }
    byId('status').textContent = title;
    byId('status').dataset.state = mode;
    byId('placeholder').hidden = mode === 'ready';
    qr.hidden = mode !== 'ready';
    if (qr.hidden) {
      qr.removeAttribute('src');
      byId('phTitle').textContent = title;
      byId('phSub').textContent = hint;
    } else if (qr.getAttribute('src') !== s.qr) {
      qr.src = s.qr;
    }
    copy.disabled = !s.url;
    refresh.disabled = mode === 'starting';
    renderNetwork(s);
    if (lastTotal !== s.sentTotal) renderRecent(s);
    lastTotal = s.sentTotal;
  }

  function showToast(message) {
    clearTimeout(toastTimer);
    toastText.textContent = message.message;
    toast.classList.toggle('is-error', !!message.error);
    toast.classList.add('is-visible');
    toastTimer = setTimeout(() => toast.classList.remove('is-visible'), message.error ? 4000 : 2100);
  }

  recentTip.addEventListener('mouseenter', () => clearTimeout(tipTimer));
  recentTip.addEventListener('mouseleave', scheduleHideRecentTip);
  recentTip.addEventListener('click', () => {
    if (!activeTipText) return;
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(activeTipText).then(() => {
        showToast({ message: '已复制该条内容', error: false });
        hideRecentTip();
      }).catch(() => {});
    }
  });
  byId('recentBody').addEventListener('scroll', hideRecentTip, { passive: true });
  window.addEventListener('blur', hideRecentTip);

  byId('btnMin').onclick = () => send('minimize');
  byId('btnClose').onclick = () => send('close');
  copy.onclick = () => send('copy');
  refresh.onclick = () => send('refresh');
  network.onclick = () => togglePopover(network);
  help.onclick = () => togglePopover(help);
  if (guide) {
    const closeBtn = guide.querySelector('.popover-close');
    if (closeBtn) closeBtn.onclick = () => closePopover(true);
  }
  if (themeBtn) {
    themeBtn.onclick = () => {
      const next = currentTheme === 'apple' ? 'aurora' : 'apple';
      applyTheme(next);
      send('theme', { theme: next });
      showToast({
        message: next === 'apple' ? '已切换至 Apple 极简风格' : '已切换至晴空玻璃风格',
        error: false
      });
    };
  }
  if (settingsBtn) {
    settingsBtn.onclick = () => {
      if (settingsBtn.getAttribute('aria-expanded') === 'true') {
        settingsBtn.setAttribute('aria-expanded', 'false');
        send('menu-close');
        return;
      }
      closePopover(false);
      settingsBtn.setAttribute('aria-expanded', 'true');
      const rect = settingsBtn.getBoundingClientRect();
      send('menu', { x: Math.round(rect.right), y: Math.round(rect.bottom + 6) });
    };
    document.addEventListener('pointerdown', (event) => {
      if (settingsBtn.getAttribute('aria-expanded') !== 'true' || settingsBtn.contains(event.target)) {
        return;
      }
      settingsBtn.setAttribute('aria-expanded', 'false');
      send('menu-close');
    }, true);
  }
  document.addEventListener('pointerdown', event => {
    document.body.classList.remove('keyboard');
    if (expanded && !expanded.contains(event.target) && !event.target.closest('.popover')) closePopover(false);
  });
  document.addEventListener('focusin', event => {
    if (expanded && event.target !== expanded && !event.target.closest('.popover')) closePopover(false);
  });
  document.addEventListener('keydown', event => {
    if (event.key === 'Tab' || event.key.startsWith('Arrow')) document.body.classList.add('keyboard');
    if (event.key === 'Escape') {
      hideRecentTip();
      closePopover(true);
    }
    if (expanded === network && ['ArrowUp', 'ArrowDown'].includes(event.key)) {
      event.preventDefault();
      const items = Array.from(networkList.children);
      if (!items.length) return;
      const next = items.indexOf(document.activeElement) + (event.key === 'ArrowUp' ? -1 : 1);
      items[(next + items.length) % items.length].focus();
    }
  });
  byId('titlebar').onmousedown = event => {
    if (event.button !== 0 || event.target.closest('button')) return;
    event.preventDefault();
    send('drag');
  };
  if (bridge) {
    bridge.addEventListener('message', ({ data }) => {
      if (data.type === 'state') applyState(data);
      if (data.type === 'toast') showToast(data);
      if (data.type === 'menu-closed' && settingsBtn) {
        settingsBtn.setAttribute('aria-expanded', 'false');
      }
    });
    send('ready');
  }
})();
