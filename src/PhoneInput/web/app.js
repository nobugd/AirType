(function () {
  'use strict';

  const byId = id => document.getElementById(id);
  const network = byId('networkPill');
  const menu = byId('networkPopover');
  const help = byId('help');
  const qr = byId('qrImg');
  const copy = byId('btnCopy');
  const refresh = byId('refreshPill');
  const toast = byId('toast');
  const bridge = window.chrome && window.chrome.webview;
  let expanded = null;
  let toastTimer;
  let lastTotal;
  let networks = [];

  function send(action, address) {
    if (bridge) bridge.postMessage({ action, address });
  }

  function closePopover(restoreFocus) {
    if (!expanded) return;
    byId(expanded.getAttribute('aria-controls')).hidden = true;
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
    panel.hidden = false;
    if (panel === menu) panel.querySelector('[aria-current=true]').focus();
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
    menu.replaceChildren();
    if (!s.canSwitch) return;
    s.networks.forEach(net => {
      const btn = document.createElement('button');
      btn.className = 'network-item';
      btn.setAttribute('aria-current', net.current);
      btn.textContent = net.label;
      btn.onclick = () => {
        closePopover(true);
        if (!net.current) send('switch', net.address);
      };
      menu.append(btn);
    });
  }

  function renderRecent(s) {
    const list = byId('recentBody');
    byId('sentMeta').textContent = '共 ' + s.sentTotal + ' 条';
    byId('empty').hidden = s.recent.length !== 0;
    list.hidden = !s.recent.length;
    list.replaceChildren();
    s.recent.forEach(item => {
      const row = document.createElement('li');
      const preview = document.createElement('span');
      preview.className = 'recent-preview';
      preview.textContent = preview.title = item.preview;
      const meta = document.createElement('span');
      meta.className = 'recent-time';
      meta.textContent = item.time + ' · ' + item.length + ' 字';
      row.append(preview, meta);
      list.append(row);
    });
  }

  function applyState(s) {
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
    toast.textContent = message.message;
    toast.classList.toggle('is-error', message.error);
    toast.classList.add('is-visible');
    toastTimer = setTimeout(() => toast.classList.remove('is-visible'), message.error ? 4000 : 2100);
  }

  byId('btnMin').onclick = () => send('minimize');
  byId('btnClose').onclick = () => send('close');
  copy.onclick = () => send('copy');
  refresh.onclick = () => send('refresh');
  network.onclick = () => togglePopover(network);
  help.onclick = () => togglePopover(help);
  document.addEventListener('pointerdown', event => {
    document.body.classList.remove('keyboard');
    if (expanded && !expanded.contains(event.target) && !event.target.closest('.popover')) closePopover(false);
  });
  document.addEventListener('focusin', event => {
    if (expanded && event.target !== expanded && !event.target.closest('.popover')) closePopover(false);
  });
  document.addEventListener('keydown', event => {
    if (event.key === 'Tab' || event.key.startsWith('Arrow')) document.body.classList.add('keyboard');
    if (event.key === 'Escape') closePopover(true);
    if (expanded === network && ['ArrowUp', 'ArrowDown'].includes(event.key)) {
      event.preventDefault();
      const items = Array.from(menu.children);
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
    });
    send('ready');
  }
})();
