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
            // The focused UIA element can be a paragraph, a Qt group or an outer
            // pane. Bind to the actual document view, never the entire Office app.
            bool wordView = IsWordView(processName, foregroundClass, control);
            bool chromium = IsChromiumHost(processName, foregroundClass);
            try
            {
                Task<string> task = Task.Run(() => wordView
                    ? IdentifyWordView(foreground, child)
                    : ProbeUiaCore(processName, chromium));
                return task.Wait(1200) ? task.Result : null;
            }
            catch { return null; }
        }

        internal static bool IsWordView(string processName, string windowClass, string childClass)
        {
            return childClass == "_WwG" && windowClass == "OpusApp" &&
                (string.Equals(processName, "WINWORD", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(processName, "wps", StringComparison.OrdinalIgnoreCase));
        }

        internal static bool IsDocumentTarget(string processName, bool chromium, bool? readOnly)
        {
            // A browser can expose the whole page as a Document. Require the
            // existing editable control check there, not just a text selection.
            if (readOnly == true) return false;
            return IsDocumentEditorProcess(processName) || (!chromium && readOnly == false);
        }

        private static string IdentifyWordView(IntPtr foreground, IntPtr child)
        {
            if (!NativeMethods.IsChild(foreground, child) || !NativeMethods.IsWindowVisible(child) ||
                !NativeMethods.IsWindowEnabled(child)) return null;
            AutomationElement view = AutomationElement.FromHandle(child);
            if (view == null || !view.Current.IsEnabled || view.Current.IsPassword) return null;
            object pattern;
            if (view.TryGetCurrentPattern(ValuePattern.Pattern, out pattern) &&
                ((ValuePattern)pattern).Current.IsReadOnly) return null;
            if (SelectionIsReadOnly(view) == true) return null;
            // SameFocus also verifies both native handles. UIA child runtime IDs
            // may change as Word creates paragraphs or WPS reflows the page.
            return "word-view";
        }

        private static bool? SelectionIsReadOnly(AutomationElement element)
        {
            object pattern;
            if (!element.TryGetCurrentPattern(TextPattern.Pattern, out pattern)) return null;
            TextPattern text = (TextPattern)pattern;
            if (text.SupportedTextSelection == SupportedTextSelection.None) return null;
            var ranges = text.GetSelection();
            if (ranges == null || ranges.Length == 0) return null;
            if (ranges.Length > 1) return true;
            object readOnly = ranges[0].GetAttributeValue(TextPattern.IsReadOnlyAttribute);
            return readOnly as bool?;
        }

        private static string ProbeUiaCore(string processName, bool chromium)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    AutomationElement element = AutomationElement.FocusedElement;
                    if (element == null || !element.Current.IsEnabled || element.Current.IsPassword) return null;
                    if (IsEditableElement(element, processName, chromium))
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

        private static bool IsEditableElement(AutomationElement element, string fallbackProcessName, bool chromium)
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
                // A writable selection also identifies document editors outside
                // the compatibility list. Unknown web documents remain blocked.
                return IsDocumentTarget(processName, chromium || IsChromiumHost(processName, null),
                    SelectionIsReadOnly(element));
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
