using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace PhoneInput
{
    /// <summary>
    /// Detects remote-control client windows. Inside such a window the local
    /// accessibility tree cannot see the remote machine's focused input control,
    /// so focus validation and text injection need remote-specific handling.
    /// </summary>
    internal static class RemoteInput
    {
        // Common remote-control client process names (matched case-insensitively).
        private static readonly HashSet<string> KnownClientProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // Windows Remote Desktop / RemoteApp / FreeRDP
            "mstsc", "msrdc", "rdclient", "windowsapp", "wfreerdp", "wlfreerdp", "sdl-freerdp",
            // Remote desktop tools
            "todesk", "sunloginclient", "sunloginremote", "awesun", "rustdesk", "anydesk",
            "teamviewer", "parsec", "moonlight", "moonlight-qt", "gameviewer", "uuremote",
            "raylink", "ammyy", "iperius", "dwagent",
            // VNC clients
            "vncviewer", "vncviewer64", "tvnviewer", "bvnc", "vnccon",
            // RDP managers and streaming clients
            "mremoteng", "royalts", "remotedesktopmanager", "rdm", "splashtop", "srmgr",
            "jumpdesktop"
        };

        // Fallback window classes used when the process name is unavailable.
        private static readonly HashSet<string> KnownClientClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "TscShellContainerClass", "RAIL_WINDOW"
        };

        // When enabled, any non-shell foreground window is treated as a remote
        // target so unknown remote-control software also works.
        private static volatile bool _compatMode;

        public static bool CompatMode
        {
            get { return _compatMode; }
            set { _compatMode = value; }
        }

        public static bool IsKnownClientProcess(string processName)
        {
            if (string.IsNullOrEmpty(processName))
            {
                return false;
            }
            return KnownClientProcesses.Contains(processName.Trim());
        }

        public static bool IsKnownClientClass(string className)
        {
            if (string.IsNullOrEmpty(className))
            {
                return false;
            }
            return KnownClientClasses.Contains(className.Trim());
        }

        public static bool Detect(IntPtr foreground)
        {
            if (foreground == IntPtr.Zero)
            {
                return false;
            }
            try
            {
                string processName = GetProcessName(foreground);
                if (IsKnownClientProcess(processName))
                {
                    return true;
                }
                string className = GetClassName(foreground);
                if (IsKnownClientClass(className))
                {
                    return true;
                }
            }
            catch
            {
            }
            return _compatMode;
        }

        private static string GetProcessName(IntPtr hwnd)
        {
            try
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0)
                {
                    return string.Empty;
                }
                using (Process process = Process.GetProcessById((int)pid))
                {
                    return process.ProcessName;
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string GetClassName(IntPtr hwnd)
        {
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
    }
}
