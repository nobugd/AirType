using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace PhoneInput
{
    /// <summary>
    /// Win32 clipboard access for remote-control input. Works from thread-pool
    /// threads (no STA requirement) and restores the previous clipboard text
    /// after the remote client has had time to synchronize the pasted content.
    /// </summary>
    internal static class RemoteClipboard
    {
        private const uint CF_UNICODETEXT = 13;
        private const uint GMEM_MOVEABLE = 0x0002;
        private const int RestoreDelayMs = 1400;

        private static readonly object Gate = new object();
        private static Timer _restoreTimer;
        private static bool _backupActive;
        private static bool _backupHadText;
        private static string _backupText;
        private static string _lastSetText;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool OpenClipboard(IntPtr hWndNewOwner);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool CloseClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool EmptyClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetClipboardData(uint uFormat);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

        [DllImport("user32.dll")]
        private static extern bool IsClipboardFormatAvailable(uint format);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GlobalLock(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalUnlock(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GlobalFree(IntPtr hMem);

        private static bool OpenWithRetry()
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                if (OpenClipboard(IntPtr.Zero))
                {
                    return true;
                }
                Thread.Sleep(20);
            }
            return false;
        }

        private static string ReadClipboardText()
        {
            if (!OpenWithRetry())
            {
                return null;
            }
            try
            {
                if (!IsClipboardFormatAvailable(CF_UNICODETEXT))
                {
                    return null;
                }
                IntPtr handle = GetClipboardData(CF_UNICODETEXT);
                if (handle == IntPtr.Zero)
                {
                    return null;
                }
                IntPtr pointer = GlobalLock(handle);
                if (pointer == IntPtr.Zero)
                {
                    return null;
                }
                try
                {
                    return Marshal.PtrToStringUni(pointer) ?? string.Empty;
                }
                finally
                {
                    GlobalUnlock(handle);
                }
            }
            finally
            {
                CloseClipboard();
            }
        }

        private static bool WriteClipboardTextLocked(string text)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                if (!OpenClipboard(IntPtr.Zero))
                {
                    Thread.Sleep(20);
                    continue;
                }
                try
                {
                    EmptyClipboard();
                    if (text == null)
                    {
                        return true;
                    }
                    int characters = text.Length + 1;
                    IntPtr handle = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)(characters * 2));
                    if (handle == IntPtr.Zero)
                    {
                        return false;
                    }
                    IntPtr pointer = GlobalLock(handle);
                    if (pointer == IntPtr.Zero)
                    {
                        GlobalFree(handle);
                        return false;
                    }
                    try
                    {
                        Marshal.Copy(text.ToCharArray(), 0, pointer, text.Length);
                        Marshal.WriteInt16(pointer, text.Length * 2, 0);
                    }
                    finally
                    {
                        GlobalUnlock(handle);
                    }
                    if (SetClipboardData(CF_UNICODETEXT, handle) == IntPtr.Zero)
                    {
                        GlobalFree(handle);
                        return false;
                    }
                    return true;
                }
                finally
                {
                    CloseClipboard();
                }
            }
            return false;
        }

        public static bool SetText(string text)
        {
            lock (Gate)
            {
                if (!_backupActive)
                {
                    string current = ReadClipboardText();
                    _backupHadText = current != null;
                    _backupText = current;
                    _backupActive = true;
                }
                _lastSetText = text ?? string.Empty;
                bool ok = WriteClipboardTextLocked(text);
                if (!ok && _backupActive)
                {
                    RestoreLocked();
                }
                return ok;
            }
        }

        public static void ScheduleRestore()
        {
            lock (Gate)
            {
                if (!_backupActive)
                {
                    return;
                }
                if (_restoreTimer == null)
                {
                    _restoreTimer = new Timer(OnRestoreTimer, null, Timeout.Infinite, Timeout.Infinite);
                }
                _restoreTimer.Change(RestoreDelayMs, Timeout.Infinite);
            }
        }

        // Restore immediately when the caller failed before pasting.
        public static void CancelPending()
        {
            lock (Gate)
            {
                if (_backupActive)
                {
                    RestoreLocked();
                }
            }
        }

        private static void OnRestoreTimer(object state)
        {
            lock (Gate)
            {
                // Only restore if the clipboard still contains our pasted text.
                // If the user or another app copied something else, leave it alone.
                string current = ReadClipboardText();
                if (current != null && current == _lastSetText)
                {
                    RestoreLocked();
                }
                else
                {
                    _backupActive = false;
                    _backupHadText = false;
                    _backupText = null;
                    _lastSetText = null;
                }
            }
        }

        private static void RestoreLocked()
        {
            if (_backupHadText)
            {
                WriteClipboardTextLocked(_backupText ?? string.Empty);
            }
            else
            {
                WriteClipboardTextLocked(null);
            }
            _backupActive = false;
            _backupHadText = false;
            _backupText = null;
            _lastSetText = null;
        }
    }
}
