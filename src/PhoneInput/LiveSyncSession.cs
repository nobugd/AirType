using System;

namespace PhoneInput
{
    internal sealed class LiveSyncSession
    {
        private string _session;
        private string _lastText = string.Empty;
        private FocusTarget _target;

        public void Reset()
        {
            _session = null;
            _lastText = string.Empty;
            _target = null;
        }

        public SyncResult Apply(SyncRequest request)
        {
            if (request == null)
            {
                return SyncResult.Failure(400, "同步请求不正确。");
            }
            if (request.Stop)
            {
                Reset();
                return SyncResult.Success();
            }
            if (string.IsNullOrEmpty(request.Session))
            {
                return SyncResult.Failure(400, "同步会话无效，请重新切换实时同步。");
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
                _session = request.Session;
                _target = current;
                _lastText = string.Empty;
            }
            else if (!TextInjector.SameFocus(_target, current))
            {
                Reset();
                return SyncResult.EndedWith("电脑输入框已失焦，实时同步已结束。");
            }

            string previous = _lastText;
            string next = TextInjector.NormalizeSync(request.Text);
            if (next == previous)
            {
                return SyncResult.Success();
            }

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
            return SyncResult.Success();
        }
    }
}
