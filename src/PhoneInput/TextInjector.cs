using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace PhoneInput
{
    internal enum ForegroundKind
    {
        OtherApp,
        OwnApp,
        NoInput
    }

    internal sealed class InjectResult
    {
        public bool Ok;
        public string Error;

        public static InjectResult Success()
        {
            return new InjectResult { Ok = true };
        }

        public static InjectResult Failure(string error)
        {
            return new InjectResult { Ok = false, Error = error };
        }
    }

    internal sealed class FocusTarget
    {
        public ForegroundKind Kind;
        public IntPtr Foreground;
        public IntPtr Focus;
        public string Identity;
        public int Anchor = -1;
        // 当前前台窗口是否属于远程控制客户端；远程窗口改用剪贴板粘贴输入。
        public bool Remote;
    }

    internal static class TextInjector
    {
        public const int MaxLength = 10000;
        private const ushort VkControl = 0x11;
        private const ushort VkV = 0x56;
        private static readonly uint CurrentProcessId = (uint)Process.GetCurrentProcess().Id;

        public static string Validate(string text)
        {
            if (text == null || text.Trim().Length == 0)
            {
                return "还没有内容，先写点什么吧。";
            }
            return ValidateSync(text);
        }

        public static string ValidateSync(string text)
        {
            if (text == null)
            {
                return "还没有内容，先写点什么吧。";
            }
            if (text.Length > MaxLength)
            {
                return "内容太长了，最多支持 10000 字。";
            }
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsSurrogate(c))
                {
                    if (!char.IsSurrogatePair(text, i)) return "字符边界无效，请重新编辑。";
                    i++;
                    continue;
                }
                if ((c < 0x20 && c != '\n' && c != '\r' && c != '\t') || c == 0x7F)
                {
                    return "内容里包含不支持的控制字符。";
                }
            }
            return null;
        }

        public static FocusTarget CaptureFocus()
        {
            IntPtr foreground = NativeMethods.GetForegroundWindow();
            FocusTarget target = new FocusTarget();
            target.Foreground = foreground;
            target.Kind = InspectForeground(foreground);
            target.Focus = IntPtr.Zero;
            target.Remote = target.Kind == ForegroundKind.OtherApp && RemoteInput.Detect(foreground);
            if (foreground != IntPtr.Zero && target.Kind == ForegroundKind.OtherApp)
            {
                uint processId;
                uint threadId = NativeMethods.GetWindowThreadProcessId(foreground, out processId);
                if (threadId != 0)
                {
                    NativeMethods.GUITHREADINFO info = new NativeMethods.GUITHREADINFO();
                    info.cbSize = Marshal.SizeOf(typeof(NativeMethods.GUITHREADINFO));
                    if (NativeMethods.GetGUIThreadInfo(threadId, ref info))
                    {
                        target.Focus = info.hwndFocus;
                    }
                }
            }
            return target;
        }

        public static bool SameFocus(FocusTarget first, FocusTarget second)
        {
            if (first == null || second == null)
            {
                return false;
            }
            if (first.Kind != ForegroundKind.OtherApp || second.Kind != ForegroundKind.OtherApp ||
                first.Foreground != second.Foreground) return false;
            if (first.Remote || second.Remote)
            {
                // 远程控制窗口的本地焦点句柄不代表远程输入框，只核对客户端窗口本身。
                return first.Remote == second.Remote;
            }
            return first.Focus == second.Focus;
        }

        private static ForegroundKind InspectForeground(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return ForegroundKind.NoInput;
            }

            uint processId;
            NativeMethods.GetWindowThreadProcessId(hwnd, out processId);
            if (processId == CurrentProcessId)
            {
                return ForegroundKind.OwnApp;
            }

            StringBuilder className = new StringBuilder(96);
            int length = NativeMethods.GetClassName(hwnd, className, className.Capacity);
            if (length > 0)
            {
                string name = className.ToString();
                if (name == "Progman" || name == "WorkerW" || name == "Shell_TrayWnd" ||
                    name == "Shell_SecondaryTrayWnd" || name == "MultitaskingViewFrame" ||
                    name == "ForegroundStaging")
                {
                    return ForegroundKind.NoInput;
                }
            }

            return ForegroundKind.OtherApp;
        }

        public static bool VerifyTarget(FocusTarget target, bool inspect)
        {
            if (!SameFocus(target, CaptureFocus())) return false;
            if (!inspect) return true;
            if (target.Remote)
            {
                if (target.Identity == null) target.Identity = "remote";
                return target.Identity == "remote";
            }
            string identity = InputFocusProbe.Identify(target.Foreground, target.Focus);
            if (identity == null || !SameFocus(target, CaptureFocus())) return false;
            if (target.Identity == null) target.Identity = identity;
            return target.Identity == identity;
        }

        private static bool ModifiersReleased()
        {
            // Ctrl, Alt, Shift or Windows can change the meaning of Backspace and Enter.
            return NativeMethods.GetAsyncKeyState(0x11) >= 0 && NativeMethods.GetAsyncKeyState(0x12) >= 0 &&
                NativeMethods.GetAsyncKeyState(0x10) >= 0 && NativeMethods.GetAsyncKeyState(0x5b) >= 0 &&
                NativeMethods.GetAsyncKeyState(0x5c) >= 0;
        }

        private const string Interrupted = "输入已中断，电脑可能已收到部分文字，请核对后再操作。";

        public static InjectResult ReplaceTail(FocusTarget target, string before, string after, bool enter, Func<bool> authorized)
        {
            string previous = Normalize(before);
            string next = Normalize(after);
            Func<bool> current = delegate { return authorized() && VerifyTarget(target, true); };
            if (target.Identity == "edit")
            {
                if (previous.Length == 0)
                {
                    target.Anchor = NativeEdit.Start(target.Focus);
                }
                else if (previous != next || enter)
                {
                    if (!NativeEdit.Revise(target.Focus, target.Anchor, previous, next, current))
                        return InjectResult.Failure("选区或原文无法核对，已暂停，请检查电脑内容。");
                    previous = next;
                }
            }
            int prefix = 0;
            while (prefix < previous.Length && prefix < next.Length && previous[prefix] == next[prefix]) prefix++;
            int remove = previous.Length - prefix;
            if (remove > 0)
            {
                // A backspace is not reliably one UTF-16 unit for complex graphemes.
                if (remove > 128 || target.Identity.StartsWith("opaque:", StringComparison.Ordinal) ||
                    !SafeBackspaces(previous, prefix))
                    return InjectResult.Failure("已暂停大段或复杂字符回删，请核对电脑并手动替换。");
                if (!authorized() || !VerifyTarget(target, true)) return InjectResult.Failure(Interrupted);
                InjectResult deleted = DeleteBack(remove, target, authorized);
                if (!deleted.Ok) return deleted;
            }
            if (next.Length > prefix)
            {
                InjectResult inserted = TypeRaw(next, prefix, target, authorized);
                if (!inserted.Ok) return inserted;
            }
            if (!enter) return InjectResult.Success();
            if (!VerifyTarget(target, true) || !authorized() || !ModifiersReleased())
                return InjectResult.Failure("目标已变化，未补回车，请核对电脑内容。");
            return PressEnter();
        }

        private static bool SafeBackspaces(string previous, int start)
        {
            for (int i = start; i < previous.Length; i++)
            {
                char c = previous[i];
                if (char.IsSurrogate(c) || c == '\u200d' || c == '\n' ||
                    System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark ||
                    System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.SpacingCombiningMark ||
                    System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.EnclosingMark) return false;
            }
            return true;
        }

        private static InjectResult TypeRaw(string normalized, int index, FocusTarget target, Func<bool> authorized)
        {
            if (target.Remote)
            {
                return PasteRemote(normalized.Substring(index), target, authorized);
            }
            int batchSize = normalized.Length - index > 512 ? 512 : 256;
            List<NativeMethods.INPUT> events = new List<NativeMethods.INPUT>(Math.Min(batchSize, normalized.Length - index) * 2);

            while (index < normalized.Length)
            {
                events.Clear();
                int units = 0;

                // Flush in small batches so long messages stay responsive, but never
                // split a surrogate pair across two SendInput calls.
                while (index < normalized.Length && units < batchSize)
                {
                    char c = normalized[index];
                    if (c == '\n')
                    {
                        // A bare Enter submits/sends in chat inputs, which would
                        // split multiline text into separate messages. Shift+Enter
                        // inserts a line break without submitting.
                        AddLineBreak(events);
                        index++;
                        units++;
                    }
                    else if (char.IsHighSurrogate(c) && index + 1 < normalized.Length &&
                             char.IsLowSurrogate(normalized[index + 1]))
                    {
                        AddUnicode(events, c);
                        AddUnicode(events, normalized[index + 1]);
                        index += 2;
                        units += 2;
                    }
                    else if (char.IsSurrogate(c))
                    {
                        index++;
                    }
                    else
                    {
                        AddUnicode(events, c);
                        index++;
                        units++;
                    }
                }

                if (events.Count == 0)
                {
                    continue;
                }

                if (!VerifyTarget(target, false) || !authorized() || !ModifiersReleased()) return InjectResult.Failure(Interrupted);
                NativeMethods.INPUT[] batch = events.ToArray();
                uint sent = NativeMethods.SendInput((uint)batch.Length, batch, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
                if (sent != (uint)batch.Length)
                {
                    return InjectResult.Failure(Interrupted);
                }

                if (index < normalized.Length)
                {
                    Thread.Sleep(2);
                }
            }

            return InjectResult.Success();
        }

        private static InjectResult PasteRemote(string text, FocusTarget target, Func<bool> authorized)
        {
            if (text.Length == 0)
            {
                return InjectResult.Success();
            }
            // 远程协议通常无法可靠转发 Unicode 注入，改用剪贴板粘贴。
            string clipboardText = text.IndexOf('\n') >= 0 ? text.Replace("\n", "\r\n") : text;
            if (!RemoteClipboard.SetText(clipboardText))
            {
                return InjectResult.Failure("剪贴板被占用，远程输入失败，请稍后重试。");
            }
            // 给远程协议的剪贴板同步留出时间，再发送粘贴快捷键。
            Thread.Sleep(120);
            if (!VerifyTarget(target, false) || !authorized() || !ModifiersReleased())
            {
                RemoteClipboard.CancelPending();
                return InjectResult.Failure(Interrupted);
            }
            uint mappedCtrl = NativeMethods.MapVirtualKey(VkControl, 0);
            ushort ctrlScan = mappedCtrl == 0 ? (ushort)0x1D : (ushort)mappedCtrl;
            uint mappedV = NativeMethods.MapVirtualKey(VkV, 0);
            ushort vScan = mappedV == 0 ? (ushort)0x2F : (ushort)mappedV;
            NativeMethods.INPUT[] events = new NativeMethods.INPUT[]
            {
                CreateKey(VkControl, ctrlScan, 0),
                CreateKey(VkV, vScan, 0),
                CreateKey(VkV, vScan, NativeMethods.KEYEVENTF_KEYUP),
                CreateKey(VkControl, ctrlScan, NativeMethods.KEYEVENTF_KEYUP)
            };
            uint sent = NativeMethods.SendInput((uint)events.Length, events, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
            if (sent != (uint)events.Length)
            {
                RemoteClipboard.CancelPending();
                return InjectResult.Failure(Interrupted);
            }
            RemoteClipboard.ScheduleRestore();
            return InjectResult.Success();
        }

        private static InjectResult PressEnter()
        {
            uint mapped = NativeMethods.MapVirtualKey(NativeMethods.VK_RETURN, 0);
            ushort scan = mapped == 0 ? (ushort)0x1C : (ushort)mapped;
            NativeMethods.INPUT[] events = new NativeMethods.INPUT[]
            {
                CreateKey(NativeMethods.VK_RETURN, scan, 0),
                CreateKey(NativeMethods.VK_RETURN, scan, NativeMethods.KEYEVENTF_KEYUP)
            };
            uint sent = NativeMethods.SendInput((uint)events.Length, events, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
            if (sent != (uint)events.Length)
            {
                return InjectResult.Failure("文字已输入，但回车提交失败，请在电脑上手动按回车。");
            }
            return InjectResult.Success();
        }

        private static InjectResult DeleteBack(int count, FocusTarget target, Func<bool> authorized)
        {
            if (count <= 0)
            {
                return InjectResult.Success();
            }
            uint mapped = NativeMethods.MapVirtualKey(NativeMethods.VK_BACK, 0);
            ushort scan = mapped == 0 ? (ushort)0x0E : (ushort)mapped;
            List<NativeMethods.INPUT> events = new List<NativeMethods.INPUT>(128);
            int done = 0;
            while (done < count)
            {
                events.Clear();
                int batch = Math.Min(64, count - done);
                for (int i = 0; i < batch; i++)
                {
                    events.Add(CreateKey(NativeMethods.VK_BACK, scan, 0));
                    events.Add(CreateKey(NativeMethods.VK_BACK, scan, NativeMethods.KEYEVENTF_KEYUP));
                }
                if (!VerifyTarget(target, false) || !authorized() || !ModifiersReleased()) return InjectResult.Failure(Interrupted);
                NativeMethods.INPUT[] array = events.ToArray();
                uint sent = NativeMethods.SendInput((uint)array.Length, array, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
                if (sent != (uint)array.Length)
                {
                    return InjectResult.Failure(Interrupted);
                }
                done += batch;
                if (done < count)
                {
                    Thread.Sleep(2);
                }
            }
            return InjectResult.Success();
        }

        public static string Preview(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            StringBuilder sb = new StringBuilder(Math.Min(text.Length, 140) + 8);
            bool pendingSpace = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }
                    if (sb.Length > 0 && !EndsWithSeparator(sb))
                    {
                        sb.Append(" / ");
                        pendingSpace = false;
                    }
                    continue;
                }

                if (c == '\t' || char.IsWhiteSpace(c))
                {
                    if (sb.Length > 0)
                    {
                        pendingSpace = true;
                    }
                    continue;
                }

                if (c < 0x20 || c == 0x7F)
                {
                    continue;
                }

                if (pendingSpace)
                {
                    sb.Append(' ');
                    pendingSpace = false;
                }
                sb.Append(c);

                if (sb.Length >= 120)
                {
                    break;
                }
            }

            string result = sb.ToString();
            while (result.EndsWith(" / ", StringComparison.Ordinal))
            {
                result = result.Substring(0, result.Length - 3);
            }
            return result;
        }

        private static bool EndsWithSeparator(StringBuilder sb)
        {
            int length = sb.Length;
            return length >= 3 && sb[length - 3] == ' ' && sb[length - 2] == '/' && sb[length - 1] == ' ';
        }

        private static string Normalize(string text)
        {
            StringBuilder sb = new StringBuilder(text.Length + 16);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }
                    sb.Append('\n');
                }
                else if (c == '\t')
                {
                    sb.Append("    ");
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private static void AddUnicode(List<NativeMethods.INPUT> events, char value)
        {
            events.Add(CreateKey(0, value, NativeMethods.KEYEVENTF_UNICODE));
            events.Add(CreateKey(0, value, NativeMethods.KEYEVENTF_UNICODE | NativeMethods.KEYEVENTF_KEYUP));
        }

        private static void AddLineBreak(List<NativeMethods.INPUT> events)
        {
            uint mappedEnter = NativeMethods.MapVirtualKey(NativeMethods.VK_RETURN, 0);
            ushort enterScan = mappedEnter == 0 ? (ushort)0x1C : (ushort)mappedEnter;
            uint mappedShift = NativeMethods.MapVirtualKey(NativeMethods.VK_SHIFT, 0);
            ushort shiftScan = mappedShift == 0 ? (ushort)0x2A : (ushort)mappedShift;
            events.Add(CreateKey(NativeMethods.VK_SHIFT, shiftScan, 0));
            events.Add(CreateKey(NativeMethods.VK_RETURN, enterScan, 0));
            events.Add(CreateKey(NativeMethods.VK_RETURN, enterScan, NativeMethods.KEYEVENTF_KEYUP));
            events.Add(CreateKey(NativeMethods.VK_SHIFT, shiftScan, NativeMethods.KEYEVENTF_KEYUP));
        }

        private static NativeMethods.INPUT CreateKey(ushort virtualKey, ushort scanCode, uint flags)
        {
            NativeMethods.INPUT input = new NativeMethods.INPUT();
            input.type = NativeMethods.INPUT_KEYBOARD;
            NativeMethods.KEYBDINPUT keyboard = new NativeMethods.KEYBDINPUT();
            keyboard.wVk = virtualKey;
            keyboard.wScan = scanCode;
            keyboard.dwFlags = flags;
            keyboard.time = 0;
            keyboard.dwExtraInfo = IntPtr.Zero;
            input.u.ki = keyboard;
            return input;
        }
    }
}
