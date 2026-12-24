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

    internal sealed class SendResult
    {
        public bool Succeeded;
        public int Status;
        public string Error;

        public static SendResult Success()
        {
            return new SendResult { Succeeded = true, Status = 200 };
        }

        public static SendResult Failure(int status, string error)
        {
            return new SendResult { Succeeded = false, Status = status, Error = error };
        }
    }

    internal sealed class FocusTarget
    {
        public ForegroundKind Kind;
        public IntPtr Foreground;
        public IntPtr Focus;
    }

    internal static class TextInjector
    {
        public const int MaxLength = 10000;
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
            target.Kind = InspectForeground();
            target.Focus = IntPtr.Zero;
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
            return first.Kind == ForegroundKind.OtherApp && second.Kind == ForegroundKind.OtherApp &&
                first.Foreground == second.Foreground && first.Focus == second.Focus;
        }

        public static ForegroundKind InspectForeground()
        {
            IntPtr hwnd = NativeMethods.GetForegroundWindow();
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

        public static InjectResult Type(string text)
        {
            ForegroundKind foreground = InspectForeground();
            if (foreground == ForegroundKind.OwnApp)
            {
                return InjectResult.Failure("电脑上的光标还在轻语窗口里，文字未发送并已保留在手机上。请先在电脑上点一下要输入的地方，再发送。");
            }
            if (foreground == ForegroundKind.NoInput ||
                !InputFocusProbe.IsEditableForeground(NativeMethods.GetForegroundWindow()))
            {
                return InjectResult.Failure("电脑当前没有选中输入框，文字未发送并已保留在手机上。请先在电脑上点一下要输入的地方，再发送。");
            }

            return TypeRaw(text);
        }

        public static InjectResult TypeRaw(string text)
        {
            string normalized = Normalize(text);
            List<NativeMethods.INPUT> events = new List<NativeMethods.INPUT>(140);
            int index = 0;

            while (index < normalized.Length)
            {
                events.Clear();
                int units = 0;

                // Flush in small batches so long messages stay responsive, but never
                // split a surrogate pair across two SendInput calls.
                while (index < normalized.Length && units < 64)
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

                NativeMethods.INPUT[] batch = events.ToArray();
                uint sent = NativeMethods.SendInput((uint)batch.Length, batch, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
                if (sent != (uint)batch.Length)
                {
                    return InjectResult.Failure("文字没能输入到电脑，请再试一次。");
                }

                if (index < normalized.Length)
                {
                    Thread.Sleep(2);
                }
            }

            return InjectResult.Success();
        }

        public static InjectResult PressEnter()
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

        public static InjectResult DeleteBack(int count)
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
                NativeMethods.INPUT[] array = events.ToArray();
                uint sent = NativeMethods.SendInput((uint)array.Length, array, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
                if (sent != (uint)array.Length)
                {
                    return InjectResult.Failure("删除电脑上的文字失败，请再试一次。");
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

        internal static string NormalizeSync(string text)
        {
            return Normalize(text);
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
