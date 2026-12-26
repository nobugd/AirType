(function () {
  'use strict';

  var MAX = 10000;
  var OFFLINE_MSG = '连不上电脑。请确认手机和电脑连在同一个 Wi-Fi。';
  var RECONNECT_MSG = '已重新连接电脑';
  var LIVE_NOTICE = '实时同步中，电脑输入框失焦后会自动停止。';
  var LIVE_IDLE_NOTICE = '实时同步已开启：在电脑上点一下输入框，再开始说话或打字。';
  var STOP_NOTICE = '已停止实时同步，可继续编辑后发送。';
  var INTRO_CLICK = '先口述，再点选电脑输入框。输入到电脑只填文字，提交会补按回车。';
  var INTRO_LIVE = '内容会同步到电脑输入框。失焦时暂停，草稿留在手机上。';

  var params = new URLSearchParams(window.location.search);
  var token = params.get('t') || '';

  var shell = document.getElementById('shell');
  var conn = document.getElementById('conn');
  var connText = document.getElementById('conn-text');
  var textarea = document.getElementById('text');
  var count = document.getElementById('count');
  var clearBtn = document.getElementById('clear');
  var modeToggle = document.getElementById('modeToggle');
  var modeLabel = document.getElementById('mode-label');
  var form = document.getElementById('composer');
  var sendBtn = document.getElementById('send');
  var sendLabel = document.getElementById('send-label');
  var introText = document.getElementById('intro-text');
  var noticeSlot = document.getElementById('noticeSlot');
  var notice = document.getElementById('notice');
  var noticeText = document.getElementById('notice-text');
  var noticeRetry = document.getElementById('notice-retry');
  var srStatus = document.getElementById('srStatus');
  var fatal = document.getElementById('fatal');
  var fatalCard = fatal.querySelector('.fatal-card');
  var fatalTitle = document.getElementById('fatal-title');
  var fatalText = document.getElementById('fatal-text');
  var undoBar = document.getElementById('undoBar');
  var undoBtn = document.getElementById('undoBtn');
  var modeSheet = document.getElementById('modeSheet');
  var modeSheetPanel = document.getElementById('modeSheetPanel');
  var modeSheetBackdrop = modeSheet.querySelector('.sheet-backdrop');
  var optionClick = modeSheetPanel.querySelector('.sheet-option[data-mode="click"]');
  var optionLive = modeSheetPanel.querySelector('.sheet-option[data-mode="live"]');

  var busy = false;
  var online = false;
  var liveMode = false;
  var sentState = false;
  var sentTimer = 0;
  var session = null;
  var pending = null;
  var verify = document.getElementById('verify');
  var needsReview = false;
  var syncTimer = 0;
  var maxTimer = 0;
  var syncHeartbeat = 0;
  var syncComposing = false;
  var enterBtn = document.getElementById('enter');
  var phraseBtn = document.getElementById('phrase');

  var pingInFlight = false;
  var pingSeq = 0;
  var activePingController = null;
  var pingTimer = 0;
  var noticeTimer = 0;
  var srTimer = 0;
  var currentNotice = { message: '', kind: '' };

  var undoBuffer = null;
  var undoTimer = 0;
  var undoHideTimer = 0;

  var sheetOpen = false;
  var sheetCloseTimer = 0;
  var sheetDrag = null;
  var suppressSheetClick = false;
  var suppressClickTimer = 0;
  var sheetSnapTimer = 0;
  var pressedButton = null;

  var reduceMotionQuery = window.matchMedia ? window.matchMedia('(prefers-reduced-motion: reduce)') : null;

  function prefersReduced() {
    return !!(reduceMotionQuery && reduceMotionQuery.matches);
  }

  function haptic(ms) {
    try {
      if (navigator && typeof navigator.vibrate === 'function') navigator.vibrate(ms);
    } catch (error) {}
  }

  function focusEl(el) {
    if (!el) return;
    try {
      el.focus({ preventScroll: true });
    } catch (error) {
      try { el.focus(); } catch (error2) {}
    }
  }

  function updateSlotState() {
    var tall = noticeSlot.classList.contains('is-undo-open') || noticeSlot.classList.contains('has-retry');
    shell.classList.toggle('slot-tall', tall);
  }

  function updateRetryVisibility() {
    var show = conn.getAttribute('data-state') === 'offline' && !!token && fatal.hidden;
    if (noticeRetry.hidden === show) noticeRetry.hidden = !show;
    if (notice.classList.contains('has-retry') !== show) notice.classList.toggle('has-retry', show);
    if (noticeSlot.classList.contains('has-retry') !== show) noticeSlot.classList.toggle('has-retry', show);
    updateSlotState();
  }

  function setNotice(message, kind, options) {
    options = options || {};
    message = message || '';
    kind = kind || '';
    if (currentNotice.message === message && currentNotice.kind === kind) {
      updateRetryVisibility();
      return;
    }
    if (noticeTimer) {
      clearTimeout(noticeTimer);
      noticeTimer = 0;
    }
    currentNotice = { message: message, kind: kind };
    if (noticeText.textContent !== message) noticeText.textContent = message;
    notice.className = 'notice' + (kind ? ' is-' + kind : '') + (message ? ' has-message' : '');
    if (noticeSlot.classList.contains('has-message') !== !!message) {
      noticeSlot.classList.toggle('has-message', !!message);
    }
    updateRetryVisibility();
    if (message && options.autoClear) {
      noticeTimer = setTimeout(function () {
        noticeTimer = 0;
        if (currentNotice.message === message && currentNotice.kind === kind) {
          setNotice('', '');
        }
      }, options.autoClear);
    }
  }

  function announce(message) {
    if (!srStatus) return;
    if (srTimer) {
      clearTimeout(srTimer);
      srTimer = 0;
    }
    srStatus.textContent = '';
    srTimer = setTimeout(function () {
      srTimer = 0;
      srStatus.textContent = message;
    }, 40);
  }

  function setConn(state) {
    var previous = conn.getAttribute('data-state');
    online = state === 'online';
    if (previous === state) {
      updateRetryVisibility();
      return;
    }
    conn.setAttribute('data-state', state);
    connText.textContent = state === 'online' ? '已连接' : state === 'offline' ? '未连接' : '连接中';
    updateRetryVisibility();
    if (state === 'offline' && fatal.hidden) {
      if (!currentNotice.message || currentNotice.kind !== 'error') {
        setNotice(OFFLINE_MSG, 'error');
      }
    } else if (state === 'online' && previous === 'offline' && fatal.hidden) {
      if (!currentNotice.message || currentNotice.message === OFFLINE_MSG) {
        setNotice(RECONNECT_MSG, 'success', { autoClear: 2200 });
      }
    }
    schedulePing();
  }

  function clearPingTimer() {
    if (pingTimer) {
      clearTimeout(pingTimer);
      pingTimer = 0;
    }
  }

  // Online pages heartbeat every 5s so the desktop knows the phone is present.
  // Offline pages retry every 3s, and only while the page is actually visible.
  function schedulePing() {
    clearPingTimer();
    if (!token || !fatal.hidden || document.hidden) return;
    var delay = online ? 5000 : 3000;
    pingTimer = setTimeout(function () {
      pingTimer = 0;
      if (document.hidden || !fatal.hidden) return;
      if (pingInFlight || (session && session.version && !syncComposing && online)) {
        schedulePing();
        return;
      }
      ping(false);
    }, delay);
  }

  function formatNumber(value) {
    return String(value).replace(/\B(?=(\d{3})+(?!\d))/g, ',');
  }

  function updateCount() {
    var length = textarea.value.length;
    if (length === 0) {
      if (!count.hidden) count.hidden = true;
      if (count.textContent) count.textContent = '';
    } else {
      var nextCount = formatNumber(length) + ' / 10,000';
      if (count.hidden) count.hidden = false;
      if (count.textContent !== nextCount) count.textContent = nextCount;
    }
    count.classList.toggle('is-near', length >= MAX * 0.9);
    clearBtn.hidden = length === 0;
    clearBtn.disabled = busy;
  }

  function updateSendState() {
    var empty = textarea.value.trim().length === 0;
    var nextIntro = liveMode ? INTRO_LIVE : INTRO_CLICK;
    if (introText && introText.textContent !== nextIntro) introText.textContent = nextIntro;
    if (modeLabel) modeLabel.textContent = liveMode ? '实时同步' : '点击发送';
    textarea.setAttribute('enterkeyhint', 'send');
    if (modeToggle) {
      modeToggle.classList.toggle('is-live', liveMode);
      modeToggle.disabled = busy;
      modeToggle.setAttribute('aria-label', '发送模式：' + (liveMode ? '实时同步' : '点击发送') + '，点击更改');
    }
    form.classList.toggle('is-live', liveMode);
    sendLabel.textContent = busy ? '输入中…' : liveMode ? '停止同步' : sentState ? '已输入' : '输入到电脑';
    sendBtn.disabled = busy || (!liveMode && (sentState || empty));
    enterBtn.disabled = busy || empty;
    phraseBtn.hidden = liveMode;
    previous.disabled = liveMode || busy;
    sendBtn.classList.toggle('is-live', liveMode);
    sendBtn.classList.toggle('is-busy', busy && !liveMode);
    sendBtn.classList.toggle('is-sent', sentState && !liveMode);
    sendBtn.setAttribute('aria-busy', busy ? 'true' : 'false');
  }

  function refreshUi() {
    updateCount();
    updateSendState();
  }

  function clearSentState() {
    if (sentTimer) {
      clearTimeout(sentTimer);
      sentTimer = 0;
    }
    sentState = false;
  }

  function showSent() {
    clearSentState();
    sentState = true;
    refreshUi();
    sentTimer = setTimeout(function () {
      sentTimer = 0;
      sentState = false;
      refreshUi();
    }, 1400);
  }

  function setBusy(value) {
    if (value) clearSentState();
    busy = value;
    refreshUi();
  }

  function abortActivePing() {
    if (!activePingController) return;
    try { activePingController.abort(); } catch (error) {}
    activePingController = null;
  }

  function showFatal(title, text) {
    clearPingTimer();
    abortActivePing();
    clearSentState();
    if (sheetOpen) closeModeSheet(false);
    if (phrases.open) phrases.close();
    if (review.open) review.close();
    if (verify.open) verify.close();
    if (liveMode) endSession(false);
    var drafts = backups.concat([pending && pending.text, textarea.value, undoTimer && undoBuffer && undoBuffer.value]).filter(Boolean);
    document.getElementById('expiredDraft').value = drafts.join('\n\n');
    document.getElementById('expiredTools').hidden = !drafts.length;
    fatalTitle.textContent = title;
    fatalText.textContent = text;
    fatal.hidden = false;
    shell.hidden = true;
    setConn('offline');
    refreshUi();
    focusEl(fatalCard);
  }

  function showExpired() {
    showFatal('二维码已失效', '电脑上的二维码已经刷新，当前连接已失效。');
  }

  function fitViewport() {
    var viewport = window.visualViewport;
    var height = viewport && viewport.scale === 1 ? viewport.height : window.innerHeight;
    shell.style.height = Math.floor(height) + 'px';
    shell.classList.toggle('compact', height < 500);
    shell.classList.toggle('ultra-compact', height < 256);
  }

  function readJson(response) {
    return response.json().catch(function () {
      return null;
    });
  }

  async function ping(reportOffline, manual) {
    if (!token || !fatal.hidden) return false;
    if (pingInFlight && !manual) return false;
    var seq = ++pingSeq;
    if (manual) {
      abortActivePing();
      noticeRetry.disabled = true;
    }
    var controller = typeof AbortController === 'function' ? new AbortController() : null;
    var deadline = controller && setTimeout(function () { controller.abort(); }, 6000);
    activePingController = controller;
    pingInFlight = true;
    clearPingTimer();
    try {
      var options = {
        method: 'POST',
        headers: { 'X-Token': token, 'X-Check-Focus': '1' },
        cache: 'no-store'
      };
      if (controller) options.signal = controller.signal;
      var response = await fetch('/api/ping', options);
      if (seq !== pingSeq || !fatal.hidden) return false;

      if (response.status === 401) {
        showExpired();
        return false;
      }
      if (!response.ok) {
        throw new Error('ping failed');
      }

      var info = await readJson(response);
      if (seq !== pingSeq || !fatal.hidden) return false;
      setConn('online');
      if (!liveMode && info && typeof info.ready === 'boolean') {
        connText.textContent = info.ready ? '输入框就绪' : '已连接 · 待定位';
      }
      return true;
    } catch (error) {
      if (seq !== pingSeq) return false;
      if (!fatal.hidden) return false;
      setConn('offline');
      if (reportOffline) {
        setNotice(OFFLINE_MSG, 'error');
      }
      return false;
    } finally {
      if (deadline) clearTimeout(deadline);
      if (seq === pingSeq) {
        pingInFlight = false;
        activePingController = null;
        if (manual) noticeRetry.disabled = false;
        schedulePing();
      }
    }
  }

  // Stop the button taking focus before click. Keeping the original editing
  // session alive avoids dismissing the IME and resizing the visual viewport.
  // While an IME composition is live the default blur is allowed to commit it.
  function keepEditing(event) {
    if (syncComposing) return;
    if (document.activeElement === textarea && event.button === 0) event.preventDefault();
  }
  [sendBtn, enterBtn, clearBtn, modeToggle, undoBtn, phraseBtn].forEach(function (button) {
    if (!button) return;
    button.addEventListener('pointerdown', keepEditing);
    button.addEventListener('mousedown', keepEditing);
  });

  // Pointer-driven press state: gives every button a crisp 100ms press and a
  // spring release, while keyboard activation stays motion-free.
  function closestButton(node) {
    while (node && node.nodeType === 1) {
      if (node.tagName === 'BUTTON') return node;
      node = node.parentNode;
    }
    return null;
  }
  function releasePress() {
    if (!pressedButton) return;
    pressedButton.classList.remove('is-pressed');
    pressedButton = null;
  }
  document.addEventListener('pointerdown', function (event) {
    if (event.pointerType === 'mouse' && event.button !== 0) return;
    var button = closestButton(event.target);
    if (!button || button.disabled) return;
    releasePress();
    pressedButton = button;
    button.classList.add('is-pressed');
  }, true);
  document.addEventListener('pointerup', releasePress, true);
  document.addEventListener('pointercancel', releasePress, true);
  window.addEventListener('blur', releasePress);

  // Clear undo ---------------------------------------------------------------

  function showUndo() {
    if (undoTimer) {
      clearTimeout(undoTimer);
      undoTimer = 0;
    }
    if (undoHideTimer) {
      clearTimeout(undoHideTimer);
      undoHideTimer = 0;
    }
    noticeSlot.classList.add('is-undo-open');
    updateSlotState();
    undoBar.hidden = false;
    void undoBar.offsetWidth;
    undoBar.classList.add('is-open');
    undoTimer = setTimeout(function () {
      undoTimer = 0;
      undoBuffer = null;
      hideUndo(false);
    }, 5000);
  }

  function finishHideUndo() {
    undoBar.hidden = true;
    noticeSlot.classList.remove('is-undo-open');
    updateSlotState();
  }

  function hideUndo(immediate) {
    if (undoTimer) {
      clearTimeout(undoTimer);
      undoTimer = 0;
    }
    if (undoHideTimer) {
      clearTimeout(undoHideTimer);
      undoHideTimer = 0;
    }
    undoBar.classList.remove('is-open');
    if (immediate || prefersReduced()) {
      finishHideUndo();
      return;
    }
    undoHideTimer = setTimeout(function () {
      undoHideTimer = 0;
      if (!undoBar.classList.contains('is-open')) finishHideUndo();
    }, 200);
  }

  function cancelUndo() {
    undoBuffer = null;
    if (!undoBar.hidden || undoTimer) hideUndo(false);
  }

  function restoreUndo() {
    if (!undoBuffer) return;
    var buffer = undoBuffer;
    undoBuffer = null;
    hideUndo(false);
    textarea.value = buffer.value;
    needsReview = buffer.review;
    if (sentState) clearSentState();
    refreshUi();
    if (liveMode) {
      queueSync();
    } else if (online) {
      setNotice('', '');
    }
    focusEl(textarea);
    try {
      textarea.setSelectionRange(buffer.start, buffer.end);
    } catch (error) {}
  }

  if (undoBtn) {
    undoBtn.addEventListener('click', restoreUndo);
  }

  // Mode sheet ---------------------------------------------------------------

  function syncSheetSelection() {
    var clickSelected = !liveMode;
    if (optionClick) {
      optionClick.classList.toggle('is-selected', clickSelected);
      optionClick.setAttribute('aria-checked', clickSelected ? 'true' : 'false');
    }
    if (optionLive) {
      optionLive.classList.toggle('is-selected', !clickSelected);
      optionLive.setAttribute('aria-checked', !clickSelected ? 'true' : 'false');
    }
  }

  function resetSheetDragStyles() {
    modeSheet.classList.remove('is-dragging');
    modeSheetPanel.classList.remove('is-dragging', 'is-snapping');
    modeSheetPanel.style.transform = '';
    if (modeSheetBackdrop) modeSheetBackdrop.style.opacity = '';
  }

  function cancelSheetDrag() {
    if (!sheetDrag) return;
    var drag = sheetDrag;
    sheetDrag = null;
    if (suppressClickTimer) {
      clearTimeout(suppressClickTimer);
      suppressClickTimer = 0;
    }
    suppressSheetClick = false;
    try {
      if (modeSheetPanel.hasPointerCapture && modeSheetPanel.hasPointerCapture(drag.id)) {
        modeSheetPanel.releasePointerCapture(drag.id);
      }
    } catch (error) {}
    resetSheetDragStyles();
  }

  function updateSheetDragClass() {
    if (!modeSheetPanel || !sheetOpen) return;
    modeSheetPanel.classList.toggle('sheet-can-drag', modeSheetPanel.scrollHeight <= modeSheetPanel.clientHeight + 2);
  }

  function setShellInert(inert) {
    if (inert) {
      shell.setAttribute('inert', '');
      shell.setAttribute('aria-hidden', 'true');
    } else {
      shell.removeAttribute('inert');
      shell.removeAttribute('aria-hidden');
    }
  }

  function openModeSheet() {
    if (sheetOpen || busy || syncComposing) return;
    if (sheetCloseTimer) {
      clearTimeout(sheetCloseTimer);
      sheetCloseTimer = 0;
    }
    syncSheetSelection();
    sheetOpen = true;
    cancelSheetDrag();
    modeSheet.hidden = false;
    modeToggle.setAttribute('aria-expanded', 'true');
    void modeSheet.offsetHeight;
    updateSheetDragClass();
    modeSheet.classList.add('is-open');
    var selected = liveMode ? optionLive : optionClick;
    focusEl(selected);
    setShellInert(true);
  }

  function closeModeSheet(restoreFocus) {
    if (!sheetOpen) return;
    sheetOpen = false;
    cancelSheetDrag();
    setShellInert(false);
    if (sheetSnapTimer) {
      clearTimeout(sheetSnapTimer);
      sheetSnapTimer = 0;
    }
    modeSheetPanel.classList.remove('is-snapping');
    modeSheet.classList.remove('is-open');
    modeToggle.setAttribute('aria-expanded', 'false');
    if (sheetCloseTimer) clearTimeout(sheetCloseTimer);
    sheetCloseTimer = setTimeout(function () {
      sheetCloseTimer = 0;
      if (!sheetOpen) {
        modeSheet.hidden = true;
        resetSheetDragStyles();
      }
    }, prefersReduced() ? 180 : 290);
    if (restoreFocus) focusEl(modeToggle);
  }

  function isSheetDragSurface(target) {
    var node = target;
    while (node && node !== modeSheetPanel) {
      if (node.classList && (node.classList.contains('sheet-grabber') || node.classList.contains('sheet-sub'))) return true;
      if (node.tagName === 'H2') return true;
      node = node.parentNode;
    }
    return target === modeSheetPanel;
  }

  function dampSheetOffset(dy) {
    if (dy >= 0) return dy;
    return -Math.pow(-dy, 0.82) * 0.7;
  }

  function onSheetPointerDown(event) {
    if (!sheetOpen || prefersReduced() || sheetDrag) return;
    if (event.pointerType === 'mouse' && event.button !== 0) return;
    var canDragAll = modeSheetPanel.classList.contains('sheet-can-drag');
    if (!canDragAll && !isSheetDragSurface(event.target)) return;
    if (!canDragAll && modeSheetPanel.scrollTop > 0) return;
    sheetDrag = {
      id: event.pointerId,
      startX: event.clientX,
      startY: event.clientY,
      lastY: event.clientY,
      lastTime: Date.now(),
      velocity: 0,
      dragging: false,
      ty: 0,
      height: modeSheetPanel.offsetHeight || 1
    };
  }

  function onSheetPointerMove(event) {
    if (!sheetDrag || event.pointerId !== sheetDrag.id) return;
    var dy = event.clientY - sheetDrag.startY;
    var dx = event.clientX - sheetDrag.startX;
    if (!sheetDrag.dragging) {
      if (Math.abs(dx) > 12 && Math.abs(dx) > Math.abs(dy)) {
        sheetDrag = null;
        return;
      }
      if (Math.abs(dy) <= 6) return;
      sheetDrag.dragging = true;
      sheetDrag.height = modeSheetPanel.offsetHeight || 1;
      sheetDrag.lastY = event.clientY;
      sheetDrag.lastTime = Date.now();
      modeSheetPanel.classList.remove('is-snapping');
      modeSheetPanel.classList.add('is-dragging');
      modeSheet.classList.add('is-dragging');
      try { modeSheetPanel.setPointerCapture(event.pointerId); } catch (error) {}
      suppressSheetClick = true;
      if (suppressClickTimer) {
        clearTimeout(suppressClickTimer);
        suppressClickTimer = 0;
      }
    }
    if (event.cancelable) event.preventDefault();
    var now = Date.now();
    var elapsed = now - sheetDrag.lastTime;
    if (elapsed > 0) {
      var instant = (event.clientY - sheetDrag.lastY) / elapsed;
      sheetDrag.velocity = sheetDrag.velocity * 0.6 + instant * 0.4;
      sheetDrag.lastY = event.clientY;
      sheetDrag.lastTime = now;
    }
    var offset = dampSheetOffset(dy);
    sheetDrag.ty = offset;
    modeSheetPanel.style.transform = 'translate3d(0, ' + offset.toFixed(2) + 'px, 0)';
    if (modeSheetBackdrop) {
      var progress = Math.max(0, Math.min(1, offset / (sheetDrag.height * 0.9)));
      modeSheetBackdrop.style.opacity = String(1 - progress);
    }
  }

  function onSheetPointerEnd(event) {
    if (!sheetDrag || (event && event.pointerId !== sheetDrag.id)) return;
    var drag = sheetDrag;
    sheetDrag = null;
    if (!drag.dragging) return;
    try {
      if (modeSheetPanel.hasPointerCapture && modeSheetPanel.hasPointerCapture(drag.id)) {
        modeSheetPanel.releasePointerCapture(drag.id);
      }
    } catch (error) {}
    if (Date.now() - drag.lastTime > 120) drag.velocity = 0;
    var height = drag.height || modeSheetPanel.offsetHeight || 1;
    var distanceThreshold = Math.max(72, Math.min(height * 0.26, 140));
    var shouldClose = drag.ty >= distanceThreshold || (drag.velocity > 0.5 && drag.ty > 6);
    modeSheet.classList.remove('is-dragging');
    modeSheetPanel.classList.remove('is-dragging');
    // Swallow the synthetic click that follows a drag release. If the browser
    // never emits one (pointercancel), clear the guard shortly afterwards.
    if (suppressClickTimer) clearTimeout(suppressClickTimer);
    suppressClickTimer = setTimeout(function () {
      suppressClickTimer = 0;
      suppressSheetClick = false;
    }, 400);
    if (shouldClose) {
      closeModeSheet(true);
      // Transition from the dragged offset to the off-screen rest position.
      modeSheetPanel.style.transform = '';
      if (modeSheetBackdrop) modeSheetBackdrop.style.opacity = '';
      return;
    }
    modeSheetPanel.classList.add('is-snapping');
    void modeSheetPanel.offsetHeight;
    modeSheetPanel.style.transform = '';
    if (modeSheetBackdrop) modeSheetBackdrop.style.opacity = '';
    if (sheetSnapTimer) clearTimeout(sheetSnapTimer);
    sheetSnapTimer = setTimeout(function () {
      sheetSnapTimer = 0;
      if (sheetOpen) modeSheetPanel.classList.remove('is-snapping');
    }, 300);
  }

  if (modeToggle) {
    modeToggle.addEventListener('click', function () {
      if (syncComposing) {
        focusEl(textarea);
        return;
      }
      if (sheetOpen) {
        closeModeSheet(true);
      } else {
        openModeSheet();
      }
    });
  }

  if (modeSheet) {
    modeSheet.addEventListener('click', function (event) {
      if (!sheetOpen) return;
      var node = event.target;
      var closeEl = null;
      var optionEl = null;
      while (node && node !== modeSheet) {
        if (node.getAttribute) {
          if (!closeEl && node.hasAttribute('data-sheet-close')) closeEl = node;
          if (!optionEl && node.hasAttribute('data-mode')) optionEl = node;
        }
        node = node.parentNode;
      }
      if (optionEl) {
        var wantLive = optionEl.getAttribute('data-mode') === 'live';
        closeModeSheet(true);
        if (wantLive !== liveMode) toggleMode();
        return;
      }
      if (closeEl) closeModeSheet(true);
    });
  }

  if (modeSheet) {
    modeSheet.addEventListener('click', function (event) {
      if (!suppressSheetClick) return;
      suppressSheetClick = false;
      if (suppressClickTimer) {
        clearTimeout(suppressClickTimer);
        suppressClickTimer = 0;
      }
      event.preventDefault();
      event.stopPropagation();
    }, true);
    modeSheetPanel.addEventListener('pointerdown', onSheetPointerDown);
    document.addEventListener('pointermove', onSheetPointerMove, { passive: false });
    document.addEventListener('pointerup', onSheetPointerEnd);
    document.addEventListener('pointercancel', onSheetPointerEnd);
  }

  if (modeSheetPanel) {
    modeSheetPanel.addEventListener('keydown', function (event) {
      if (event.key !== 'ArrowDown' && event.key !== 'ArrowUp') return;
      if (document.activeElement !== optionClick && document.activeElement !== optionLive) return;
      event.preventDefault();
      focusEl(document.activeElement === optionClick ? optionLive : optionClick);
    });
  }

  document.addEventListener('keydown', function (event) {
    if (!sheetOpen) return;
    if (event.key === 'Escape' || event.key === 'Esc') {
      event.preventDefault();
      closeModeSheet(true);
      return;
    }
    if (event.key !== 'Tab') return;
    var focusables = modeSheetPanel.querySelectorAll('button:not([disabled]):not([tabindex="-1"])');
    if (!focusables.length) return;
    var first = focusables[0];
    var last = focusables[focusables.length - 1];
    var active = document.activeElement;
    if (event.shiftKey && (active === first || !modeSheetPanel.contains(active))) {
      event.preventDefault();
      focusEl(last);
    } else if (!event.shiftKey && (active === last || !modeSheetPanel.contains(active))) {
      event.preventDefault();
      focusEl(first);
    }
  });

  // A pending submission owns its immutable text. The editor already holds the next draft.
  function newId() {
    var random = new Uint32Array(4);
    if (window.crypto && window.crypto.getRandomValues) {
      window.crypto.getRandomValues(random);
      return Array.from(random, function (n) { return n.toString(36); }).join('-');
    }
    return Date.now().toString(36) + '-' + Math.random().toString(36).slice(2);
  }

  async function post(path, headers, body) {
    var controller = typeof AbortController === 'function' ? new AbortController() : null;
    var timeout = controller && setTimeout(function () { controller.abort(); }, 10000);
    try {
      var response = await fetch(path, {
        method: 'POST', cache: 'no-store', body: body,
        signal: controller ? controller.signal : undefined,
        headers: Object.assign({
          'Content-Type': 'text/plain;charset=UTF-8', 'X-Token': token, 'X-Request-Id': newId()
        }, headers)
      });
      var data = await readJson(response);
      if (!response.ok || !data || !data.ok || data.ended) {
        var failure = new Error((data && data.error) || '输入中断，请先核对电脑内容。');
        failure.status = response.status;
        throw failure;
      }
      return data;
    } finally {
      if (timeout) clearTimeout(timeout);
    }
  }

  function patch(before, after) {
    var prefix = 0, suffix = 0, limit = Math.min(before.length, after.length);
    while (prefix < limit && before[prefix] === after[prefix]) prefix++;
    if (prefix && /[\uD800-\uDBFF]/.test(before[prefix - 1])) prefix--;
    while (suffix < limit - prefix && before[before.length - 1 - suffix] === after[after.length - 1 - suffix]) suffix++;
    if (suffix && /[\uDC00-\uDFFF]/.test(before[before.length - suffix])) suffix--;
    return {prefix: prefix, suffix: suffix, text: after.slice(prefix, after.length - suffix)};
  }

  function syncRequest(session, action, value) {
    var delta = action === 'check' || action === 'abort'
      ? {prefix: 0, suffix: 0, text: ''} : patch(session.text, value);
    return post('/api/sync', {
      'X-Sync-Session': session.id, 'X-Sync-Action': action, 'X-Sync-Version': String(session.version),
      'X-Sync-Prefix': String(delta.prefix), 'X-Sync-Suffix': String(delta.suffix)
    }, delta.text);
  }

  function resetTimer() {
    clearTimeout(syncTimer);
    clearTimeout(maxTimer);
    syncTimer = maxTimer = 0;
  }

  function endSession(abort) {
    resetTimer();
    clearInterval(syncHeartbeat);
    var old = session;
    session = null;
    liveMode = false;
    if (abort && old) syncRequest(old, 'abort', '').catch(function () {});
    if (sheetOpen) closeModeSheet(false);
    refreshUi();
  }

  function recover(error) {
    var failed = pending;
    pending = null;
    var uncertain = (session && session.version > 0) || !error.status ||
      error.status >= 500 || error.status === 422 || error.status === 200;
    if (liveMode) endSession(error.status !== 401);
    var recovery;
    if (failed && failed.text) {
      if (textarea.value || syncComposing) {
        recovery = failed.text;
      } else {
        textarea.value = failed.text;
      }
    }
    setBusy(false);
    if (recovery) backups.push(recovery);
    else if (uncertain && textarea.value) needsReview = true;
    if (error.status === 401) {
      showExpired();
      return;
    }
    setConn(error.status ? 'online' : 'offline');
    haptic(12);
    var message = error.status ? error.message : '回执未收到，可能已输入，请先核对电脑。';
    setNotice(message, 'error');
    if (recovery) {
      if (phrases.open) phrases.close();
      if (syncComposing) updatePrevious();
      else openRecovery();
    }
  }

  function queueSync() {
    if (!liveMode || busy || syncComposing || document.hidden || session.inFlight) return;
    clearTimeout(syncTimer);
    syncTimer = setTimeout(function () { flushSync(false); }, session.version ? 85 : 0);
    if (!maxTimer) maxTimer = setTimeout(function () { flushSync(false); }, 220);
  }

  async function flushSync(check) {
    var active = session;
    if (!active || active.inFlight) return;
    if (!pending && (syncComposing || document.hidden)) return;
    if (check && !active.version) return;
    if (check && active.text !== textarea.value) return;
    resetTimer();
    var job = pending;
    var action = job ? job.action : check ? 'check' : 'update';
    var value = job ? job.text : textarea.value;
    if (action === 'update' && value === active.text) return;
    active.inFlight = true;
    try {
      var data = await syncRequest(active, action, value);
      if (active !== session) return;
      if (data.version !== active.version + (action === 'check' ? 0 : 1)) {
        throw new Error('同步版本不一致');
      }
      active.version = data.version;
      if (action !== 'check') active.text = action === 'enter' ? '' : value;
      setConn('online');
      if (job) {
        pending = null;
        setBusy(false);
        if (action === 'stop') endSession(false);
        setNotice(action === 'stop' ? '已停止同步' : '已向电脑发送回车', 'success', {autoClear: 1800});
        haptic(8);
      } else if (action !== 'check') {
        setNotice(LIVE_NOTICE, 'success');
      }
    } catch (error) {
      if (active === session) recover(error);
    } finally {
      active.inFlight = false;
      if (active === session) {
        if (pending) flushSync(false);
        else if (active.text !== textarea.value) queueSync();
      }
    }
  }

  function toggleMode() {
    if (busy || syncComposing) return;
    if (!liveMode && needsReview && textarea.value) { verify.showModal(); return; }
    if (liveMode) {
      submit('stop');
      return;
    }
    clearSentState();
    cancelUndo();
    if (online) connText.textContent = '已连接';
    session = {id: newId(), version: 0, text: '', inFlight: false};
    liveMode = true;
    refreshUi();
    setNotice(LIVE_IDLE_NOTICE, '');
    syncHeartbeat = setInterval(function () { flushSync(true); }, 1000);
    if (textarea.value) flushSync(false);
    focusEl(textarea);
  }

  async function submit(action) {
    if (busy || syncComposing || !fatal.hidden) return;
    var value = textarea.value;
    if (needsReview && value) { verify.showModal(); return; }
    if (action === 'stop' && !session.version && !session.inFlight) {
      endSession(false);
      setNotice(STOP_NOTICE, '');
      return;
    }
    if (!value.trim() && action !== 'stop') return;
    if (value.length > MAX) {
      setNotice('内容过长，请分段输入。', 'error');
      return;
    }
    cancelUndo();
    resetTimer();
    pending = {action: action, text: value};
    textarea.value = '';
    setBusy(true);
    setNotice('正在输入，可继续写下一条。', '');
    if (liveMode) {
      flushSync(false);
      return;
    }
    try {
      await post('/api/send', {'X-Press-Enter': action === 'enter' ? '1' : '0'}, value);
      if (!fatal.hidden) return;
      pending = null;
      setBusy(false);
      setConn('online');
      var message = action === 'enter' ? '已输入并向电脑发送回车' : '已向电脑输入文字';
      setNotice(message, 'success', {autoClear: 1500});
      announce(message);
      if (!textarea.value) showSent();
      haptic(8);
    } catch (error) {
      if (fatal.hidden) recover(error);
    }
  }

  form.addEventListener('submit', function (event) {
    event.preventDefault();
    submit(liveMode ? 'stop' : 'send');
  });
  enterBtn.addEventListener('click', function () { submit('enter'); });
  textarea.addEventListener('input', function () {
    clearSentState();
    cancelUndo();
    refreshUi();
    if (!textarea.value) needsReview = false;
    if (liveMode) queueSync();
    else if (online && !busy && !needsReview) setNotice('', '');
  });
  textarea.addEventListener('compositionstart', function () {
    syncComposing = true;
    resetTimer();
  });
  textarea.addEventListener('compositionend', function () {
    syncComposing = false;
    refreshUi();
    queueSync();
  });
  textarea.addEventListener('keydown', function (event) {
    if (syncComposing || event.isComposing || event.keyCode === 229 ||
        (event.key !== 'Enter' && event.keyCode !== 13) || event.shiftKey || event.altKey) return;
    event.preventDefault();
    if (!event.repeat) submit('enter');
  });
  clearBtn.addEventListener('click', function () {
    if (syncComposing || busy || !textarea.value) return;
    undoBuffer = {value: textarea.value, start: textarea.selectionStart, end: textarea.selectionEnd, review: needsReview};
    needsReview = false;
    textarea.value = '';
    clearSentState();
    refreshUi();
    queueSync();
    showUndo();
    focusEl(textarea);
  });

  document.getElementById('keepEditing').addEventListener('click', function () { verify.close(); });
  document.getElementById('checked').addEventListener('click', function () {
    verify.close();
    needsReview = false;
    setNotice('请确认目标后再次操作。', '');
  });

  // Only explicitly saved phrases persist. Failed messages stay in this page's memory.
  var backups = [];
  var previous = document.getElementById('previous');
  var review = document.getElementById('review');
  function updatePrevious() {
    previous.hidden = !backups.length;
    previous.textContent = '待核对 ' + backups.length;
  }
  function openRecovery() {
    updatePrevious();
    if (!backups.length) return;
    document.getElementById('backup').value = backups[backups.length - 1];
    if (!review.open) review.showModal();
  }
  previous.addEventListener('click', openRecovery);
  document.getElementById('restore').addEventListener('click', function () {
    if (busy || liveMode || syncComposing) return;
    var old = textarea.value;
    textarea.value = backups.pop();
    needsReview = false;
    if (old) backups.push(old);
    updatePrevious();
    review.close();
    clearSentState();
    cancelUndo();
    refreshUi();
    focusEl(textarea);
  });
  document.getElementById('discard').addEventListener('click', function () {
    backups.pop();
    openRecovery();
    if (!backups.length) review.close();
  });
  ['backup', 'expiredDraft'].forEach(function (key) {
    var button = document.getElementById(key + 'Copy');
    button.addEventListener('click', function () {
      var field = document.getElementById(key);
      focusEl(field);
      field.select();
      try { button.textContent = document.execCommand('copy') ? '已复制' : '请长按复制'; }
      catch (error) { button.textContent = '请长按复制'; }
      setTimeout(function () { button.textContent = '复制'; }, 1600);
    });
  });

  var phrases = document.getElementById('phrases');
  var phraseList = document.getElementById('phraseList');
  var builtins = ['继续执行，完成后请自行检查并汇报结果。', '请审查当前改动，按严重程度列出问题和修复建议。', '请补充边界测试并运行验证。', '请总结本次修改、验证结果和剩余风险。'];
  var saved = [];
  try {
    var stored = JSON.parse(localStorage.getItem('airtype.phrases') || '[]');
    if (Array.isArray(stored)) saved = stored.filter(function (s) {
      return typeof s === 'string' && s.length <= MAX && s.trim();
    }).slice(0, 20);
  } catch (error) {}
  function savePhrases() {
    try { localStorage.setItem('airtype.phrases', JSON.stringify(saved)); }
    catch (error) {
      document.getElementById('phraseHint').textContent = '浏览器不允许保存，改动仅本页有效。';
    }
    renderPhrases();
  }
  function renderPhrases() {
    phraseList.replaceChildren();
    saved.concat(builtins).forEach(function (phrase, i) {
      var row = document.createElement('div');
      var button = document.createElement('button');
      button.textContent = phrase;
      button.addEventListener('click', function () {
        var start = textarea.selectionStart, end = textarea.selectionEnd;
        if (textarea.value.length - (end - start) + phrase.length > MAX) {
          document.getElementById('phraseHint').textContent = '插入后超过 10,000 字，请先缩短草稿。';
          return;
        }
        textarea.setRangeText(phrase, start, end, 'end');
        phrases.close();
        textarea.dispatchEvent(new Event('input'));
        focusEl(textarea);
      });
      row.appendChild(button);
      if (i < saved.length) {
        var remove = document.createElement('button');
        remove.textContent = '移除';
        remove.addEventListener('click', function () { saved.splice(i, 1); savePhrases(); });
        row.appendChild(remove);
      }
      phraseList.appendChild(row);
    });
    document.getElementById('savePhrase').disabled = !textarea.value.trim() ||
      saved.indexOf(textarea.value) !== -1 || saved.length >= 20;
  }
  phraseBtn.addEventListener('click', function () {
    if (syncComposing || liveMode) return;
    renderPhrases();
    phrases.showModal();
  });
  document.getElementById('savePhrase').addEventListener('click', function () {
    saved.unshift(textarea.value);
    savePhrases();
  });
  document.getElementById('closePhrases').addEventListener('click', function () { phrases.close(); });
  document.getElementById('closeReview').addEventListener('click', function () { review.close(); });

  noticeRetry.addEventListener('click', function () {
    ping(true, true);
  });

  function onViewportChange() {
    fitViewport();
    updateSheetDragClass();
  }
  window.addEventListener('resize', onViewportChange);
  if (window.visualViewport) window.visualViewport.addEventListener('resize', onViewportChange);

  document.addEventListener('visibilitychange', function () {
    if (document.hidden) {
      clearPingTimer();
      return;
    }
    if (token && fatal.hidden) {
      if (!pingInFlight) {
        ping(false);
      } else {
        schedulePing();
      }
    }
    if (session && session.version && !session.inFlight && session.text !== textarea.value) {
      endSession(true);
      needsReview = !!textarea.value;
      setNotice('已暂停，草稿有未同步的改动，请核对电脑。', 'error');
    } else if (session && session.version) flushSync(true);
    else if (session && !session.inFlight && textarea.value) {
      endSession(false);
      setNotice('回到页面后请重新确认输入位置。', '');
    }
  });

  refreshUi();
  fitViewport();

  if (!token) {
    showFatal('请重新扫描二维码', '这个页面缺少配对信息。请重新扫描电脑上的二维码。');
    return;
  }

  ping(true);
})();
