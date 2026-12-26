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
        // Only allow the compatibility fallback for opaque surfaces in known chat clients.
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

        // The UIA runtime id distinguishes different web inputs sharing a window handle.
        public static string Identify(IntPtr foreground, IntPtr child)
        {
            if (foreground == IntPtr.Zero || child == IntPtr.Zero) return null;
            string processName = GetProcessName(foreground);
            string foregroundClass = GetClassName(foreground);
            string control = GetClassName(child);
            if (IsEditClass(control))
            {
                if (control != "Scintilla")
                {
                    // GWL_STYLE, ES_READONLY, ES_PASSWORD, WS_DISABLED.
                    int style = NativeMethods.GetWindowLong(child, -16);
                    if (style == 0 || (style & (0x800 | 0x20 | 0x08000000)) != 0) return null;
                    if (control == "Edit" || control.StartsWith("WindowsForms10.EDIT", StringComparison.OrdinalIgnoreCase))
                        return "edit";
                }
                return "native";
            }
            bool chromium = IsChromiumHost(processName, foregroundClass);
            try
            {
                Task<string> task = Task.Run(() => ProbeUiaCore(processName, chromium));
                return task.Wait(1200) ? task.Result : null;
            }
            catch { return null; }
        }

        private static string ProbeUiaCore(string processName, bool chromium)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    AutomationElement element = AutomationElement.FocusedElement;
                    if (element == null || !element.Current.IsEnabled || element.Current.IsPassword) return null;
                    if (IsEditableElement(element, processName))
                        return "uia:" + string.Join(".", element.GetRuntimeId());
                    if (attempt == 0 && (chromium || IsDocumentEditorProcess(processName)) &&
                        IsOpaqueFocusedElement(element))
                    {
                        Thread.Sleep(150);
                        continue;
                    }
                    // Some custom chat clients expose only an opaque top-level surface.
                    if (IsCustomInputProcess(processName) && IsOpaqueFocusedElement(element))
                        return "opaque:" + string.Join(".", element.GetRuntimeId());
                }
                catch { return null; }
                break;
            }
            return null;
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
                // Some editors do not expose ValuePattern.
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
                using (Process process = Process.GetProcessById(pid)) return process.ProcessName;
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
