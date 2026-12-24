using System;

namespace PhoneInput
{
    internal sealed class LiveSyncSession
    {
        private string _session;
        private string _lastText = string.Empty;
        private FocusTarget _target;
        private string _stoppedSession;

        public void Reset()
        {
            _session = null;
            _lastText = string.Empty;
            _target = null;
        }

        public void Stop(string session)
        {
            if (!string.IsNullOrEmpty(session))
            {
                _stoppedSession = session;
            }
            Reset();
        }

        public SyncResult Apply(SyncRequest request)
        {
            if (request == null)
            {
                return SyncResult.Failure(400, "同步请求不正确。");
            }
            if (request.Stop)
            {
                Stop(request.Session);
                return SyncResult.Success();
            }
            if (string.IsNullOrEmpty(request.Session))
            {
                return SyncResult.Failure(400, "同步会话无效，请重新切换实时同步。");
            }
            if (!string.IsNullOrEmpty(_stoppedSession) &&
                string.Equals(_stoppedSession, request.Session, StringComparison.Ordinal))
            {
                // A request that was already in flight when the phone stopped
                // this session must not replay its text on top of the PC input.
                return SyncResult.Success();
            }

            string invalid = TextInjector.ValidateSync(request.Text);
            if (invalid != null)
            {
                return SyncResult.Failure(400, invalid);
            }

            FocusTarget current = TextInjector.CaptureFocus();
            if (current.Kind != ForegroundKind.OtherApp)
            {
                if (_session != null)
                {
                    Reset();
                    return SyncResult.EndedWith("电脑输入框已失焦，实时同步已结束。");
                }
                return SyncResult.Failure(422, current.Kind == ForegroundKind.OwnApp
                    ? "电脑上的光标还在轻语窗口里。请先在电脑上点一下要输入的地方，再开始实时同步。"
                    : "电脑当前没有选中输入框。请先在电脑上点一下要输入的地方，再开始实时同步。");
            }

            if (_session != request.Session)
            {
                if (request.Text.Length == 0)
                {
                    return SyncResult.Success();
                }
                if (!InputFocusProbe.IsEditableForeground(current.Foreground))
                {
                    return SyncResult.Failure(422, "电脑当前没有选中输入框。请先在电脑上点一下要输入的地方，再开始实时同步。");
                }
                _session = request.Session;
                _target = current;
                _lastText = string.Empty;
            }
            else if (!TextInjector.SameFocus(_target, current))
            {
                Reset();
                return SyncResult.EndedWith("电脑输入框已失焦，实时同步已结束。");
            }

            if (request.PressEnter && !InputFocusProbe.IsEditableForeground(current.Foreground))
            {
                return SyncResult.Failure(422, "电脑当前没有选中输入框，文字未发送并已保留在手机上。请先在电脑上点一下要输入的地方，再发送。");
            }

            string previous = _lastText;
            string next = TextInjector.NormalizeSync(request.Text);
            if (next != previous)
            {
                int prefix = 0;
                int limit = Math.Min(previous.Length, next.Length);
                while (prefix < limit && previous[prefix] == next[prefix])
                {
                    prefix++;
                }
                if (prefix > 0 && prefix < previous.Length && prefix < next.Length &&
                    (char.IsHighSurrogate(previous[prefix - 1]) || char.IsHighSurrogate(next[prefix - 1])))
                {
                    prefix--;
                }

                int deleteCount = previous.Length - prefix;
                string insertText = next.Substring(prefix);

                if (deleteCount > 0)
                {
                    InjectResult deleted = TextInjector.DeleteBack(deleteCount);
                    if (!deleted.Ok)
                    {
                        Reset();
                        return SyncResult.Failure(422, deleted.Error ?? "删除电脑上的文字失败，请再试一次。");
                    }
                }
                if (insertText.Length > 0)
                {
                    InjectResult inserted = TextInjector.TypeRaw(insertText);
                    if (!inserted.Ok)
                    {
                        Reset();
                        return SyncResult.Failure(422, inserted.Error ?? "文字没能输入到电脑，请再试一次。");
                    }
                }

                _lastText = next;
            }

            if (request.PressEnter && next.Trim().Length > 0)
            {
                InjectResult submitted = TextInjector.PressEnter();
                if (!submitted.Ok)
                {
                    Reset();
                    return SyncResult.Failure(422, submitted.Error ?? "文字已输入，但回车提交失败，请在电脑上手动按回车。");
                }
                // The target input usually sends and clears on Enter, so the
                // next sync session must start from an empty baseline.
                Reset();
            }
            return SyncResult.Success();
        }
    }
}
