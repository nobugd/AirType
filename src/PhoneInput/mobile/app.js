(function () {
  'use strict';

  var MAX = 10000;
  var OFFLINE_MSG = '连不上电脑。请确认手机和电脑连在同一个 Wi-Fi。';
  var RECONNECT_MSG = '已重新连接电脑';
  var LIVE_NOTICE = '实时同步中，电脑输入框失焦后会自动停止。';
  var LIVE_IDLE_NOTICE = '实时同步已开启：在电脑上点一下输入框，再开始说话或打字。';
  var STOP_NOTICE = '已停止实时同步，可继续编辑后发送。';
  var INTRO_CLICK = '点一下电脑输入框，再用手机键盘的麦克风口述。写完后点下方发送，或按回车。';
  var INTRO_LIVE = '点一下电脑输入框，输入会实时同步过去。电脑输入框失焦后会自动停止。';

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
  var syncSession = '';
  var syncEpoch = 0;
  var syncStarted = false;
  var syncLastSent = '';
  var syncInFlight = false;
  var syncDirty = false;
  var syncSendPending = false;
  var syncStopPending = false;
  var liveStopping = false;
  var syncTimer = 0;
  var syncHeartbeat = 0;
  var syncComposing = false;
  var submitWithEnter = false;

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
      if (!currentNotice.message || currentNotice.kind === 'error') {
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
      if (pingInFlight) {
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

  function isSendLocked() {
    return !liveMode && (busy || sentState);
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
    sendLabel.textContent = liveMode ? '停止实时同步' : busy ? '正在发送…' : sentState ? '已发送' : '发送到电脑';
    sendBtn.disabled = liveMode ? false : (busy || sentState || empty);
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
    undoBuffer = null;
    hideUndo(true);
    if (sheetOpen) closeModeSheet(false);
    if (liveMode) {
      var session = syncSession;
      liveMode = false;
      syncEpoch++;
      clearSyncTimers();
      syncInFlight = false;
      syncStarted = false;
      syncLastSent = '';
      syncDirty = false;
      syncSession = '';
      if (session) sendSyncStop(session);
    }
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
    if (!token) return false;
    if (pingInFlight && !manual) return false;
    var seq = ++pingSeq;
    if (manual) {
      abortActivePing();
      noticeRetry.disabled = true;
    }
    var controller = typeof AbortController === 'function' ? new AbortController() : null;
    activePingController = controller;
    pingInFlight = true;
    clearPingTimer();
    try {
      var options = {
        method: 'POST',
        headers: { 'X-Token': token },
        cache: 'no-store'
      };
      if (controller) options.signal = controller.signal;
      var response = await fetch('/api/ping', options);
      if (seq !== pingSeq) return false;

      if (response.status === 401) {
        showExpired();
        return false;
      }
      if (!response.ok) {
        throw new Error('ping failed');
      }

      setConn('online');
      return true;
    } catch (error) {
      if (seq !== pingSeq) return false;
      if (error && error.name === 'AbortError') return false;
      setConn('offline');
      if (reportOffline) {
        setNotice(OFFLINE_MSG, 'error');
      }
      return false;
    } finally {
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
  [sendBtn, clearBtn, modeToggle, undoBtn].forEach(function (button) {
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
    if (sentState) clearSentState();
    refreshUi();
    if (liveMode) {
      syncDirty = true;
      queueSync(false);
      setNotice(syncStarted ? LIVE_NOTICE : LIVE_IDLE_NOTICE, syncStarted ? 'success' : '');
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

  // Live sync ----------------------------------------------------------------

  function createSyncSession() {
    return Date.now().toString(36) + '-' + Math.random().toString(36).slice(2, 10);
  }

  function clearSyncTimers() {
    if (syncTimer) {
      clearTimeout(syncTimer);
      syncTimer = 0;
    }
    if (syncHeartbeat) {
      clearInterval(syncHeartbeat);
      syncHeartbeat = 0;
    }
  }

  function sendSyncStop(session, text) {
    if (!session || !token) return;
    fetch('/api/sync', {
      method: 'POST',
      headers: {
        'Content-Type': 'text/plain;charset=UTF-8',
        'X-Token': token,
        'X-Sync-Session': session,
        'X-Sync-Stop': '1'
      },
      body: text || '',
      cache: 'no-store'
    }).catch(function () {});
  }

  function stopLiveMode(message, kind, clearInput, finalText, skipStopRequest) {
    if (!liveMode) return;
    var session = syncSession;
    liveMode = false;
    syncEpoch++;
    clearSyncTimers();
    syncInFlight = false;
    syncSendPending = false;
    syncStopPending = false;
    liveStopping = false;
    syncStarted = false;
    syncLastSent = '';
    syncDirty = false;
    syncSession = '';
    clearSentState();
    cancelUndo();
    if (clearInput) {
      textarea.value = '';
    }
    refreshUi();
    if (sheetOpen) closeModeSheet(true);
    if (session && !skipStopRequest) sendSyncStop(session, finalText);
    if (message) {
      setNotice(message, kind || '');
    } else if (!kind) {
      setNotice('', '');
    }
  }

  // Leaving live sync while its text already sits in the PC input must not
  // leave a copy on the phone: sending that copy again would duplicate it.
  function leaveLiveMode() {
    if (!liveMode || liveStopping) return;
    var text = textarea.value;
    var mirrored = (syncStarted || syncInFlight) && text.length > 0;
    if (!mirrored) {
      stopLiveMode(STOP_NOTICE, '', false, '');
      return;
    }
    liveStopping = true;
    if (syncTimer) {
      clearTimeout(syncTimer);
      syncTimer = 0;
    }
    if (syncInFlight) {
      syncStopPending = true;
      return;
    }
    flushLiveStop();
  }

  function flushLiveStop() {
    if (!liveMode || syncInFlight || syncComposing) return;
    if (syncTimer) {
      clearTimeout(syncTimer);
      syncTimer = 0;
    }
    var epoch = syncEpoch;
    var session = syncSession;
    var sentValue = textarea.value;
    syncInFlight = true;
    syncDirty = false;

    fetch('/api/sync', {
      method: 'POST',
      headers: {
        'Content-Type': 'text/plain;charset=UTF-8',
        'X-Token': token,
        'X-Sync-Session': session,
        'X-Sync-Stop': '1'
      },
      body: sentValue,
      cache: 'no-store'
    }).then(async function (response) {
      var data = await readJson(response);
      if (epoch !== syncEpoch || !liveMode) return;

      if (response.status === 401) {
        stopLiveMode('', '');
        showExpired();
        return;
      }
      if (response.ok && data && data.ok) {
        setConn('online');
        var remaining = '';
        if (textarea.value === sentValue) {
          remaining = '';
        } else if (textarea.value.indexOf(sentValue) === 0) {
          remaining = textarea.value.slice(sentValue.length);
        } else {
          remaining = textarea.value;
        }
        textarea.value = remaining;
        stopLiveMode(remaining
          ? '已停止实时同步，已同步文字留在电脑输入框。'
          : '已停止实时同步，文字已留在电脑输入框。', '', false, '', true);
      } else {
        setConn('online');
        haptic(12);
        var error = (data && data.error) || '实时同步失败，请再试一次。';
        stopLiveMode(error + ' 手机输入框已保留。', 'error', false, '', true);
      }
    }).catch(function () {
      if (epoch !== syncEpoch || !liveMode) return;
      setConn('offline');
      haptic(12);
      stopLiveMode(OFFLINE_MSG + ' 手机输入框已保留。', 'error', false, '', true);
    }).finally(function () {
      if (epoch !== syncEpoch) return;
      syncInFlight = false;
      liveStopping = false;
    });
  }

  function startSyncHeartbeat() {
    if (syncHeartbeat) return;
    syncHeartbeat = setInterval(function () {
      if (liveMode && syncStarted && !syncInFlight && !document.hidden && !syncComposing) {
        flushSync(true);
      }
    }, 1000);
  }

  function queueSync(immediate) {
    if (!liveMode) return;
    if (syncTimer) clearTimeout(syncTimer);
    syncTimer = setTimeout(function () {
      syncTimer = 0;
      flushSync(false);
    }, immediate ? 0 : 140);
  }

  function flushSync(force) {
    if (!liveMode || liveStopping || syncInFlight || syncComposing) return;
    var value = textarea.value;
    if (value.length === 0 && syncLastSent.length === 0) return;
    if (!force && syncStarted && value === syncLastSent) return;

    var epoch = syncEpoch;
    var session = syncSession;
    var sentValue = value;
    syncInFlight = true;
    syncDirty = false;

    fetch('/api/sync', {
      method: 'POST',
      headers: {
        'Content-Type': 'text/plain;charset=UTF-8',
        'X-Token': token,
        'X-Sync-Session': session
      },
      body: sentValue,
      cache: 'no-store'
    }).then(async function (response) {
      var data = await readJson(response);
      if (epoch !== syncEpoch || !liveMode) return;

      if (response.status === 401) {
        stopLiveMode('', '');
        showExpired();
        return;
      }
      if (response.ok && data && data.ok) {
        setConn('online');
        if (data.ended) {
          stopLiveMode((data.error || '电脑输入框已失焦，实时同步已结束。') + '手机输入框已清空。', 'error', true);
          haptic(12);
          return;
        }
        if (!syncStarted) {
          syncStarted = true;
          startSyncHeartbeat();
        }
        syncLastSent = sentValue;
        if (currentNotice.kind !== 'error' &&
            (currentNotice.message === '' || currentNotice.message.indexOf('实时同步') === 0 ||
             currentNotice.message.indexOf('正在连接') === 0)) {
          setNotice(LIVE_NOTICE, 'success');
        }
        if (textarea.value !== sentValue) {
          syncDirty = true;
        }
      } else {
        setConn('online');
        var error = (data && data.error) || '实时同步失败，请再试一次。';
        haptic(12);
        if (syncStarted) {
          stopLiveMode(error, 'error');
        } else {
          setNotice(error, 'error');
        }
      }
    }).catch(function () {
      if (epoch !== syncEpoch || !liveMode) return;
      setConn('offline');
      haptic(12);
      stopLiveMode(OFFLINE_MSG, 'error');
    }).finally(function () {
      if (epoch !== syncEpoch) return;
      syncInFlight = false;
      if (liveMode && syncStopPending) {
        syncStopPending = false;
        flushLiveStop();
      } else if (liveMode && syncSendPending) {
        syncSendPending = false;
        flushLiveSend();
      } else if (liveMode && syncDirty) {
        queueSync(false);
      }
    });
  }

  function requestLiveSend() {
    if (!liveMode || liveStopping || syncComposing) {
      focusEl(textarea);
      return;
    }
    if (textarea.value.trim().length === 0) {
      focusEl(textarea);
      return;
    }
    if (syncTimer) {
      clearTimeout(syncTimer);
      syncTimer = 0;
    }
    if (syncInFlight) {
      syncSendPending = true;
      return;
    }
    flushLiveSend();
  }

  function flushLiveSend() {
    if (!liveMode || liveStopping || syncInFlight || syncComposing) return;
    var value = textarea.value;
    if (value.trim().length === 0) {
      focusEl(textarea);
      return;
    }
    if (syncTimer) {
      clearTimeout(syncTimer);
      syncTimer = 0;
    }

    var epoch = syncEpoch;
    var session = syncSession;
    syncInFlight = true;
    syncDirty = false;

    fetch('/api/sync', {
      method: 'POST',
      headers: {
        'Content-Type': 'text/plain;charset=UTF-8',
        'X-Token': token,
        'X-Sync-Session': session,
        'X-Sync-Enter': '1'
      },
      body: value,
      cache: 'no-store'
    }).then(async function (response) {
      var data = await readJson(response);
      if (epoch !== syncEpoch || !liveMode) return;

      if (response.status === 401) {
        stopLiveMode('', '');
        showExpired();
        return;
      }
      if (response.ok && data && data.ok) {
        setConn('online');
        if (data.ended) {
          stopLiveMode((data.error || '电脑输入框已失焦，实时同步已结束。') + '手机输入框已清空。', 'error', true);
          haptic(12);
          return;
        }
        if (!syncStarted) {
          syncStarted = true;
          startSyncHeartbeat();
        }
        // The PC consumed this text with Enter. Keep only anything typed
        // while the request was in flight and sync it into the empty input.
        if (textarea.value === value) {
          textarea.value = '';
        } else if (textarea.value.indexOf(value) === 0) {
          textarea.value = textarea.value.slice(value.length);
        } else {
          textarea.value = '';
        }
        syncLastSent = '';
        syncDirty = textarea.value.length > 0;
        refreshUi();
        setNotice('已发送到电脑', 'success', { autoClear: 1800 });
        announce('已发送到电脑');
        haptic(8);
      } else {
        setConn('online');
        var error = (data && data.error) || '实时同步失败，请再试一次。';
        haptic(12);
        if (syncStarted) {
          stopLiveMode(error, 'error');
        } else {
          setNotice(error, 'error');
        }
      }
    }).catch(function () {
      if (epoch !== syncEpoch || !liveMode) return;
      setConn('offline');
      haptic(12);
      stopLiveMode(OFFLINE_MSG, 'error');
    }).finally(function () {
      if (epoch !== syncEpoch) return;
      syncInFlight = false;
      if (liveMode && syncStopPending) {
        syncStopPending = false;
        flushLiveStop();
      } else if (liveMode && syncSendPending) {
        syncSendPending = false;
        flushLiveSend();
      } else if (liveMode && syncDirty) {
        queueSync(false);
      }
    });
  }

  function startLiveMode() {
    if (liveMode || busy || syncComposing) return;
    clearSentState();
    cancelUndo();
    liveMode = true;
    syncEpoch++;
    syncSession = createSyncSession();
    syncStarted = false;
    syncLastSent = '';
    syncInFlight = false;
    syncDirty = false;
    syncSendPending = false;
    syncStopPending = false;
    liveStopping = false;
    clearSyncTimers();
    refreshUi();
    if (textarea.value.length > 0) {
      setNotice('正在连接电脑输入框…', '');
      syncDirty = true;
      flushSync(true);
    } else {
      setNotice(LIVE_IDLE_NOTICE, '');
    }
  }

  function toggleMode() {
    if (syncComposing) {
      focusEl(textarea);
      return;
    }
    if (busy) return;
    if (liveMode) {
      leaveLiveMode();
    } else {
      startLiveMode();
    }
  }

  // Composer -----------------------------------------------------------------

  form.addEventListener('submit', async function (event) {
    var pressEnter = submitWithEnter;
    submitWithEnter = false;
    event.preventDefault();
    if (syncComposing) {
      focusEl(textarea);
      return;
    }
    if (liveMode) {
      leaveLiveMode();
      return;
    }
    if (isSendLocked()) {
      return;
    }

    var value = textarea.value;
    if (!value.trim()) {
      focusEl(textarea);
      return;
    }
    if (value.length > MAX) {
      setNotice('内容太长了，最多支持 10000 字。', 'error');
      return;
    }

    cancelUndo();
    setBusy(true);
    if (online) setNotice('', '');

    try {
      var sendHeaders = {
        'Content-Type': 'text/plain;charset=UTF-8',
        'X-Token': token
      };
      if (pressEnter) {
        sendHeaders['X-Press-Enter'] = '1';
      }
      var response = await fetch('/api/send', {
        method: 'POST',
        headers: sendHeaders,
        body: value,
        cache: 'no-store'
      });
      var data = await readJson(response);

      if (response.ok && data && data.ok) {
        var cleared = textarea.value === value;
        if (cleared) {
          textarea.value = '';
        }
        refreshUi();
        setConn('online');
        if (cleared) {
          setNotice('', '');
          announce('已发送到电脑');
          showSent();
        } else {
          setNotice('上一条已发送', 'success', { autoClear: 1800 });
          announce('上一条已发送');
        }
        haptic(8);
      } else if (response.status === 401) {
        showExpired();
      } else {
        setConn('online');
        setNotice((data && data.error) || '发送失败，请再试一次。', 'error');
        haptic(12);
      }
    } catch (error) {
      setConn('offline');
      setNotice(OFFLINE_MSG, 'error');
      haptic(12);
    } finally {
      setBusy(false);
    }
  });

  textarea.addEventListener('input', function () {
    if (sentState) clearSentState();
    if (undoBuffer) cancelUndo();
    refreshUi();
    if (liveMode) {
      if (notice.classList.contains('is-error') && online) {
        setNotice('', '');
      }
      if (!syncComposing) {
        syncDirty = true;
        queueSync(false);
      }
    } else if (online && currentNotice.message) {
      setNotice('', '');
    }
  });

  textarea.addEventListener('compositionstart', function () {
    syncComposing = true;
  });

  textarea.addEventListener('compositionend', function () {
    syncComposing = false;
    refreshUi();
    if (liveMode) {
      syncDirty = true;
      queueSync(false);
    }
  });

  function requestSend(withEnter) {
    if (isSendLocked() || syncComposing) return;
    submitWithEnter = !!withEnter;
    try {
      if (typeof form.requestSubmit === 'function') {
        form.requestSubmit();
      } else {
        form.dispatchEvent(new Event('submit', { cancelable: true }));
      }
    } finally {
      submitWithEnter = false;
    }
  }

  textarea.addEventListener('keydown', function (event) {
    // Enter during IME composition only confirms the candidate; never send it.
    // Some virtual keyboards report Enter as "Unidentified" with keyCode 13.
    var isEnter = event.key === 'Enter' || event.keyCode === 13;
    if (event.isComposing || event.keyCode === 229 || !isEnter) {
      return;
    }
    if (event.ctrlKey || event.metaKey) {
      event.preventDefault();
      if (liveMode) {
        requestLiveSend();
      } else {
        requestSend(true);
      }
      return;
    }
    // Shift+Enter always inserts a line break in both modes.
    if (event.shiftKey || event.altKey) {
      return;
    }
    event.preventDefault();
    if (liveMode) {
      requestLiveSend();
    } else {
      requestSend(true);
    }
  });

  clearBtn.addEventListener('click', function () {
    if (syncComposing) {
      focusEl(textarea);
      return;
    }
    if (busy) return;
    var value = textarea.value;
    if (!value) return;
    var start = textarea.selectionStart;
    var end = textarea.selectionEnd;
    if (typeof start !== 'number' || start < 0) start = value.length;
    if (typeof end !== 'number' || end < start) end = start;
    undoBuffer = { value: value, start: start, end: end };
    textarea.value = '';
    if (sentState) clearSentState();
    refreshUi();
    if (liveMode) {
      syncDirty = true;
      queueSync(false);
      setNotice(syncStarted ? LIVE_NOTICE : LIVE_IDLE_NOTICE, syncStarted ? 'success' : '');
    } else if (online) {
      setNotice('', '');
    }
    showUndo();
    focusEl(textarea);
  });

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
    if (liveMode && syncStarted && !syncInFlight && !syncComposing) {
      flushSync(true);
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
