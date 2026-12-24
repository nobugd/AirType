using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using QRCoder;

namespace PhoneInput
{
    internal sealed class MainForm : Form
    {
        private const float LogicalWidth = 760f;
        private const float LogicalHeight = 504f;

        private sealed class RecentItem
        {
            public DateTime Time;
            public string Preview;
            public string Text;
            public int Length;
        }

        private float _scale;
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly Icon _formIcon;
        private readonly Icon _trayIconImage;
        private readonly string _uiFamily;
        private readonly Font _fMenu;
        private readonly Font _fMenuBold;

        private WebView2 _webView;
        private StartupSplash _splash;
        private bool _webReady;
        private string _webHtml;

        private sealed class StartupSplash : Control
        {
            private readonly string _family;
            private readonly Icon _icon;
            private readonly float _scale;

            public StartupSplash(bool appleTheme, string family, Icon icon, float scale)
            {
                _family = family;
                _icon = icon;
                _scale = scale;
                Dock = DockStyle.Fill;
                TabStop = false;
                BackColor = appleTheme ? Color.FromArgb(245, 245, 247) : Theme.Backdrop;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                int w = ClientSize.Width;
                int h = ClientSize.Height;
                int iconSize = Math.Max(40, (int)Math.Round(56f * _scale));
                int centerY = h / 2 - (int)Math.Round(34f * _scale);
                if (_icon != null)
                {
                    try
                    {
                        using (Bitmap icon = _icon.ToBitmap())
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.DrawImage(icon, new Rectangle((w - iconSize) / 2, centerY - iconSize / 2, iconSize, iconSize));
                        }
                    }
                    catch (Exception) { }
                }

