 using System;
 using System.Diagnostics;
 using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace PhoneInput
{
    /// <summary>
    /// Checks whether the foreground window currently has keyboard focus on an
    /// editable text control. Used before typing/sending so text is not typed
    /// into a non-input window (and then cleared from the phone).
    /// </summary>
    internal static class InputFocusProbe
    {
        // Qt/custom-drawn chat clients do not expose standard edit controls or a
        // useful UI Automation tree; treat their foreground window as input-capable.
        private static readonly string[] CustomInputProcesses =
        {
            "weixin", "wechat", "qq", "tim", "wxwork", "dingtalk", "telegram"
        };

        // Electron/Chromium chat and document apps may expose their editor as a
        // Document container without a writable ValuePattern.
        private static readonly string[] DocumentEditorProcesses =
        {
            "winword", "wps", "et", "wpp", "excel", "notepad", "notepad++", "wordpad",
            "windowsterminal", "conhost"
        };

        private static readonly string[] ChromiumProcesses =
        {
            "chrome", "msedge", "brave", "chromium", "vivaldi", "opera"
        };

        public static bool IsEditableForeground(IntPtr foreground)
        {
            if (foreground == IntPtr.Zero)
            {
                return false;
            }

            string processName = GetProcessName(foreground);
            if (IsCustomInputProcess(processName))
            {
                return true;
            }

            string foregroundClass = GetClassName(foreground);
            if (IsEditClass(GetClassName(GetFocusedChild(foreground))) ||
                IsEditClass(foregroundClass))
            {
                return true;
            }

            bool chromium = IsChromiumHost(processName, foregroundClass);
            return ProbeUia(processName, chromium);
        }

        private static bool ProbeUia(string processName, bool chromium)
        {
            try
            {
                Task<bool> task = Task.Run(() => ProbeUiaCore(processName, chromium));
                if (task.Wait(1200))
                {
                    return task.Result;
                }
            }
            catch
            {
                // UIA can fail or stall for protected/hung target windows.
            }
            return false;
        }

        private static bool ProbeUiaCore(string processName, bool chromium)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    AutomationElement element = AutomationElement.FocusedElement;
                    if (element != null)
                    {
                        if (IsEditableElement(element, processName))
                        {
                            return true;
                        }
                        if (attempt == 0 && (chromium || IsDocumentEditorProcess(processName)) &&
                            IsOpaqueFocusedElement(element))
                        {
                            // Chromium/WinUI build accessibility trees lazily; give
                            // them one short retry when only the window/pane appears.
                            Thread.Sleep(150);
                            continue;
                        }
                    }
                }
                catch
                {
                }
                break;
            }
            return false;
        }

        private static bool IsOpaqueFocusedElement(AutomationElement element)
        {
            try
            {
                ControlType type = element.Current.ControlType;
                if (type == ControlType.Window)
                {
                    return true;
                }
                if (type == ControlType.Pane)
                {
                    return !string.Equals(element.Current.ClassName, "ClientView", StringComparison.Ordinal);
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool IsEditableElement(AutomationElement element, string fallbackProcessName)
        {
            ControlType type = element.Current.ControlType;
            string processName = fallbackProcessName;
            try
            {
                int pid = element.Current.ProcessId;
                if (pid > 0)
                {
                    processName = GetProcessNameById(pid);
                }
            }
            catch
            {
            }

            bool editLike = type == ControlType.Edit || type == ControlType.ComboBox ||
                type == ControlType.Document || type == ControlType.Custom ||
                type == ControlType.Pane;
            if (!editLike)
            {
                return false;
            }

            object pattern;
            if (element.TryGetCurrentPattern(ValuePattern.Pattern, out pattern))
            {
                var value = (ValuePattern)pattern;
                if (!value.Current.IsReadOnly)
                {
                    return true;
                }
                // An explicitly read-only value control is never an input target.
                return false;
            }

            if (type == ControlType.Edit)
            {
                // Password / secured fields may not expose ValuePattern.
                return element.Current.IsEnabled;
            }

            if (type == ControlType.ComboBox)
            {
                return false;
            }

            if (type == ControlType.Document)
            {
                if (IsDocumentEditorProcess(processName))
                {
                    return true;
                }
                // Read-only web documents (page body, PDF) are not input boxes.
                return false;
            }

            if (type == ControlType.Pane)
            {
                // Editable web content (contenteditable / ProseMirror editors)
                // is exposed by Chromium as an unnamed ClientView pane.
                try
                {
                    return string.Equals(element.Current.ClassName, "ClientView", StringComparison.Ordinal);
                }
                catch
                {
                    return false;
                }
            }

            return false;
        }

        private static IntPtr GetFocusedChild(IntPtr foreground)
        {
            try
            {
                uint pid;
                uint threadId = NativeMethods.GetWindowThreadProcessId(foreground, out pid);
                if (threadId == 0)
                {
                    return IntPtr.Zero;
                }
                NativeMethods.GUITHREADINFO info = new NativeMethods.GUITHREADINFO();
                info.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.GUITHREADINFO));
                if (NativeMethods.GetGUIThreadInfo(threadId, ref info))
                {
                    return info.hwndFocus;
                }
            }
            catch
            {
            }
            return IntPtr.Zero;
        }

        private static string GetClassName(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return string.Empty;
            }
            try
            {
                StringBuilder name = new StringBuilder(128);
                int length = NativeMethods.GetClassName(hwnd, name, name.Capacity);
                return length > 0 ? name.ToString() : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static bool IsEditClass(string className)
        {
            if (string.IsNullOrEmpty(className))
            {
                return false;
            }
            if (className == "Edit" || className == "TEdit" || className == "TMemo" ||
                className == "Scintilla")
            {
                return true;
            }
            if (className.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase) ||
                className.StartsWith("WindowsForms10.EDIT", StringComparison.OrdinalIgnoreCase) ||
                className.StartsWith("WindowsForms10.RichEdit", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return false;
        }

        private static string GetProcessName(IntPtr hwnd)
        {
            try
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                return GetProcessNameById((int)pid);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string GetProcessNameById(int pid)
        {
            if (pid <= 0)
            {
                return string.Empty;
            }
            try
            {
                return Process.GetProcessById(pid).ProcessName;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static bool IsChromiumHost(string processName, string foregroundClass)
        {
            if (!string.IsNullOrEmpty(foregroundClass) &&
                foregroundClass.StartsWith("Chrome_WidgetWin_", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            for (int i = 0; i < ChromiumProcesses.Length; i++)
            {
                if (string.Equals(processName, ChromiumProcesses[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsCustomInputProcess(string processName)
        {
            for (int i = 0; i < CustomInputProcesses.Length; i++)
            {
                if (string.Equals(processName, CustomInputProcesses[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsDocumentEditorProcess(string processName)
        {
            for (int i = 0; i < DocumentEditorProcesses.Length; i++)
            {
                if (string.Equals(processName, DocumentEditorProcesses[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
