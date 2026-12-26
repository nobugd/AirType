using System;
using System.Runtime.InteropServices;
using System.Text;

namespace PhoneInput
{
    // Standard Win32 Edit controls use UTF-16 offsets and CRLFs. Never apply this
    // protocol to RichEdit, browser, password or custom controls.
    internal static class NativeEdit
    {
        private const int GetSelection = 0x00B0, SetSelection = 0x00B1, ReplaceSelection = 0x00C2;
        private const int GetTextLength = 0x000E, GetText = 0x000D;
        private const int AbortIfHung = 2, TimeoutMs = 180;
        private const int Limit = 32000;

        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)]
        private static extern IntPtr Message(IntPtr window, int code, IntPtr w, IntPtr l, int flags, int timeout, out IntPtr result);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)]
        private static extern IntPtr Read(IntPtr window, int code, IntPtr w, StringBuilder l, int flags, int timeout, out IntPtr result);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)]
        private static extern IntPtr Replace(IntPtr window, int code, IntPtr w, string l, int flags, int timeout, out IntPtr result);

        private static bool Selection(IntPtr window, out int start, out int end)
        {
            IntPtr value;
            bool ok = Message(window, GetSelection, IntPtr.Zero, IntPtr.Zero, AbortIfHung, TimeoutMs, out value) != IntPtr.Zero;
            start = (int)(value.ToInt64() & 65535);
            end = (int)((value.ToInt64() >> 16) & 65535);
            return ok && start <= end && end <= Limit;
        }

        public static int Start(IntPtr window)
        {
            int start, end;
            return Selection(window, out start, out end) ? start : -1;
        }

        private static bool Matches(IntPtr window, int anchor, string text)
        {
            IntPtr length, count;
            if (anchor < 0 || Message(window, GetTextLength, IntPtr.Zero, IntPtr.Zero, AbortIfHung, TimeoutMs, out length) == IntPtr.Zero ||
                length.ToInt64() > Limit || length.ToInt64() < anchor + text.Length) return false;
            // Read only as far as the expected caret, compare the session range, retain nothing.
            int capacity = anchor + text.Length + 1;
            StringBuilder buffer = new StringBuilder(capacity);
            if (Read(window, GetText, (IntPtr)capacity, buffer, AbortIfHung, TimeoutMs, out count) == IntPtr.Zero ||
                count.ToInt64() != capacity - 1) return false;
            for (int i = 0; i < text.Length; i++) if (buffer[anchor + i] != text[i]) return false;
            return true;
        }

        private static bool Select(IntPtr window, int start, int end)
        {
            IntPtr ignored;
            int actualStart, actualEnd;
            return Message(window, SetSelection, (IntPtr)start, (IntPtr)end, AbortIfHung, TimeoutMs, out ignored) != IntPtr.Zero &&
                Selection(window, out actualStart, out actualEnd) && actualStart == start && actualEnd == end;
        }

        public static bool Revise(IntPtr window, int anchor, string before, string after, Func<bool> current)
        {
            string oldText = before.Replace("\n", "\r\n");
            string newText = after.Replace("\n", "\r\n");
            int start, end;
            if (anchor < 0 || anchor + newText.Length > Limit || !current() ||
                !Selection(window, out start, out end) || start != end || end != anchor + oldText.Length ||
                !Matches(window, anchor, oldText)) return false;
            if (oldText == newText) return true;
            int prefix = 0, suffix = 0, max = Math.Min(oldText.Length, newText.Length);
            while (prefix < max && oldText[prefix] == newText[prefix]) prefix++;
            if (prefix > 0 && char.IsHighSurrogate(oldText[prefix - 1])) prefix--;
            while (suffix < max - prefix && oldText[oldText.Length - suffix - 1] == newText[newText.Length - suffix - 1]) suffix++;
            if (suffix > 0 && char.IsLowSurrogate(oldText[oldText.Length - suffix])) suffix--;
            string insertion = newText.Substring(prefix, newText.Length - prefix - suffix);
            IntPtr ignored;
            if (!current() || !Select(window, anchor + prefix, end - suffix) || !current()) return false;
            if (Replace(window, ReplaceSelection, (IntPtr)1, insertion, AbortIfHung, TimeoutMs, out ignored) == IntPtr.Zero) return false;
            int caret = anchor + newText.Length;
            return current() && Matches(window, anchor, newText) && Select(window, caret, caret);
        }
    }
}