                using (Font title = new Font(_family, 15f, FontStyle.Bold, GraphicsUnit.Point))
                using (Font sub = new Font(_family, 10f, FontStyle.Regular, GraphicsUnit.Point))
                using (SolidBrush primary = new SolidBrush(Theme.TextPrimary))
                using (SolidBrush muted = new SolidBrush(Theme.TextTertiary))
                using (StringFormat format = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                })
                {
                    float top = centerY + iconSize / 2f + 16f * _scale;
                    g.DrawString("轻语 AirType", title, primary,
                        new RectangleF(0, top, w, 30f * _scale), format);
                    g.DrawString("正在启动…", sub, muted,
                        new RectangleF(0, top + 32f * _scale, w, 24f * _scale), format);
                }
            }
        }

        private static readonly string CatPreference = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhoneInput", "cat.enabled");
        private static readonly string AppearancePreference = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhoneInput", "appearance.mode");
        private static readonly string ThemePreference = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhoneInput", "theme.mode");
        private static readonly string CloseExitPreference = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhoneInput", "close.exit");
        private FloatingBallMode _appearance = LoadAppearancePreference();
        private bool _appleTheme = LoadThemePreference();
        private bool _closeToTray = !File.Exists(CloseExitPreference);
        private bool _allowExit;
        private WindowRim _rim;
        private bool _rimReady;
        private FloatingBallForm _ball;
        private List<NetworkOption> _networks = new List<NetworkOption>();
        private NetworkOption _currentNetwork;
        private LocalHttpServer _server;
        private string _qrDataUrl;
        private volatile string _token = string.Empty;
        private string _url;
        private string _serviceError;
        private bool _serviceReady;
        private bool _starting = true;
        private int _port;
        private int _sending;
        private int _sentTotal;
        private readonly object _syncGate = new object();
        private readonly LiveSyncSession _liveSync = new LiveSyncSession();
        private readonly List<RecentItem> _recent = new List<RecentItem>();

        private bool _cleaned;
        private System.Windows.Forms.Timer _connectionTimer;
        private System.Windows.Forms.Timer _rimTimer;
        private System.Windows.Forms.Timer _postPageTimer;
        private System.Windows.Forms.Timer _ballDelayTimer;
        private bool _postPageStartupScheduled;
        private bool _phoneConnected;
        private bool _settingsPanelPending;

        private static FloatingBallMode LoadAppearancePreference()
        {
#if LITE
            return FloatingBallMode.PetCat;
#else
            try
            {
                if (File.Exists(AppearancePreference))
                {
                    string val = File.ReadAllText(AppearancePreference).Trim();
                    if (string.Equals(val, "lucky", StringComparison.OrdinalIgnoreCase)) return FloatingBallMode.Lucky;
                    if (string.Equals(val, "goldcat", StringComparison.OrdinalIgnoreCase)) return FloatingBallMode.GoldCat;
                    if (string.Equals(val, "petcat", StringComparison.OrdinalIgnoreCase)) return FloatingBallMode.PetCat;
                    if (string.Equals(val, "cat", StringComparison.OrdinalIgnoreCase)) return FloatingBallMode.CatHead;
                    return FloatingBallMode.Glass;
                }
            }
            catch (Exception) { }
            return File.Exists(CatPreference) ? FloatingBallMode.CatHead : FloatingBallMode.Glass;
#endif
        }

        private static bool LoadThemePreference()
        {
            try
            {
                if (File.Exists(ThemePreference))
                {
                    return string.Equals(File.ReadAllText(ThemePreference).Trim(), "apple", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception) { }
            return true;
        }

        public MainForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            BackColor = _appleTheme ? Color.FromArgb(245, 245, 247) : Theme.Backdrop;
            Text = "轻语 AirType";

            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
            {
                _scale = Math.Max(1f, screen.DpiX / 96f);
            }

            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            ClientSize = WindowSize(workArea);
            int x = workArea.Left + Math.Max(0, (workArea.Width - Width) / 2);
            int y = workArea.Top + Math.Max(0, (workArea.Height - Height) / 2);
            Location = new Point(x, y);

            _uiFamily = PickUIFamily();
            _fMenu = new Font(_uiFamily, 10.5f, FontStyle.Regular, GraphicsUnit.Point);
            _fMenuBold = new Font(_uiFamily, 10.5f, FontStyle.Bold, GraphicsUnit.Point);
            AppMenuRenderer.AppleTheme = _appleTheme;

            _connectionTimer = new System.Windows.Forms.Timer();
            _connectionTimer.Interval = 2000;
            _connectionTimer.Tick += OnConnectionTimerTick;

            _formIcon = AppIcon.CreateIcon(Math.Max(16, (int)Math.Round(32f * _scale)));
            Icon = _formIcon;
            _trayIconImage = AppIcon.CreateIcon(Math.Max(16, SystemInformation.SmallIconSize.Width));
            _trayMenu = BuildActionMenu();
            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _trayIconImage;
            _trayIcon.Text = "轻语 AirType · 正在运行";
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    RestoreFromTray();
                }
            };

            _webHtml = BuildWebHtml();
            _splash = new StartupSplash(_appleTheme, _uiFamily, _formIcon, _scale);
            Controls.Add(_splash);
            _splash.BringToFront();
        }

        private void SyncRimVisibility()
        {
            if (_rim == null || _rim.IsDisposed || !_rimReady)
            {
                return;
            }
            if (Visible)
            {
                if (!_rim.Visible)
                {
                    _rim.Show(this);
                }
            }
            else if (_rim.Visible)
            {
                _rim.Visible = false;
            }
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (_rim != null && _rimReady) _rim.Follow(this);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            SyncRimVisibility();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // Kick off the WebView2 runtime before anything else so its cold
            // start overlaps with the window chrome and local service startup.
            InitializeWebViewAsync();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _rim = new WindowRim();
            _rim.SetTheme(_appleTheme);
            // Defer the heavy supersampled shadow/rim render one turn so the
            // splash paints immediately instead of waiting ~100ms behind it.
            // The rim is shown only after its first draw so an uninitialized
            // 300x300 layered window can never flash.
            _rimTimer = new System.Windows.Forms.Timer();
            _rimTimer.Interval = 30;
            _rimTimer.Tick += delegate(object sender, EventArgs ev)
            {
                if (_rimTimer != null)
                {
                    _rimTimer.Stop();
                    _rimTimer.Dispose();
                    _rimTimer = null;
                }
                if (!IsDisposed && !Disposing && _rim != null && !_rim.IsDisposed)
                {
                    _rim.Draw(this, _scale);
                    _rimReady = true;
                    SyncRimVisibility();
                }
            };
            _rimTimer.Start();
            if (_connectionTimer != null)
            {
                _connectionTimer.Start();
            }
        }

        private void SchedulePostPageStartup()
        {
            if (_postPageStartupScheduled || IsDisposed || Disposing)
            {
                return;
            }
            _postPageStartupScheduled = true;
            // The page shell is already on screen: give it one paint turn, then
            // build the QR/state, and only later create the floating ball.
            _postPageTimer = new System.Windows.Forms.Timer();
            _postPageTimer.Interval = 50;
            _postPageTimer.Tick += delegate(object sender, EventArgs e)
            {
                if (_postPageTimer != null)
                {
                    _postPageTimer.Stop();
                    _postPageTimer.Dispose();
                    _postPageTimer = null;
                }
                if (IsDisposed || Disposing)
                {
                    return;
                }
                StartService();
                _ballDelayTimer = new System.Windows.Forms.Timer();
                _ballDelayTimer.Interval = 220;
                _ballDelayTimer.Tick += delegate(object sender2, EventArgs e2)
                {
                    if (_ballDelayTimer != null)
                    {
                        _ballDelayTimer.Stop();
                        _ballDelayTimer.Dispose();
                        _ballDelayTimer = null;
                    }
                    if (IsDisposed || Disposing)
                    {
                        return;
                    }
                    EnsureBall();
                };
                _ballDelayTimer.Start();
            };
            _postPageTimer.Start();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_DPICHANGED)
            {
                Point origin = NativeMethods.SuggestedLocation(m.LParam);
                _scale = (m.WParam.ToInt32() & 0xffff) / 96f;
                base.WndProc(ref m);
                Bounds = new Rectangle(origin, WindowSize(Screen.FromPoint(origin).WorkingArea));
                if (_rim != null && _rimReady) _rim.Draw(this, _scale);
                return;
            }
            if (m.Msg == Program.ShowWindowMessage)
            {
                RestoreFromTray();
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowExit && _closeToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Cleanup();
            base.OnFormClosed(e);
        }

        // ---------------------------------------------------------------------
        // WebView2 host
        // ---------------------------------------------------------------------

        private async void InitializeWebViewAsync()
        {
            try
            {
                string userData = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "PhoneInput", "WebView2");
                Directory.CreateDirectory(userData);

                CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(null, userData);
                if (IsDisposed || Disposing)
                {
                    return;
                }

                WebView2 view = new WebView2();
                view.Dock = DockStyle.Fill;
                view.DefaultBackgroundColor = _appleTheme ? Color.FromArgb(245, 245, 247) : Theme.Backdrop;
                Controls.Add(view);
                _webView = view;
                if (_splash != null && !_splash.IsDisposed)
                {
                    _splash.BringToFront();
                }

                await view.EnsureCoreWebView2Async(environment);
                if (IsDisposed || Disposing)
                {
                    return;
                }

                CoreWebView2 core = view.CoreWebView2;
                CoreWebView2Settings settings = core.Settings;
                settings.IsStatusBarEnabled = false;
                settings.AreDefaultContextMenusEnabled = false;
                settings.AreDevToolsEnabled = false;
                settings.IsZoomControlEnabled = false;
                settings.IsBuiltInErrorPageEnabled = false;
                settings.IsPasswordAutosaveEnabled = false;
                settings.IsGeneralAutofillEnabled = false;
                settings.IsSwipeNavigationEnabled = false;
                settings.IsPinchZoomEnabled = false;

                core.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs args)
                {
                    args.Handled = true;
                };
                core.WebMessageReceived += OnWebMessageReceived;
                core.NavigationCompleted += delegate
                {
                    if (IsDisposed || Disposing)
                    {
                        return;
                    }
                    _webReady = true;
                    PushState();
                    HideSplash();
                    SchedulePostPageStartup();
                };

                core.NavigateToString(_webHtml);
            }
            catch (Exception ex)
            {
                if (Disposing || IsDisposed) return;
                MessageBox.Show(this, "无法打开轻语界面，请检查 Microsoft Edge WebView2 运行时。\n\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                ExitApplication();
            }
        }

        private static string ReadResource(string name)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (stream == null)
                {
                    return string.Empty;
                }
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        private static string BuildWebHtml()
        {
            string html = ReadResource("PhoneInput.web.index.html");
            string css = ReadResource("PhoneInput.web.app.css");
            string js = ReadResource("PhoneInput.corners.js") + "\n" +
                ReadResource("PhoneInput.web.shadows.js") + "\n" +
                ReadResource("PhoneInput.web.app.js");
            return html.Replace("/*__CSS__*/", css).Replace("/*__JS__*/", js);
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string json = e.WebMessageAsJson;
            string action = ExtractJsonString(json, "action");
            if (action == null)
            {
                return;
            }

            switch (action)
            {
                case "ready":
                    _webReady = true;
                    PushState();
                    HideSplash();
                    SchedulePostPageStartup();
                    break;
                case "drag":
                    BeginWindowDrag();
                    break;
                case "minimize":
                    HideToTray();
                    break;
                case "close":
                    RequestCloseWindow();
                    break;
                case "copy":
                    CopyLink();
                    break;
                case "refresh":
                    RefreshQr();
                    break;
                case "switch":
                    SwitchNetworkByAddress(ExtractJsonString(json, "address"));
                    break;
                case "theme":
                    string themeValue = ExtractJsonString(json, "theme");
                    if (string.Equals(themeValue, "apple", StringComparison.OrdinalIgnoreCase))
                    {
                        SetTheme(true);
                    }
                    else if (string.Equals(themeValue, "aurora", StringComparison.OrdinalIgnoreCase))
                    {
                        SetTheme(false);
                    }
                    else
                    {
                        PushState();
                    }
                    break;
                case "appearance":
                    FloatingBallMode requestedMode;
                    if (TryParseAppearance(ExtractJsonString(json, "id"), out requestedMode))
                    {
                        SetAppearance(requestedMode);
                    }
                    else
                    {
                        PushState();
                    }
                    break;
                case "scale":
                    double requestedScale = ExtractJsonNumber(json, "value", -1);
                    if (requestedScale > 0)
                    {
                        SetBallScale((float)requestedScale);
                    }
                    else
                    {
                        PushState();
                    }
                    break;
                case "close-behavior":
                    bool toTrayValue;
                    if (TryExtractJsonBool(json, "toTray", out toTrayValue))
                    {
                        SetCloseBehavior(toTrayValue);
                    }
                    else
                    {
                        PushState();
                    }
                    break;
                case "ball-visible":
                    bool visibleValue;
                    if (TryExtractJsonBool(json, "visible", out visibleValue))
                    {
                        SetBallVisible(visibleValue);
                    }
                    else
                    {
                        PushState();
                    }
                    break;
            }
        }

        private static bool IsJsonDelimiter(string json, int index)
        {
            if (index >= json.Length)
            {
                return true;
            }
            char c = json[index];
            return c == ',' || c == '}' || c == ']' || c == '"' || char.IsWhiteSpace(c);
        }

        private static bool TryExtractJsonBool(string json, string key, out bool value)
        {
            value = false;
            if (string.IsNullOrEmpty(json))
            {
                return false;
            }
            string marker = "\"" + key + "\":";
            int start = json.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0)
            {
                return false;
            }
            start += marker.Length;
            while (start < json.Length && char.IsWhiteSpace(json[start]))
            {
                start++;
            }
            if (start < json.Length && json[start] == '"')
            {
                start++;
            }
            if (start + 4 <= json.Length && string.CompareOrdinal(json, start, "true", 0, 4) == 0 &&
                IsJsonDelimiter(json, start + 4))
            {
                value = true;
                return true;
            }
            if (start + 5 <= json.Length && string.CompareOrdinal(json, start, "false", 0, 5) == 0 &&
                IsJsonDelimiter(json, start + 5))
            {
                value = false;
                return true;
            }
            if (start < json.Length && IsJsonDelimiter(json, start + 1))
            {
                if (json[start] == '1') { value = true; return true; }
                if (json[start] == '0') { value = false; return true; }
            }
            return false;
        }

        private static double ExtractJsonNumber(string json, string key, double fallback)
        {
            if (string.IsNullOrEmpty(json))
            {
                return fallback;
            }
            string marker = "\"" + key + "\":";
            int start = json.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0)
            {
                return fallback;
            }
            start += marker.Length;
            while (start < json.Length && char.IsWhiteSpace(json[start]))
            {
                start++;
            }
            if (start >= json.Length)
            {
                return fallback;
            }
            int end = start;
            while (end < json.Length)
            {
                char c = json[end];
                if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E')
                {
                    end++;
                }
                else
                {
                    break;
                }
            }
            if (end == start || !IsJsonDelimiter(json, end))
            {
                return fallback;
            }
            double value;
            return double.TryParse(json.Substring(start, end - start),
                NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                ? value
                : fallback;
        }

        private static string ExtractJsonString(string json, string key)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }
            string marker = "\"" + key + "\":\"";
            int start = json.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0)
            {
                return null;
            }
            start += marker.Length;
            StringBuilder sb = new StringBuilder();
            for (int i = start; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"')
                {
                    break;
                }
                if (c == '\\' && i + 1 < json.Length)
                {
                    i++;
                    char n = json[i];
                    switch (n)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case '\\': sb.Append('\\'); break;
                        case '"': sb.Append('"'); break;
                        case '/': sb.Append('/'); break;
                        case 'u':
                            if (i + 4 < json.Length)
                            {
                                int code;
                                if (int.TryParse(json.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                {
                                    sb.Append((char)code);
                                }
                                i += 4;
                            }
                            break;
                        default: sb.Append(n); break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private void BeginWindowDrag()
        {
            if (!Visible)
            {
                return;
            }
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
        }

        private void PushState()
        {
            bool connected = IsPhoneConnected();
            if (connected != _phoneConnected)
            {
                _phoneConnected = connected;
                UpdateTrayTooltip();
            }
            if (!_webReady || _webView == null || _webView.IsDisposed || _webView.CoreWebView2 == null)
            {
                return;
            }
            try
            {
                _webView.CoreWebView2.PostWebMessageAsJson(BuildStateJson());
            }
            catch (Exception) { }
            if (Visible)
            {
                TryFlushSettingsPanel();
            }
        }

        private bool IsPhoneConnected()
        {
            if (!_serviceReady || _server == null)
            {
                return false;
            }
            long last = _server.LastClientActivityTimestamp;
            if (last < 0)
            {
                return false;
            }
            long now = Stopwatch.GetTimestamp();
            double seconds = (double)(now - last) / Stopwatch.Frequency;
            return seconds <= 15.0;
        }

        private void OnConnectionTimerTick(object sender, EventArgs e)
        {
            bool connected = IsPhoneConnected();
            if (connected == _phoneConnected)
            {
                return;
            }
            _phoneConnected = connected;
            UpdateTrayTooltip();
            PushState();
        }

        private void UpdateTrayTooltip()
        {
            if (_trayIcon == null)
            {
                return;
            }
            try
            {
                _trayIcon.Text = _phoneConnected ? "轻语 AirType · 手机已连接" : "轻语 AirType · 正在运行";
            }
            catch (Exception) { }
        }

        private void ResetClientActivity()
        {
            if (_server != null)
            {
                _server.ResetClientActivity();
            }
            if (_phoneConnected)
            {
                _phoneConnected = false;
                UpdateTrayTooltip();
            }
        }

        private static string JsonString(string value)
        {
            if (value == null)
            {
                return "null";
            }
            StringBuilder sb = new StringBuilder(value.Length + 2);
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20 || c == '\u2028' || c == '\u2029')
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        private string BuildStateJson()
        {
            bool hasNetwork = _currentNetwork != null;
            string address = (_url != null && hasNetwork)
                ? _currentNetwork.Address + ":" + _port.ToString(CultureInfo.InvariantCulture)
                : string.Empty;

            StringBuilder sb = new StringBuilder(1024);
            sb.Append('{');
            sb.Append("\"type\":\"state\",");
            sb.Append("\"theme\":").Append(JsonString(_appleTheme ? "apple" : "aurora")).Append(',');
            sb.Append("\"serviceError\":").Append(JsonString(_serviceError)).Append(',');
            sb.Append("\"starting\":").Append(_starting ? "true" : "false").Append(',');
            sb.Append("\"serviceReady\":").Append(_serviceReady ? "true" : "false").Append(',');
            sb.Append("\"hasNetwork\":").Append(hasNetwork ? "true" : "false").Append(',');
            sb.Append("\"port\":").Append(_port.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append("\"url\":").Append(JsonString(_url)).Append(',');
            sb.Append("\"address\":").Append(JsonString(address)).Append(',');
            sb.Append("\"qr\":").Append(JsonString(_qrDataUrl)).Append(',');
            sb.Append("\"sentTotal\":").Append(_sentTotal.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append("\"networkLabel\":").Append(JsonString(hasNetwork ? _currentNetwork.Label : string.Empty)).Append(',');
            sb.Append("\"canSwitch\":").Append((_networks != null && _networks.Count > 1) ? "true" : "false").Append(',');

            sb.Append("\"networks\":[");
            for (int i = 0; i < _networks.Count; i++)
            {
                NetworkOption option = _networks[i];
                if (i > 0) sb.Append(',');
                bool current = _currentNetwork != null && option.Address == _currentNetwork.Address;
                sb.Append("{\"label\":").Append(JsonString(option.Label));
                sb.Append(",\"address\":").Append(JsonString(option.Address));
                sb.Append(",\"current\":").Append(current ? "true" : "false").Append('}');
            }
            sb.Append("],");

            sb.Append("\"recent\":[");
            for (int i = 0; i < _recent.Count; i++)
            {
                RecentItem item = _recent[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"time\":").Append(JsonString(item.Time.ToString("HH:mm", CultureInfo.InvariantCulture)));
                sb.Append(",\"preview\":").Append(JsonString(item.Preview));
                sb.Append(",\"text\":").Append(JsonString(item.Text));
                sb.Append(",\"length\":").Append(item.Length.ToString(CultureInfo.InvariantCulture)).Append('}');
            }
            sb.Append("],");
            sb.Append("\"appearance\":").Append(JsonString(AppearanceId(_appearance))).Append(',');
#if LITE
            sb.Append("\"lite\":true,");
#else
            sb.Append("\"lite\":false,");
#endif
            sb.Append("\"ballScale\":").Append(CurrentBallScale().ToString("0.###", CultureInfo.InvariantCulture)).Append(',');
            sb.Append("\"ballScaleMin\":0.80,\"ballScaleMax\":2.0,");
            sb.Append("\"ballVisible\":").Append(IsBallVisible() ? "true" : "false").Append(',');
            sb.Append("\"closeToTray\":").Append(_closeToTray ? "true" : "false").Append(',');
            sb.Append("\"phoneConnected\":").Append(IsPhoneConnected() ? "true" : "false");
            sb.Append('}');
            return sb.ToString();
        }

        // ---------------------------------------------------------------------
        // Service + state
        // ---------------------------------------------------------------------

        private void StartService()
        {
            _starting = false;
            _serviceError = null;
            RefreshNetworkList();
            _token = NewToken();
            TryStartServer();
            UpdateLink();
            PushState();
        }

        private void TryStartServer()
        {
            if (_serviceReady || _server != null)
            {
                return;
            }

            try
            {
                _server = new LocalHttpServer(LocalHttpServer.DefaultPort, delegate { return _token; },
                    HandleIncomingText, HandleSyncRequest);
                _port = _server.Port;
                _serviceReady = true;
                _serviceError = null;
            }
            catch (Exception ex)
            {
                _serviceReady = false;
                _serviceError = "本地服务启动失败：" + ex.Message;
            }
        }

        private void RefreshNetworkList()
        {
            List<NetworkOption> found = NetworkHelper.GetCandidates();
            NetworkOption selected = null;

            if (_currentNetwork != null)
            {
                for (int i = 0; i < found.Count; i++)
                {
                    if (found[i].Address == _currentNetwork.Address)
                    {
                        selected = found[i];
                        break;
                    }
                }
            }

            if (selected == null && found.Count > 0)
            {
                selected = found[0];
            }

            _networks = found;
            _currentNetwork = selected;
        }

        private void UpdateLink()
        {
            _qrDataUrl = null;
            _url = null;

            if (!_serviceReady || _currentNetwork == null)
            {
                UpdateBallStatus();
                PushState();
                return;
            }

            string url = "http://" + _currentNetwork.Address + ":" + _port.ToString(CultureInfo.InvariantCulture) + "/?t=" + _token;
            try
            {
                using (QRCodeGenerator generator = new QRCodeGenerator())
                using (QRCodeData data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M))
                using (QRCode code = new QRCode(data))
                {
                    int pixelsPerModule = Math.Max(2, (int)Math.Ceiling(416f / data.ModuleMatrix.Count));
                    using (Bitmap bitmap = code.GetGraphic(pixelsPerModule, Theme.QrDark, Theme.QrLight, true))
                    using (MemoryStream stream = new MemoryStream())
                    {
                        bitmap.Save(stream, ImageFormat.Png);
                        _qrDataUrl = "data:image/png;base64," + Convert.ToBase64String(stream.ToArray());
                    }
                }
                _url = url;
            }
            catch (Exception ex)
            {
                _qrDataUrl = null;
                _url = null;
                NotifyUser("二维码生成失败：" + ex.Message, true);
            }
            UpdateBallStatus();
            PushState();
        }

        private SendResult HandleIncomingText(string text, bool pressEnter)
        {
            string invalid = TextInjector.Validate(text);
            if (invalid != null)
            {
                return SendResult.Failure(400, invalid);
            }

            if (Interlocked.CompareExchange(ref _sending, 1, 0) != 0)
            {
                return SendResult.Failure(409, "上一条内容还在输入中，请稍等一下再发送。");
            }

            try
            {
                lock (_syncGate)
                {
                    _liveSync.Reset();
                }
                InjectResult injected = TextInjector.Type(text);
                if (!injected.Ok)
                {
                    return SendResult.Failure(422, injected.Error);
                }
                if (pressEnter)
                {
                    InjectResult submitted = TextInjector.PressEnter();
                    if (!submitted.Ok)
                    {
                        return SendResult.Failure(422, submitted.Error);
                    }
                }

                DateTime time = DateTime.Now;
                string preview = TextInjector.Preview(text);
                int length = text.Length;
                PostToUi(delegate
                {
                    _recent.Insert(0, new RecentItem { Time = time, Preview = preview, Text = text, Length = length });
                    if (_recent.Count > 5)
                    {
                        _recent.RemoveAt(5);
                    }
                    _sentTotal++;
                    PushState();
                });
                return SendResult.Success();
            }
            finally
            {
                Interlocked.Exchange(ref _sending, 0);
            }
        }

        private SyncResult HandleSyncRequest(SyncRequest request)
        {
            if (request == null)
            {
                return SyncResult.Failure(400, "同步请求不正确。");
            }
            if (request.Stop)
            {
                SyncResult finalResult = null;
                lock (_syncGate)
                {
                    // The phone sends its final text with the stop request so
                    // the PC input receives the complete text before the session
                    // ends, without racing a separate sync request.
                    if (!string.IsNullOrEmpty(request.Session) && request.Text.Length > 0)
                    {
                        finalResult = _liveSync.Apply(new SyncRequest
                        {
                            Session = request.Session,
                            Text = request.Text,
                            Stop = false,
                            PressEnter = false
                        });
                    }
                    _liveSync.Stop(request.Session);
                }
                if (finalResult != null && !finalResult.Succeeded)
                {
                    return finalResult;
                }
                if (finalResult != null && finalResult.Ended)
                {
                    return SyncResult.Failure(422, finalResult.Error ?? "电脑输入框已失焦，文字未发送并已保留在手机上。");
                }
                return SyncResult.Success();
            }
            if (Interlocked.CompareExchange(ref _sending, 1, 0) != 0)
            {
                return SyncResult.Failure(409, "上一条内容还在输入中，请稍等一下再同步。");
            }
            try
            {
                lock (_syncGate)
                {
                    return _liveSync.Apply(request);
                }
            }
            finally
            {
                Interlocked.Exchange(ref _sending, 0);
            }
        }

        private void PostToUi(Action action)
        {
            if (IsDisposed || Disposing || !IsHandleCreated)
            {
                return;
            }
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException) { }
        }

        private static string NewToken()
        {
            byte[] bytes = new byte[16];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(bytes);
            }
            return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        }

        // ---------------------------------------------------------------------
        // Actions
        // ---------------------------------------------------------------------

        private void CopyLink()
        {
            if (string.IsNullOrEmpty(_url))
            {
                NotifyUser(_serviceReady ? "还没有可复制的链接" : "服务尚未就绪", true);
                return;
            }

            try
            {
                Clipboard.SetText(_url);
                NotifyUser("已复制完整扫码链接", false);
            }
            catch (Exception)
            {
                try
                {
                    Thread.Sleep(60);
                    Clipboard.SetText(_url);
                    NotifyUser("已复制完整扫码链接", false);
                }
                catch (Exception)
                {
                    NotifyUser("复制失败，请再试一次", true);
                }
            }
        }

        private void RefreshQr()
        {
            bool phoneWasConnected = IsPhoneConnected();
            if (!_serviceReady)
            {
                TryStartServer();
            }

            RefreshNetworkList();
            _token = NewToken();
            ResetClientActivity();
            UpdateLink();

            if (!_serviceReady)
            {
                NotifyUser(_serviceError ?? "服务启动失败，请重试", true);
                return;
            }
            if (_currentNetwork == null)
            {
                NotifyUser("没有找到可用的局域网连接", true);
                return;
            }
            NotifyUser(phoneWasConnected ? "二维码已更新，手机需重新扫码" : "二维码已更新，旧链接已失效", false);
        }

        private void SwitchNetworkByAddress(string address)
        {
            if (string.IsNullOrEmpty(address) || _networks == null)
            {
                return;
            }
            for (int i = 0; i < _networks.Count; i++)
            {
                if (_networks[i].Address == address)
                {
                    SwitchNetwork(_networks[i]);
                    return;
                }
            }
        }

        private void SwitchNetwork(NetworkOption option)
        {
            _currentNetwork = option;
            ResetClientActivity();
            UpdateLink();
            NotifyUser("已切换到 " + option.Address, false);
        }

        private void HideToTray()
        {
            _settingsPanelPending = false;
            if (!Visible)
            {
                return;
            }

            Cursor = Cursors.Default;
            Hide();
            ShowInTaskbar = false;

            if (_ball != null && !_ball.IsDisposed && _ball.Visible)
            {
                _ball.ShowBubble("已收起至后台，点我随时回来", false, 2300);
            }
        }

        private void RequestCloseWindow()
        {
            if (_closeToTray)
            {
                HideToTray();
            }
            else
            {
                ExitApplication();
            }
        }

        private void ExitApplication()
        {
            _allowExit = true;
            Close();
        }

        private void RestoreFromTray()
        {
            if (!Visible)
            {
                ShowInTaskbar = true;
                Show();
            }
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }

            Rectangle workArea = Screen.FromRectangle(Bounds).WorkingArea;
            int x = Math.Max(workArea.Left, Math.Min(Left, workArea.Right - Width));
            int y = Math.Max(workArea.Top, Math.Min(Top, workArea.Bottom - Height));
            Location = new Point(x, y);

            Activate();
            try { NativeMethods.SetForegroundWindow(Handle); } catch (Exception) { }
            if (_webView != null && !_webView.IsDisposed)
            {
                try { _webView.Focus(); } catch (Exception) { }
            }
            PushState();
        }

        private ContextMenuStrip BuildActionMenu()
        {
            ContextMenuStrip menu = CreateStyledMenu();

            ToolStripMenuItem openItem = new ToolStripMenuItem("打开轻语");
            openItem.Font = _fMenuBold;
            openItem.Click += delegate { RestoreFromTray(); };

            ToolStripMenuItem copyItem = new ToolStripMenuItem("复制扫码链接");
            copyItem.Click += delegate { CopyLink(); };

            ToolStripMenuItem refreshItem = new ToolStripMenuItem("刷新二维码");
            refreshItem.Click += delegate { RefreshQr(); };

            ToolStripMenuItem ballItem = new ToolStripMenuItem("隐藏悬浮球");
            ballItem.Click += delegate { SetBallVisible(!IsBallVisible()); };

            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出轻语");
            exitItem.Tag = AppMenuRenderer.DangerTag;
            exitItem.ForeColor = Theme.MenuDanger;
            exitItem.Click += delegate { ExitApplication(); };

            menu.Items.Add(openItem);
            menu.Items.Add(copyItem);
            menu.Items.Add(refreshItem);
            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem appearanceMenu = BuildAppearanceMenu();
            if (appearanceMenu != null)
            {
                menu.Items.Add(appearanceMenu);
            }
            menu.Items.Add(BuildSizeMenu());
            ToolStripMenuItem settingsItem = new ToolStripMenuItem("偏好设置…");
            settingsItem.Click += delegate { ShowSettingsPanel(); };
            menu.Items.Add(settingsItem);
            menu.Items.Add(ballItem);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            menu.Opening += delegate
            {
                copyItem.Enabled = !string.IsNullOrEmpty(_url);
                ballItem.Text = IsBallVisible() ? "隐藏悬浮球" : "显示悬浮球";
            };

            return menu;
        }

        private void EnsureBall()
        {
            if (_ball != null && !_ball.IsDisposed)
            {
                return;
            }

            _ball = new FloatingBallForm(RestoreFromTray, _appearance, _uiFamily);
            _ball.SetTheme(_appleTheme);
            _ball.PopupMenu = BuildActionMenu();

            int gap = (int)Math.Round(14f * _scale);
            Rectangle area = Screen.FromRectangle(Bounds).WorkingArea;
            int x = Right + gap;
            if (x + _ball.Width > area.Right)
            {
                x = Left - _ball.Width - gap;
            }
            if (x < area.Left)
            {
                x = area.Right - _ball.Width;
            }
            int y = Top + (int)Math.Round(22f * _scale);
            if (y + _ball.Height > area.Bottom)
            {
                y = area.Bottom - _ball.Height;
            }
            if (y < area.Top)
            {
                y = area.Top;
            }
            _ball.Location = new Point(x, y);
            _ball.Show();
            UpdateBallStatus();
        }

        private ToolStripMenuItem BuildAppearanceMenu()
        {
#if LITE
            return null;
#else
            ToolStripMenuItem appearance = new ToolStripMenuItem("悬浮球外观");
            ContextMenuStrip choices = CreateStyledMenu();
            choices.ShowCheckMargin = true;
            ToolStripMenuItem glass = new ToolStripMenuItem("玻璃球");
            ToolStripMenuItem cat = new ToolStripMenuItem("小猫头像");
            ToolStripMenuItem petCat = new ToolStripMenuItem("趴趴猫 · 奶白");
            ToolStripMenuItem goldCat = new ToolStripMenuItem("趴趴猫 · 金渐层");
            ToolStripMenuItem lucky = new ToolStripMenuItem("Lucky · 灰蓝胸背带");
            glass.Click += delegate { SetAppearance(FloatingBallMode.Glass); };
            cat.Click += delegate { SetAppearance(FloatingBallMode.CatHead); };
            petCat.Click += delegate { SetAppearance(FloatingBallMode.PetCat); };
            goldCat.Click += delegate { SetAppearance(FloatingBallMode.GoldCat); };
            lucky.Click += delegate { SetAppearance(FloatingBallMode.Lucky); };
            choices.Items.Add(glass);
            choices.Items.Add(cat);
            choices.Items.Add(petCat);
            choices.Items.Add(goldCat);
            choices.Items.Add(lucky);
            choices.Opening += delegate
            {
                glass.Checked = _appearance == FloatingBallMode.Glass;
                cat.Checked = _appearance == FloatingBallMode.CatHead;
                petCat.Checked = _appearance == FloatingBallMode.PetCat;
                goldCat.Checked = _appearance == FloatingBallMode.GoldCat;
                lucky.Checked = _appearance == FloatingBallMode.Lucky;
            };
            appearance.DropDown = choices;
            return appearance;
#endif
        }

        private float CurrentBallScale()
        {
            return _ball != null && !_ball.IsDisposed ? _ball.UserScale : BallScalePreference.Load();
        }

        private bool IsBallVisible()
        {
            return _ball != null && !_ball.IsDisposed && _ball.Visible;
        }

        private void SetBallScale(float scale)
        {
            scale = BallScalePreference.Clamp(scale);
            if (_ball != null && !_ball.IsDisposed)
            {
                _ball.SetUserScale(scale);
            }
            else
            {
                BallScalePreference.Save(scale);
            }
            PushState();
        }

        private void SetBallVisible(bool visible)
        {
            if (visible)
            {
                if (!IsBallVisible())
                {
                    EnsureBall();
                    if (_ball != null && !_ball.IsDisposed)
                    {
                        if (!_ball.Visible)
                        {
                            _ball.Show();
                        }
                        _ball.Activate();
                    }
                }
            }
            else if (IsBallVisible())
            {
                _ball.Hide();
            }
            UpdateBallStatus();
            PushState();
        }

        private ToolStripMenuItem BuildSizeMenu()
        {
            ToolStripMenuItem sizeMenu = new ToolStripMenuItem("悬浮球大小");
            ContextMenuStrip choices = CreateStyledMenu();
            choices.ShowCheckMargin = true;

            float[] presets = new float[] { 0.85f, 1.00f, 1.20f, 1.50f, 2.00f };
            string[] labels = new string[] { "小（85%）", "中（100%）", "大（120%，默认）", "特大（150%）", "超大（200%）" };
            ToolStripMenuItem[] presetItems = new ToolStripMenuItem[presets.Length];
            for (int i = 0; i < presets.Length; i++)
            {
                float value = presets[i];
                ToolStripMenuItem item = new ToolStripMenuItem(labels[i]);
                item.Click += delegate { SetBallScale(value); };
                presetItems[i] = item;
                choices.Items.Add(item);
            }

            choices.Opening += delegate
            {
                float current = CurrentBallScale();
                for (int i = 0; i < presetItems.Length; i++)
                {
                    presetItems[i].Checked = Math.Abs(current - presets[i]) < 0.015f;
                }
            };
            sizeMenu.DropDown = choices;
            return sizeMenu;
        }

        private void SetCloseBehavior(bool toTray)
        {
            if (_closeToTray != toTray)
            {
                _closeToTray = toTray;
                try
                {
                    if (toTray)
                    {
                        if (File.Exists(CloseExitPreference)) File.Delete(CloseExitPreference);
                    }
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(CloseExitPreference));
                        File.WriteAllText(CloseExitPreference, string.Empty);
                    }
                }
                catch (IOException) { NotifyUser("关闭行为已切换，但无法保存偏好", true); }
                catch (UnauthorizedAccessException) { NotifyUser("关闭行为已切换，但无法保存偏好", true); }
            }
            PushState();
        }

        private void SetTheme(bool appleTheme)
        {
            if (_appleTheme != appleTheme)
            {
                _appleTheme = appleTheme;
                AppMenuRenderer.AppleTheme = _appleTheme;
                SyncMenuTheme(_trayMenu);
                if (_ball != null && !_ball.IsDisposed)
                {
                    SyncMenuTheme(_ball.PopupMenu);
                }
                Color bg = _appleTheme ? Color.FromArgb(245, 245, 247) : Theme.Backdrop;
                BackColor = bg;
                if (_webView != null && !_webView.IsDisposed)
                {
                    _webView.DefaultBackgroundColor = bg;
                }
                if (_rim != null && !_rim.IsDisposed)
                {
                    _rim.SetTheme(_appleTheme);
                    _rim.Draw(this, _scale);
                }
                if (_ball != null && !_ball.IsDisposed)
                {
                    _ball.SetTheme(_appleTheme);
                }
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(ThemePreference));
                    File.WriteAllText(ThemePreference, _appleTheme ? "apple" : "aurora");
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            PushState();
        }

        private static string AppearanceId(FloatingBallMode mode)
        {
            switch (mode)
            {
                case FloatingBallMode.CatHead: return "cat";
                case FloatingBallMode.PetCat: return "petcat";
                case FloatingBallMode.GoldCat: return "goldcat";
                case FloatingBallMode.Lucky: return "lucky";
                default: return "glass";
            }
        }

        private static bool TryParseAppearance(string id, out FloatingBallMode mode)
        {
            mode = FloatingBallMode.Glass;
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }
            switch (id.Trim().ToLowerInvariant())
            {
                case "glass": mode = FloatingBallMode.Glass; return true;
                case "cat": mode = FloatingBallMode.CatHead; return true;
                case "petcat": mode = FloatingBallMode.PetCat; return true;
                case "goldcat": mode = FloatingBallMode.GoldCat; return true;
                case "lucky": mode = FloatingBallMode.Lucky; return true;
                default: return false;
            }
        }

        private void SetAppearance(FloatingBallMode mode)
        {
#if LITE
            mode = FloatingBallMode.PetCat;
#endif
            if (_appearance != mode)
            {
                _appearance = mode;
                if (_ball != null && !_ball.IsDisposed)
                {
                    _ball.SetAppearance(mode);
                }
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(AppearancePreference));
                    File.WriteAllText(AppearancePreference, AppearanceId(mode));
                    if (mode == FloatingBallMode.CatHead)
                    {
                        File.WriteAllText(CatPreference, string.Empty);
                    }
                    else if (File.Exists(CatPreference))
                    {
                        File.Delete(CatPreference);
                    }
                }
                catch (IOException) { NotifyUser("外观已切换，无法保存偏好", true); }
                catch (UnauthorizedAccessException) { NotifyUser("外观已切换，无法保存偏好", true); }
            }
            PushState();
        }

        private void ShowSettingsPanel()
        {
            bool wasPending = _settingsPanelPending;
            RestoreFromTray();
            if (wasPending && !_settingsPanelPending)
            {
                // RestoreFromTray's PushState already flushed the pending open-panel message.
                return;
            }
            if (TryPostSettingsPanel())
            {
                _settingsPanelPending = false;
            }
            else
            {
                _settingsPanelPending = true;
            }
        }

        private bool TryFlushSettingsPanel()
        {
            if (!_settingsPanelPending)
            {
                return false;
            }
            if (!TryPostSettingsPanel())
            {
                return false;
            }
            _settingsPanelPending = false;
            return true;
        }

        private bool TryPostSettingsPanel()
        {
            if (!Visible || !_webReady || _webView == null || _webView.IsDisposed || _webView.CoreWebView2 == null)
            {
                return false;
            }
            try
            {
                _webView.CoreWebView2.PostWebMessageAsJson("{\"type\":\"open-panel\",\"panel\":\"settings\"}");
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void UpdateBallStatus()
        {
            if (_ball == null || _ball.IsDisposed)
            {
                return;
            }
            int status = _starting ? 0 : (_qrDataUrl != null ? 1 : 2);
            _ball.SetStatus(status);
        }

        private void NotifyUser(string message, bool error)
        {
            if (_webReady && _webView != null && !_webView.IsDisposed && _webView.CoreWebView2 != null)
            {
                try
                {
                    _webView.CoreWebView2.PostWebMessageAsJson(
                        "{\"type\":\"toast\",\"message\":" + JsonString(message) +
                        ",\"error\":" + (error ? "true" : "false") + "}");
                }
                catch (Exception) { }
            }

            if (!Visible)
            {
                if (_ball != null && !_ball.IsDisposed && _ball.Visible)
                {
                    _ball.ShowBubble(message, error, error ? 3400 : 2200);
                }
                else if (_trayIcon != null)
                {
                    try
                    {
                        _trayIcon.ShowBalloonTip(1800, "轻语 AirType", message, ToolTipIcon.None);
                    }
                    catch (Exception) { }
                }
            }
        }

        private static void SyncMenuTheme(ToolStrip menu)
        {
            GlassContextMenuStrip glass = menu as GlassContextMenuStrip;
            if (glass != null && !glass.IsDisposed)
            {
                glass.SyncPalette();
            }
            if (menu == null || menu.IsDisposed) return;
            for (int i = 0; i < menu.Items.Count; i++)
            {
                ToolStripMenuItem item = menu.Items[i] as ToolStripMenuItem;
                if (item != null && item.HasDropDownItems)
                {
                    SyncMenuTheme(item.DropDown);
                }
            }
        }

        private ContextMenuStrip CreateStyledMenu()
        {
            GlassContextMenuStrip menu = new GlassContextMenuStrip();
            menu.Font = _fMenu;
            return menu;
        }

        // ---------------------------------------------------------------------
        // Window + lifecycle
        // ---------------------------------------------------------------------

        private Size WindowSize(Rectangle area)
        {
            return new Size(Math.Min(area.Width, (int)Math.Round(LogicalWidth * _scale)),
                Math.Min(area.Height, (int)Math.Round(LogicalHeight * _scale)));
        }

        private static string PickUIFamily()
        {
            string[] preferred = new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI", "Noto Sans SC" };
            for (int p = 0; p < preferred.Length; p++)
            {
                try
                {
                    using (FontFamily family = new FontFamily(preferred[p]))
                    {
                        return family.Name;
                    }
                }
                catch (Exception) { }
            }
            return SystemFonts.MessageBoxFont != null ? SystemFonts.MessageBoxFont.FontFamily.Name : "Segoe UI";
        }

        private void HideSplash()
        {
            if (_splash == null)
            {
                return;
            }
            StartupSplash splash = _splash;
            _splash = null;
            try
            {
                splash.Visible = false;
                Controls.Remove(splash);
                splash.Dispose();
            }
            catch (Exception) { }
        }

        private void Cleanup()
        {
            if (_cleaned)
            {
                return;
            }
            _cleaned = true;
            _webReady = false;
            _settingsPanelPending = false;
            HideSplash();
            if (_rimTimer != null)
            {
                try { _rimTimer.Stop(); } catch (Exception) { }
                try { _rimTimer.Dispose(); } catch (Exception) { }
                _rimTimer = null;
            }
            if (_postPageTimer != null)
            {
                try { _postPageTimer.Stop(); } catch (Exception) { }
                try { _postPageTimer.Dispose(); } catch (Exception) { }
                _postPageTimer = null;
            }
            if (_ballDelayTimer != null)
            {
                try { _ballDelayTimer.Stop(); } catch (Exception) { }
                try { _ballDelayTimer.Dispose(); } catch (Exception) { }
                _ballDelayTimer = null;
            }
            if (_connectionTimer != null)
            {
                try { _connectionTimer.Stop(); } catch (Exception) { }
                try { _connectionTimer.Dispose(); } catch (Exception) { }
                _connectionTimer = null;
            }
            _rimReady = false;
            if (_rim != null)
            {
                _rim.Dispose();
                _rim = null;
            }

            if (_server != null)
            {
                try { _server.Dispose(); } catch (Exception) { }
                _server = null;
            }
            if (_trayIcon != null)
            {
                try { _trayIcon.Visible = false; } catch (Exception) { }
                try { _trayIcon.Dispose(); } catch (Exception) { }
            }
            if (_trayMenu != null)
            {
                try { _trayMenu.Dispose(); } catch (Exception) { }
            }
            if (_ball != null)
            {
                try { _ball.Close(); } catch (Exception) { }
                try { _ball.Dispose(); } catch (Exception) { }
                _ball = null;
            }
            if (_fMenu != null)
            {
                try { _fMenu.Dispose(); } catch (Exception) { }
            }
            if (_fMenuBold != null)
            {
                try { _fMenuBold.Dispose(); } catch (Exception) { }
            }
            if (_trayIconImage != null)
            {
                try { _trayIconImage.Dispose(); } catch (Exception) { }
            }
            if (_formIcon != null)
            {
                try { _formIcon.Dispose(); } catch (Exception) { }
            }
        }

    }
}
