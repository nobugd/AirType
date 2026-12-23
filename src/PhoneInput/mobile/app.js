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
  var form = document.getElementById('composer');
  var sendBtn = document.getElementById('send');
  var sendLabel = document.getElementById('send-label');
  var notice = document.getElementById('notice');
  var fatal = document.getElementById('fatal');
  var fatalTitle = document.getElementById('fatal-title');
  var fatalText = document.getElementById('fatal-text');

  var busy = false;
  var online = false;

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

  function setBusy(value) {
    busy = value;
    sendBtn.disabled = value;
    clearBtn.disabled = value;
    sendBtn.setAttribute('aria-busy', value ? 'true' : 'false');
    sendLabel.textContent = value ? '正在发送…' : '发送到电脑';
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
  [sendBtn, clearBtn].forEach(function (button) {
    button.addEventListener('pointerdown', keepEditing);
    button.addEventListener('mousedown', keepEditing);
  });

  form.addEventListener('submit', async function (event) {
    event.preventDefault();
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
      var response = await fetch('/api/send', {
        method: 'POST',
        headers: {
          'Content-Type': 'text/plain;charset=UTF-8',
          'X-Token': token
        },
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
    if (notice.textContent) {
      setNotice('', '');
    }
  });

  textarea.addEventListener('keydown', function (event) {
    if (!event.isComposing && event.key === 'Enter' && (event.ctrlKey || event.metaKey)) {
      event.preventDefault();
      if (!busy) {
        if (typeof form.requestSubmit === 'function') {
          form.requestSubmit();
        } else {
          form.dispatchEvent(new Event('submit', { cancelable: true }));
        }
      }
    }
  });

  clearBtn.addEventListener('click', function () {
    textarea.value = '';
    updateCount();
    setNotice('', '');
    textarea.focus();
  });

  window.addEventListener('resize', fitViewport);
  if (window.visualViewport) window.visualViewport.addEventListener('resize', fitViewport);

  document.addEventListener('visibilitychange', function () {
    if (!document.hidden && token && !online && !busy && fatal.hidden) {
      ping(false);
    }
  });

  updateCount();
  fitViewport();

  if (!token) {
    showFatal('请重新扫描二维码', '这个页面缺少配对信息。请扫描电脑上轻打窗口里的二维码。');
    return;
  }

  ping(true);
})();
