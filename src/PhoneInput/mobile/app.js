(function () {
  'use strict';

  var MAX = 10000;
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
  var notice = document.getElementById('notice');
  var fatal = document.getElementById('fatal');
  var fatalTitle = document.getElementById('fatal-title');
  var fatalText = document.getElementById('fatal-text');

  var busy = false;
  var online = false;
  var liveMode = false;
  var syncSession = '';
  var syncEpoch = 0;
  var syncStarted = false;
  var syncLastSent = '';
  var syncInFlight = false;
  var syncDirty = false;
  var syncTimer = 0;
  var syncHeartbeat = 0;
  var syncComposing = false;
  var submitWithEnter = false;

  function setConn(state) {
    conn.setAttribute('data-state', state);
    connText.textContent = state === 'online' ? '已连接电脑' : state === 'offline' ? '连接已断开' : '连接中';
    online = state === 'online';
  }

  function setNotice(message, kind) {
    notice.textContent = message || '';
    notice.className = 'notice' + (kind ? ' is-' + kind : '');
  }

  function showFatal(title, text) {
    fatalTitle.textContent = title;
    fatalText.textContent = text;
    fatal.hidden = false;
    shell.hidden = true;
  }

  function showExpired() {
    setConn('offline');
    showFatal('二维码已失效', '电脑上的二维码已经刷新，请重新扫描新的二维码。');
  }

  function updateCount() {
    var length = textarea.value.length;
    count.textContent = length + ' / ' + MAX;
    count.classList.toggle('is-near', length >= MAX * 0.9);
    clearBtn.hidden = length === 0;
  }

  function fitViewport() {
    var viewport = window.visualViewport;
    var height = viewport && viewport.scale === 1 ? viewport.height : window.innerHeight;
    shell.style.height = Math.floor(height) + 'px';
    shell.classList.toggle('compact', height < 500);
  }

  function updateModeUi() {
    if (modeLabel) modeLabel.textContent = liveMode ? '实时同步' : '点击发送';
    textarea.setAttribute('enterkeyhint', liveMode ? 'enter' : 'send');
    if (modeToggle) {
      modeToggle.classList.toggle('is-live', liveMode);
      modeToggle.setAttribute('aria-pressed', liveMode ? 'true' : 'false');
      modeToggle.setAttribute('aria-label', liveMode
        ? '发送模式：实时同步，点击切换为点击发送'
        : '发送模式：点击发送，点击切换为实时同步');
      modeToggle.disabled = busy;
    }
    form.classList.toggle('is-live', liveMode);
    sendBtn.classList.toggle('is-live', liveMode);
    sendLabel.textContent = busy ? '正在发送…' : (liveMode ? '停止实时同步' : '发送到电脑');
  }

  function setBusy(value) {
    busy = value;
    sendBtn.disabled = value;
    clearBtn.disabled = value;
    sendBtn.setAttribute('aria-busy', value ? 'true' : 'false');
    updateModeUi();
  }

  function readJson(response) {
    return response.json().catch(function () {
      return null;
    });
  }

  async function ping(reportOffline) {
    if (!token) {
      return false;
    }

    try {
      var response = await fetch('/api/ping', {
        method: 'POST',
        headers: { 'X-Token': token },
        cache: 'no-store'
      });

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
      setConn('offline');
      if (reportOffline) {
        setNotice('连不上电脑。请确认手机和电脑连在同一个 Wi-Fi。', 'error');
      }
      return false;
    }
  }

  // Stop the button taking focus before click. Keeping the original editing
  // session alive avoids dismissing the IME and resizing the visual viewport.
  function keepEditing(event) {
    if (document.activeElement === textarea && event.button === 0) event.preventDefault();
  }
  [sendBtn, clearBtn, modeToggle].forEach(function (button) {
    if (!button) return;
    button.addEventListener('pointerdown', keepEditing);
    button.addEventListener('mousedown', keepEditing);
  });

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

  function sendSyncStop(session) {
    if (!session || !token) return;
    fetch('/api/sync', {
      method: 'POST',
      headers: {
        'Content-Type': 'text/plain;charset=UTF-8',
        'X-Token': token,
        'X-Sync-Session': session,
        'X-Sync-Stop': '1'
      },
      body: '',
      cache: 'no-store'
    }).catch(function () {});
  }

  function stopLiveMode(message, kind, clearInput) {
    if (!liveMode) return;
    var session = syncSession;
    liveMode = false;
    syncEpoch++;
    clearSyncTimers();
    syncInFlight = false;
    syncStarted = false;
    syncLastSent = '';
    syncDirty = false;
    syncSession = '';
    if (clearInput) {
      textarea.value = '';
      updateCount();
    }
    updateModeUi();
    if (session) sendSyncStop(session);
    if (message) {
      setNotice(message, kind || '');
    } else if (!kind) {
      setNotice('', '');
    }
  }

  function startSyncHeartbeat() {
    if (syncHeartbeat) return;
    syncHeartbeat = setInterval(function () {
      if (liveMode && syncStarted && !syncInFlight && !document.hidden) {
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
    if (!liveMode || syncInFlight) return;
    var value = textarea.value;
    if (!syncStarted && value.length === 0) return;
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
          return;
        }
        if (!syncStarted) {
          syncStarted = true;
          startSyncHeartbeat();
        }
        syncLastSent = sentValue;
        if (!notice.classList.contains('is-error') &&
            (notice.textContent === '' || notice.textContent.indexOf('实时同步') === 0 ||
             notice.textContent.indexOf('正在连接') === 0)) {
          setNotice('实时同步中，电脑输入框失焦后会自动停止。', 'success');
        }
        if (textarea.value !== sentValue) {
          syncDirty = true;
        }
      } else {
        setConn('online');
        var error = (data && data.error) || '实时同步失败，请再试一次。';
        if (syncStarted) {
          stopLiveMode(error, 'error');
        } else {
          setNotice(error, 'error');
        }
      }
    }).catch(function () {
      if (epoch !== syncEpoch || !liveMode) return;
      setConn('offline');
      stopLiveMode('连不上电脑。请确认手机和电脑连在同一个 Wi-Fi。', 'error');
    }).finally(function () {
      if (epoch !== syncEpoch) return;
      syncInFlight = false;
      if (liveMode && syncDirty) {
        queueSync(false);
      }
    });
  }

  function startLiveMode() {
    if (liveMode || busy) return;
    liveMode = true;
    syncEpoch++;
    syncSession = createSyncSession();
    syncStarted = false;
    syncLastSent = '';
    syncInFlight = false;
    syncDirty = false;
    clearSyncTimers();
    updateModeUi();
    if (textarea.value.length > 0) {
      setNotice('正在连接电脑输入框…', '');
      syncDirty = true;
      flushSync(true);
    } else {
      setNotice('实时同步已开启：在电脑上点一下输入框，再开始说话或打字。', '');
    }
  }

  function toggleMode() {
    if (busy) return;
    if (liveMode) {
      stopLiveMode('已停止实时同步，可继续编辑后发送。', '');
    } else {
      startLiveMode();
    }
  }

  if (modeToggle) {
    modeToggle.addEventListener('click', toggleMode);
  }

  form.addEventListener('submit', async function (event) {
    var pressEnter = submitWithEnter;
    submitWithEnter = false;
    event.preventDefault();
    if (liveMode) {
      stopLiveMode('已停止实时同步，可继续编辑后发送。', '');
      return;
    }
    if (busy) {
      return;
    }

    var value = textarea.value;
    if (!value.trim()) {
      setNotice('先写点内容，再发送。', 'error');
      textarea.focus();
      return;
    }
    if (value.length > MAX) {
      setNotice('内容太长了，最多支持 10000 字。', 'error');
      return;
    }

    setBusy(true);
    setNotice('', '');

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
        if (textarea.value === value) {
          textarea.value = '';
          updateCount();
        }
        setConn('online');
        setNotice('已发送到电脑', 'success');
      } else if (response.status === 401) {
        showExpired();
      } else {
        setConn('online');
        setNotice((data && data.error) || '发送失败，请再试一次。', 'error');
      }
    } catch (error) {
      setConn('offline');
      setNotice('连不上电脑。请确认手机和电脑连在同一个 Wi-Fi。', 'error');
    } finally {
      setBusy(false);
    }
  });

  textarea.addEventListener('input', function () {
    updateCount();
    if (liveMode) {
      if (notice.classList.contains('is-error')) {
        setNotice('', '');
      }
      if (!syncComposing) {
        syncDirty = true;
        queueSync(false);
      }
    } else if (notice.textContent) {
      setNotice('', '');
    }
  });

  textarea.addEventListener('compositionstart', function () {
    syncComposing = true;
  });

  textarea.addEventListener('compositionend', function () {
    syncComposing = false;
    updateCount();
    if (liveMode) {
      syncDirty = true;
      queueSync(false);
    }
  });

  function requestSend(withEnter) {
    if (busy) return;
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
      requestSend(true);
      return;
    }
    // In live sync the text is already mirrored to the PC: Enter stays a newline,
    // while Shift+Enter always inserts a line break in both modes.
    if (event.shiftKey || event.altKey || liveMode) {
      return;
    }
    event.preventDefault();
    requestSend(true);
  });

  clearBtn.addEventListener('click', function () {
    textarea.value = '';
    updateCount();
    if (liveMode) {
      syncDirty = true;
      queueSync(false);
    }
    setNotice('', '');
    textarea.focus();
  });

  window.addEventListener('resize', fitViewport);
  if (window.visualViewport) window.visualViewport.addEventListener('resize', fitViewport);

  document.addEventListener('visibilitychange', function () {
    if (!document.hidden) {
      if (token && !online && !busy && fatal.hidden) {
        ping(false);
      }
      if (liveMode && syncStarted && !syncInFlight) {
        flushSync(true);
      }
    }
  });

  updateCount();
  updateModeUi();
  fitViewport();

  if (!token) {
    showFatal('请重新扫描二维码', '这个页面缺少配对信息。请扫描电脑上轻语窗口里的二维码。');
    return;
  }

  ping(true);
})();
