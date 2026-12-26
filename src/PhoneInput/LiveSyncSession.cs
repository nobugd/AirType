using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace PhoneInput
{
    // All writes (including ordinary sends and final patches) share one owner and gate.
    internal sealed class LiveSyncSession
    {
        private readonly object _gate = new object();
        private readonly Func<string> _tokenProvider;
        private readonly Action<string> _completed;
        private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<string> _order = new Queue<string>();
        private string _token;
        private string _owner;
        private string _text = string.Empty;
        private int _version;
        private FocusTarget _target;
        private long _lastActive;

        public LiveSyncSession(Func<string> tokenProvider, Action<string> completed)
        {
            _tokenProvider = tokenProvider;
            _completed = completed;
        }

        private void Remember(string key)
        {
            if (!_seen.Add(key)) return;
            _order.Enqueue(key);
            if (_order.Count > 4096) _seen.Remove(_order.Dequeue());
        }

        private void Close()
        {
            if (_owner != null) Remember("session:" + _owner);
            _owner = null;
            _text = string.Empty;
            _target = null;
            _version = 0;
        }

        public SyncResult Apply(string token, SyncRequest request)
        {
            if (!Monitor.TryEnter(_gate)) return SyncResult.Failure(409, "电脑正在处理另一条输入，请稍后再试。");
            try
            {
                if (token != _tokenProvider()) return SyncResult.Failure(401, "二维码已失效。");
                if (_token != token)
                {
                    Close();
                    _seen.Clear();
                    _order.Clear();
                    _token = token;
                }
                if (_owner != null && Stopwatch.GetTimestamp() - _lastActive > 15L * Stopwatch.Frequency) Close();
                if (request.Action != "check")
                {
                    string key = "request:" + request.Id;
                    if (_seen.Contains(key)) return SyncResult.Failure(409, "重复请求已拦截，请核对电脑内容。");
                    Remember(key);
                }
                return ApplyCore(request);
            }
            catch (Exception)
            {
                Close();
                return SyncResult.Failure(500, "电脑处理异常，可能已部分输入，请核对后再操作。");
            }
            finally { Monitor.Exit(_gate); }
        }

        private SyncResult ApplyCore(SyncRequest request)
        {
            bool live = request.Session != null;
            bool check = request.Action == "check";
            bool enter = request.Action == "enter";
            bool stop = request.Action == "stop";
            if (request.Action == "abort")
            {
                if (request.Session == _owner) Close();
                Remember("session:" + request.Session);
                return SyncResult.Success(0);
            }
            if (_owner != null && request.Session != _owner)
                return SyncResult.Failure(409, "另一个页面正在同步，请先在该页面停止同步。");
            if (live && (request.Version != _version || _seen.Contains("session:" + request.Session) ||
                (_owner == null && (check || stop))))
                return SyncResult.Failure(409, "同步已过期或版本不一致，请先核对电脑内容。");

            string next = _text;
            if (!check)
            {
                // Offsets refer to the phone's UTF-16 text, before tab/line-break conversion.
                if (request.Prefix > _text.Length || request.Suffix > _text.Length - request.Prefix ||
                    request.Text.Length > TextInjector.MaxLength - request.Prefix - request.Suffix)
                    return SyncResult.Failure(400, "同步范围或长度无效。");
                next = _text.Substring(0, request.Prefix) + request.Text + _text.Substring(_text.Length - request.Suffix);
                string invalid = !live || enter ? TextInjector.Validate(next) : TextInjector.ValidateSync(next);
                if (invalid != null) return SyncResult.Failure(400, invalid);
                if (_owner == null && next.Length == 0) return SyncResult.Failure(400, "请输入文字。");
            }

            FocusTarget target = _target ?? TextInjector.CaptureFocus();
            if (!TextInjector.VerifyTarget(target, true) || _token != _tokenProvider())
            {
                bool existing = _owner != null;
                Close();
                return existing
                    ? SyncResult.Failure(422, "原输入框已变化，请核对电脑内容。")
                    : SyncResult.Failure(412, "请点选电脑输入框，文字尚未写入。");
            }
            if (check)
            {
                _lastActive = Stopwatch.GetTimestamp();
                return SyncResult.Success(_version);
            }
            InjectResult result = TextInjector.ReplaceTail(target, _text, next, enter, delegate { return _token == _tokenProvider(); });
            if (!result.Ok)
            {
                Close();
                return SyncResult.Failure(422, result.Error);
            }
            if (live)
            {
                _owner = request.Session;
                _target = target;
                _text = enter ? string.Empty : next;
                _version++;
                _lastActive = Stopwatch.GetTimestamp();
            }
            int version = _version;
            if (stop) Close();
            if ((!live || enter || stop) && next.Trim().Length > 0) _completed(next);
            return SyncResult.Success(version);
        }
    }
}
