using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace PhoneInput
{
    internal static class BallScalePreference
    {
        public const float Min = 0.80f;
        public const float Max = 2.00f;
        public const float Default = 1.20f;

        private static string FilePath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "PhoneInput", "size.scale");
            }
        }

        public static float Clamp(float value)
        {
            return Math.Max(Min, Math.Min(Max, value));
        }

        public static float Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    float value;
                    if (float.TryParse(File.ReadAllText(FilePath).Trim(), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out value))
                    {
                        return Clamp(value);
                    }
                }
            }
            catch (Exception) { }
            return Default;
        }

        public static void Save(float value)
        {
            try
            {
                string path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, Clamp(value).ToString("0.###", CultureInfo.InvariantCulture));
            }
            catch (Exception) { }
        }
    }

    internal enum FloatingBallMode
    {
        Glass = 0,
        CatHead = 1,
        PetCat = 2,
        GoldCat = 3,
        Lucky = 4
    }

    // Always-on-top floating ball / desktop cat rendered as a per-pixel alpha layered window.
    internal sealed class FloatingBallForm : Form
    {
        private const float LogicalSize = 62f;
        private const float LogicalBall = 44f;
        private const float LogicalMargin = 9f;
        private const float PetLogicalWidth = 112f;
        private const float PetLogicalHeight = 88f;
        private const float PetLogicalMargin = 10f;
        private const float Peek = 12f;
        private const int TuckDelay = 300;
        private const int TuckDuration = 190;
        private const int RevealDuration = 140;
        private const int WsExLayered = 0x00080000;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExNoActivate = 0x08000000;

        private float _scale;
        private float _userScale = BallScalePreference.Default;
        private readonly Action _openAction;
        private FloatingBallMode _mode;
        private readonly Timer _hoverTimer;
        private readonly Timer _hideTimer;
        private readonly Timer _animTimer;
        private readonly Timer _petTimer;
        private readonly Random _rng = new Random();
        private DockStyle _edge;
        private float _tuckProgress;
        private float _animFrom;
        private float _animTo;
        private DateTime _animStarted;
        private int _animDuration;
        private readonly ToolTip _tip;
        private readonly FloatingBubbleForm _bubble;
        private bool _hover;
        private bool _pressed;
        private bool _dragging;
        private int _dragDirection;
        private DateTime _dragStartedAt = DateTime.UtcNow;
        private Point _dragStartCursor;
        private Point _dragStartLocation;
        private int _status;

        // Full-body cat animation state
        private string _loadedSpritePrefix;
        private Bitmap _luckyAtlas;
        private Bitmap _petIdle;
        private Bitmap _petPlayBlink;
        private Bitmap _petPlayLook;
        private Bitmap _petPlayPaw;
        private Bitmap _petWake;
        private Bitmap _petGrab1;
        private Bitmap _petGrab2;
        private Bitmap _petGrab3;
        private Bitmap _petYawn1;
        private Bitmap _petYawn2;
        private Bitmap _petSleepDown;
        private Bitmap _petSleep1;
        private Bitmap _petSleep2;
        private Bitmap _petPeek;
        private Bitmap _petPeekBottom;
        private Bitmap _petPeekPerk;
        private Bitmap _petPeekBottomPerk;
        // 悬停时记录抬爪起点，离开时记录收爪完成、开始自玩的时刻。
        private DateTime _petPhaseStart = DateTime.UtcNow;
        private const int SleepStartMs = 13300;
        private const float SideReveal = 42f;
        private const float VerticalReveal = 34f;
        private DateTime _nextPeekAt = DateTime.UtcNow.AddSeconds(4);
        private DateTime _peekStarted;
        private bool _peeking;
        private const double PeekInMs = 420.0;
        private const double PeekHoldMs = 2300.0;
        private const double PeekOutMs = 360.0;

        public ContextMenuStrip PopupMenu { get; set; }

        public FloatingBallForm(Action openAction, FloatingBallMode mode, string fontFamily)
        {
            _openAction = openAction;
            _mode = mode;
#if LITE
            _mode = FloatingBallMode.PetCat;
#endif

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            MaximizeBox = false;
            MinimizeBox = false;
            Text = "轻语悬浮球";
            BackColor = Color.Black;

            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
            {
                _scale = Math.Max(1f, screen.DpiX / 96f);
            }
            _userScale = BallScalePreference.Load();

            LoadPetSprites();
            ApplyLogicalSize();

            _bubble = new FloatingBubbleForm(fontFamily);

            _hideTimer = new Timer { Interval = TuckDelay };
            _hideTimer.Tick += delegate
            {
                _hideTimer.Stop();
                if (_edge == DockStyle.None || _hover || _pressed || !Visible) return;
                if (PopupMenu != null && PopupMenu.Visible)
                {
                    _hideTimer.Start();
                    return;
                }
                AnimateTuck(true);
            };
            _animTimer = new Timer { Interval = 16 };
            _animTimer.Tick += delegate
            {
                double elapsed = (DateTime.UtcNow - _animStarted).TotalMilliseconds;
                float t = (float)Math.Min(1.0, elapsed / Math.Max(1, _animDuration));
                float eased = _animTo > _animFrom ? EaseInOut(t) : EaseOut(t);
                _tuckProgress = _animFrom + (_animTo - _animFrom) * eased;
                if (t >= 1f)
                {
                    _tuckProgress = _animTo;
                    _animTimer.Stop();
                    if (_tuckProgress >= 0.99f && IsPetMode)
                    {
                        ScheduleNextPeek();
                    }
                }
                Render();
            };
            _petTimer = new Timer { Interval = 33 };
            _petTimer.Tick += OnPetTick;

            _tip = new ToolTip();
            _tip.InitialDelay = 350;
            _tip.ShowAlways = true;
            _hoverTimer = new Timer();
            _hoverTimer.Interval = 1100;
            _hoverTimer.Tick += delegate
            {
                _hoverTimer.Stop();
                if (_hover && Visible)
                {
                    ShowBubble("轻语 AirType · 单击打开，拖动移动，右键更多", false, 2400);
                }
            };
        }

        private bool IsPetMode
        {
            get
            {
                return _mode == FloatingBallMode.PetCat || _mode == FloatingBallMode.GoldCat ||
                    _mode == FloatingBallMode.Lucky;
            }
        }
        private string ActiveSpritePrefix
        {
            get
            {
                if (_mode == FloatingBallMode.GoldCat) return "goldcat";
                if (_mode == FloatingBallMode.Lucky) return "lucky";
                return "cat";
            }
        }
        private float CurrentLogicalWidth { get { return IsPetMode ? PetLogicalWidth : LogicalSize; } }
        private float CurrentLogicalHeight { get { return IsPetMode ? PetLogicalHeight : LogicalSize; } }
        private float CurrentLogicalMargin { get { return IsPetMode ? PetLogicalMargin : LogicalMargin; } }
        private float EffectiveScale { get { return _scale * _userScale; } }

        public float UserScale { get { return _userScale; } }

        public void SetUserScale(float value)
        {
            value = BallScalePreference.Clamp(value);
            if (Math.Abs(value - _userScale) < 0.001f)
            {
                return;
            }
            Point center = new Point(Left + Width / 2, Top + Height / 2);
            _userScale = value;
            _peeking = false;
            ApplyLogicalSize();
            Rectangle area = Screen.FromPoint(center).WorkingArea;
            int margin = (int)Math.Round(CurrentLogicalMargin * EffectiveScale);
            int nx = Math.Max(area.Left - margin, Math.Min(center.X - Width / 2, area.Right - Width + margin));
            int ny = Math.Max(area.Top - margin, Math.Min(center.Y - Height / 2, area.Bottom - Height + margin));
            Location = new Point(nx, ny);
            if (_edge != DockStyle.None)
            {
                SnapToEdge(area);
            }
            if (_bubble != null && !_bubble.IsDisposed)
            {
                _bubble.DismissImmediate();
            }
            BallScalePreference.Save(_userScale);
            Render();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if ((ModifierKeys & Keys.Control) == Keys.Control)
            {
                float step = e.Delta > 0 ? 0.08f : -0.08f;
                SetUserScale(_userScale + step);
                ShowBubble("悬浮球大小：" + (int)Math.Round(_userScale * 100f) + "%", false, 950);
                HandledMouseEventArgs handled = e as HandledMouseEventArgs;
                if (handled != null)
                {
                    handled.Handled = true;
                }
            }
        }

        private void ApplyLogicalSize()
        {
            ClientSize = new Size(
                (int)Math.Round(CurrentLogicalWidth * EffectiveScale),
                (int)Math.Round(CurrentLogicalHeight * EffectiveScale));
        }

        private void DisposePetSprites()
        {
            if (_luckyAtlas != null) { _luckyAtlas.Dispose(); _luckyAtlas = null; }
            if (_petIdle != null) { _petIdle.Dispose(); _petIdle = null; }
            if (_petPlayBlink != null) { _petPlayBlink.Dispose(); _petPlayBlink = null; }
            if (_petPlayLook != null) { _petPlayLook.Dispose(); _petPlayLook = null; }
            if (_petPlayPaw != null) { _petPlayPaw.Dispose(); _petPlayPaw = null; }
            if (_petWake != null) { _petWake.Dispose(); _petWake = null; }
            if (_petGrab2 != null && _petGrab2 != _petGrab1) _petGrab2.Dispose();
            if (_petGrab3 != null && _petGrab3 != _petGrab1) _petGrab3.Dispose();
            if (_petGrab1 != null) _petGrab1.Dispose();
            _petGrab1 = _petGrab2 = _petGrab3 = null;
            if (_petYawn2 != null && _petYawn2 != _petYawn1) _petYawn2.Dispose();
            if (_petYawn1 != null) _petYawn1.Dispose();
            _petYawn1 = _petYawn2 = null;
            if (_petSleepDown != null) { _petSleepDown.Dispose(); _petSleepDown = null; }
            if (_petSleep2 != null && _petSleep2 != _petSleep1) _petSleep2.Dispose();
            if (_petSleep1 != null) _petSleep1.Dispose();
            _petSleep1 = _petSleep2 = null;
            if (_petPeek != null) { _petPeek.Dispose(); _petPeek = null; }
            if (_petPeekPerk != null) { _petPeekPerk.Dispose(); _petPeekPerk = null; }
            if (_petPeekBottomPerk != null) { _petPeekBottomPerk.Dispose(); _petPeekBottomPerk = null; }
            if (_petPeekBottom != null && _petPeekBottom != _petIdle) _petPeekBottom.Dispose();
            _petPeekBottom = null;
            _loadedSpritePrefix = null;
        }

        private void LoadPetSprites()
        {
            string prefix = ActiveSpritePrefix;
            if (_loadedSpritePrefix == prefix && ((prefix == "lucky" && _luckyAtlas != null) ||
                (prefix != "lucky" && _petIdle != null)))
            {
                return;
            }
            DisposePetSprites();
            _loadedSpritePrefix = prefix;
            if (prefix == "lucky")
            {
                _luckyAtlas = LoadSpriteResource("PhoneInput.sprites.lucky-atlas.png");
                return;
            }
            string p = "PhoneInput.sprites." + prefix + "-";
            _petIdle = LoadSpriteResource(p + "idle.png");
            _petPlayBlink = LoadSpriteResource(p + "play-blink.png");
            _petPlayLook = LoadSpriteResource(p + "play-look.png");
            _petPlayPaw = LoadSpriteResource(p + "play-paw.png");
            _petWake = LoadSpriteResource(p + "wake.png");
            _petGrab1 = LoadSpriteResource(p + "grab.png");
            _petGrab2 = LoadSpriteResource(p + "grab-2.png") ?? _petGrab1;
            _petGrab3 = LoadSpriteResource(p + "grab-3.png") ?? _petGrab1;
            _petYawn1 = LoadSpriteResource(p + "yawn-1.png");
            _petYawn2 = LoadSpriteResource(p + "yawn-2.png") ?? _petYawn1;
            _petSleepDown = LoadSpriteResource(p + "sleep-down.png");
            _petSleep1 = LoadSpriteResource(p + "sleep-1.png");
            _petSleep2 = LoadSpriteResource(p + "sleep-2.png") ?? _petSleep1;
            _petPeek = LoadSpriteResource(p + "peek.png");
            _petPeekPerk = LoadSpriteResource(p + "peek-perk.png");
            _petPeekBottomPerk = LoadSpriteResource(p + "peek-bottom-perk.png");
            _petPeekBottom = LoadSpriteResource(p + "peek-bottom.png") ?? _petIdle;
        }

        private static Bitmap LoadSpriteResource(string resourceName)
        {
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (stream == null) return null;
                    using (Image img = Image.FromStream(stream))
                    {
                        return new Bitmap(img);
                    }
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        public void SetTheme(bool appleTheme)
        {
            if (_bubble != null)
            {
                _bubble.SetTheme(appleTheme);
            }
        }

        public void ShowBubble(string message, bool isError, int holdMs)
        {
            if (_bubble == null || !Visible || IsDisposed)
            {
                return;
            }
            _bubble.ShowMessage(this, message, isError, _scale, holdMs);
        }

        public void DismissBubble()
        {
            if (_bubble != null && !_bubble.IsDisposed)
            {
                _bubble.DismissImmediate();
            }
        }

        public void SetAppearance(FloatingBallMode mode)
        {
#if LITE
            mode = FloatingBallMode.PetCat;
#endif
            if (_mode == mode) return;
            Point center = new Point(Left + Width / 2, Top + Height / 2);
            _mode = mode;
            _peeking = false;
            _petPhaseStart = DateTime.UtcNow;
            if (IsPetMode) LoadPetSprites();
            ApplyLogicalSize();

            Rectangle area = Screen.FromPoint(center).WorkingArea;
            int margin = (int)Math.Round(CurrentLogicalMargin * EffectiveScale);
            int nx = Math.Max(area.Left - margin, Math.Min(center.X - Width / 2, area.Right - Width + margin));
            int ny = Math.Max(area.Top - margin, Math.Min(center.Y - Height / 2, area.Bottom - Height + margin));
            Location = new Point(nx, ny);
            if (_edge != DockStyle.None)
            {
                SnapToEdge(area);
            }
            UpdatePetTimerState();
            Render();
        }

        public void SetStatus(int status)
        {
            if (_status == status)
            {
                return;
            }
            _status = status;
            Render();
        }

        private void ScheduleNextPeek()
        {
            _peeking = false;
            _nextPeekAt = DateTime.UtcNow.AddMilliseconds(_rng.Next(3800, 7600));
        }

        private void UpdatePetTimerState()
        {
            if (_petTimer == null) return;
            bool shouldRun = Visible && IsPetMode;
            if (shouldRun && !_petTimer.Enabled)
            {
                _petPhaseStart = DateTime.UtcNow;
                _petTimer.Start();
            }
            else if (!shouldRun && _petTimer.Enabled)
            {
                _petTimer.Stop();
            }
        }

        private void OnPetTick(object sender, EventArgs e)
        {
            if (!Visible || IsDisposed || !IsPetMode)
            {
                _petTimer.Stop();
                return;
            }

            if (_edge != DockStyle.None && _tuckProgress >= 0.99f && !_hover && !_pressed)
            {
                DateTime now = DateTime.UtcNow;
                if (!_peeking && now >= _nextPeekAt)
                {
                    _peeking = true;
                    _peekStarted = now;
                }
                else if (_peeking)
                {
                    double elapsed = (now - _peekStarted).TotalMilliseconds;
                    if (elapsed >= PeekInMs + PeekHoldMs + PeekOutMs)
                    {
                        ScheduleNextPeek();
                    }
                }
            }
            else
            {
                _peeking = false;
            }

            Render();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WsExLayered | WsExToolWindow | WsExNoActivate;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_DPICHANGED)
            {
                Point origin = NativeMethods.SuggestedLocation(m.LParam);
                _scale = (m.WParam.ToInt32() & 0xffff) / 96f;
                base.WndProc(ref m);
                ApplyLogicalSize();
                Location = origin;
                Render();
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            _peeking = false;
            _petPhaseStart = DateTime.UtcNow;
            _hideTimer.Stop();
            if (_tuckProgress > 0f) AnimateTuck(false);
            Render();
            _hoverTimer.Stop();
            _hoverTimer.Start();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            EndPetHover();
            _hoverTimer.Stop();
            _tip.Hide(this);
            DismissBubble();
            if (!_pressed)
            {
                Render();
                ScheduleTuck();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _hoverTimer.Stop();
            _hideTimer.Stop();
            _tip.Hide(this);
            DismissBubble();
            if (e.Button == MouseButtons.Right)
            {
                EndPetHover();
                Render();
                ScheduleTuck();
                if (PopupMenu != null)
                {
                    PopupMenu.Show(this, new Point(e.X - 8, e.Y + 6));
                }
                return;
            }
            if (e.Button != MouseButtons.Left)
            {
                return;
            }
            _animTimer.Stop();
            _tuckProgress = 0f;
            _peeking = false;
            _pressed = true;
            _dragging = false;
            _dragDirection = 0;
            _dragStartedAt = DateTime.UtcNow;
            _dragStartCursor = Cursor.Position;
            _dragStartLocation = Location;
            Capture = true;
            Render();
        }

        private void EndPetHover()
        {
            // 右键弹出菜单也可能触发 MouseLeave，不能重复启动收爪。
            if (!_hover) return;
            _hover = false;
            _petPhaseStart = DateTime.UtcNow.AddMilliseconds(80 + 90);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_pressed) return;
            Point cursor = Cursor.Position;
            int dx = cursor.X - _dragStartCursor.X;
            int dy = cursor.Y - _dragStartCursor.Y;
            if (!_dragging && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4))
            {
                _dragging = true;
                _dragStartedAt = DateTime.UtcNow;
                _dragDirection = dx >= 0 ? 1 : -1;
            }
            if (_dragging && Math.Abs(dx) > 3)
            {
                _dragDirection = dx > 0 ? 1 : -1;
            }
            if (!_dragging)
            {
                return;
            }
            _edge = DockStyle.None;
            Point target = new Point(_dragStartLocation.X + dx, _dragStartLocation.Y + dy);
            Rectangle area = Screen.FromPoint(cursor).WorkingArea;
            int margin = (int)Math.Round(CurrentLogicalMargin * EffectiveScale);
            int minX = area.Left - margin;
            int minY = area.Top - margin;
            int maxX = area.Right - Width + margin;
            int maxY = area.Bottom - Height + margin;
            target.X = Math.Max(minX, Math.Min(target.X, maxX));
            target.Y = Math.Max(minY, Math.Min(target.Y, maxY));
            if (Location != target)
            {
                Location = target;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left)
            {
                return;
            }
            bool wasClick = _pressed && !_dragging;
            if (_dragging) SnapToEdge(Screen.FromPoint(Cursor.Position).WorkingArea);
            if (_dragging) _petPhaseStart = DateTime.UtcNow;
            _pressed = false;
            _dragging = false;
            _dragDirection = 0;
            if (Capture)
            {
                Capture = false;
            }
            Render();
            if (!_hover) ScheduleTuck();
            if (wasClick && _openAction != null)
            {
                _openAction();
            }
        }

        private void ScheduleTuck()
        {
            if (_edge != DockStyle.None && _tuckProgress < 0.99f) _hideTimer.Start();
        }

        private void AnimateTuck(bool tucked)
        {
            float target = tucked ? 1f : 0f;
            if (Math.Abs(_tuckProgress - target) < 0.001f)
            {
                _animTimer.Stop();
                _tuckProgress = target;
                return;
            }
            _animFrom = _tuckProgress;
            _animTo = target;
            _animStarted = DateTime.UtcNow;
            _animDuration = tucked ? TuckDuration : RevealDuration;
            _animTimer.Stop();
            _animTimer.Start();
        }

        private static float EaseOut(float t)
        {
            float u = 1f - t;
            return 1f - u * u * u;
        }

        private static float EaseInOut(float t)
        {
            return t < 0.5f ? 4f * t * t * t : 1f - (float)Math.Pow(-2f * t + 2f, 3f) / 2f;
        }

        private void SnapToEdge(Rectangle area)
        {
            int margin = (int)Math.Round(CurrentLogicalMargin * EffectiveScale);
            int left = Left + margin - area.Left;
            int top = Top + margin - area.Top;
            int right = area.Right - Right + margin;
            int bottom = area.Bottom - Bottom + margin;
            int nearest = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
            _edge = DockStyle.None;
            if (nearest > 14f * EffectiveScale) return;
            if (nearest == left) { _edge = DockStyle.Left; Left = area.Left - margin; }
            else if (nearest == right) { _edge = DockStyle.Right; Left = area.Right - Width + margin; }
            else if (nearest == top) { _edge = DockStyle.Top; Top = area.Top - margin; }
            else { _edge = DockStyle.Bottom; Top = area.Bottom - Height + margin; }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (_hideTimer == null) return;
            _hideTimer.Stop();
            _hoverTimer.Stop();
            _animTimer.Stop();
            _hover = false;
            _peeking = false;
            _tuckProgress = 0f;
            if (!Visible)
            {
                DismissBubble();
            }
            UpdatePetTimerState();
            if (Visible)
            {
                Render();
                ScheduleTuck();
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && _pressed)
            {
                _pressed = false;
                _dragging = false;
                _petPhaseStart = DateTime.UtcNow;
                Render();
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Layered window content is pushed through UpdateLayeredWindow.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // Layered window content is pushed through UpdateLayeredWindow.
        }

        public void Render()
        {
            if (!IsHandleCreated || IsDisposed)
            {
                return;
            }

            int width = (int)Math.Round(CurrentLogicalWidth * EffectiveScale);
            int height = (int)Math.Round(CurrentLogicalHeight * EffectiveScale);
            if (width <= 0 || height <= 0)
            {
                return;
            }

            if (IsPetMode)
            {
                RenderPetCat(width, height);
                return;
            }

            // Downsample premultiplied alpha so translucent edges keep their color.
            const int samples = 4;
            const PixelFormat format = PixelFormat.Format32bppPArgb;
            using (Bitmap surface = new Bitmap(width * samples, height * samples, format))
            using (Bitmap bmp = new Bitmap(width, height, format))
            {
                using (Graphics g = Graphics.FromImage(surface))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    float factor = surface.Width / CurrentLogicalWidth;
                    g.ScaleTransform(factor, factor);
                    // Clip within this monitor instead of sliding an HWND onto its neighbour.
                    if (_tuckProgress > 0.001f && _edge != DockStyle.None)
                    {
                        RectangleF bounds = VisualBounds();
                        bool horizontal = _edge == DockStyle.Left || _edge == DockStyle.Right;
                        float extent = horizontal ? bounds.Width : bounds.Height;
                        float shift = Math.Max(0f, extent - Peek) * _tuckProgress;
                        float direction = _edge == DockStyle.Left || _edge == DockStyle.Top ? -1f : 1f;
                        g.SetClip(bounds);
                        g.TranslateTransform(horizontal ? direction * shift : 0, horizontal ? 0 : direction * shift);
                    }
                    DrawBall(g);
                }
                using (Graphics output = Graphics.FromImage(bmp))
                {
                    output.PixelOffsetMode = PixelOffsetMode.Half;
                    output.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    output.CompositingMode = CompositingMode.SourceCopy;
                    output.DrawImage(surface, new Rectangle(0, 0, width, height),
                        0, 0, surface.Width, surface.Height, GraphicsUnit.Pixel);
                }
                LayeredWindow.Present(this, bmp);
            }
        }

        private void RenderPetCat(int width, int height)
        {
            const PixelFormat format = PixelFormat.Format32bppPArgb;
            using (Bitmap bmp = new Bitmap(width, height, format))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.ScaleTransform(EffectiveScale, EffectiveScale);

                    RectangleF clipBounds = new RectangleF(PetLogicalMargin, PetLogicalMargin,
                        PetLogicalWidth - PetLogicalMargin * 2f, PetLogicalHeight - PetLogicalMargin * 2f);

                    // Docked and fully tucked inside screen edge -> occasionally peek head out!
                    if (_edge != DockStyle.None && _tuckProgress >= 0.99f && !_hover && !_pressed)
                    {
                        g.SetClip(clipBounds);
                        DrawPeekingCat(g, clipBounds);
                    }
                    else
                    {
                        if (_tuckProgress > 0.001f && _edge != DockStyle.None)
                        {
                            bool horizontal = _edge == DockStyle.Left || _edge == DockStyle.Right;
                            float extent = horizontal ? clipBounds.Width : clipBounds.Height;
                            float shift = (extent - (horizontal ? SideReveal : VerticalReveal)) * _tuckProgress;
                            float direction = _edge == DockStyle.Left || _edge == DockStyle.Top ? -1f : 1f;
                            g.SetClip(clipBounds);
                            g.TranslateTransform(horizontal ? direction * shift : 0f, horizontal ? 0f : direction * shift);
                        }
                        DrawFullBodyCat(g);
                    }
                }
                LayeredWindow.Present(this, bmp);
            }
        }

        private Bitmap PetFrame(double ms)
        {
            // 拖动时固定半抬爪，避免手势期间继续挥爪或进入睡眠。
            if (_dragging) return _petWake;
            if (_hover)
            {
                if (ms < 100) return _petWake;
                int step = (int)(((ms - 100) / 115) % 4);
                if (step == 0) return _petGrab1;
                return step == 2 ? _petGrab3 : _petGrab2;
            }

            // 负时间仅用于收爪，先过渡 80 ms，再半抬爪 90 ms，归零后才开始计时。
            if (ms < -90) return _petGrab2;
            if (ms < 0 || _pressed) return _petWake;

            // 两次张望之间穿插短眨眼，伸爪前后都用相同视线的帧衔接。
            if (ms < 10000)
            {
                if ((ms >= 1100 && ms < 1260) || (ms >= 4730 && ms < 4870) ||
                    (ms >= 8950 && ms < 9170)) return _petPlayBlink;
                if ((ms >= 2760 && ms < 3150) || (ms >= 6740 && ms < 7030) ||
                    (ms >= 7270 && ms < 7530)) return _petPlayPaw;
                if ((ms >= 2100 && ms < 3590) || (ms >= 6290 && ms < 8050)) return _petPlayLook;
                return _petIdle;
            }
            if (ms < 12500) return ms < 10550 || ms >= 11950 ? _petYawn1 : _petYawn2;
            if (ms < SleepStartMs) return _petSleepDown;
            return (ms - SleepStartMs) % 2600 < 1300 ? _petSleep1 : _petSleep2;
        }

        private void DrawFullBodyCat(Graphics g)
        {
            double ms = (DateTime.UtcNow - _petPhaseStart).TotalMilliseconds;
            if (_mode == FloatingBallMode.Lucky)
            {
                DrawLuckyCat(g, ms);
                return;
            }
            Bitmap sprite = PetFrame(ms) ?? _petIdle;
            if (sprite == null)
            {
                DrawCat(g);
                return;
            }

            float cx = PetLogicalWidth / 2f;
            float baseY = PetLogicalHeight - 10f;

            // Multi-layer soft warm contact shadow under the cat's belly
            for (int i = 4; i >= 1; i--)
            {
                float r = i / 4f;
                float sw = 54f + 22f * r;
                float sh = 6.5f + 7.5f * r;
                int alpha = i == 1 ? 30 : (int)Math.Round(16 * (1f - r) + 4);
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(alpha, 56, 38, 24)))
                {
                    g.FillEllipse(sb, cx - sw / 2f, baseY - sh / 2f - 1.5f, sw, sh);
                }
            }

            // 所有姿势共用落点和朝向，鼠标越过中线时也不会整只翻转。
            g.DrawImage(sprite, new RectangleF(cx - 46f, baseY - 69f, 92f, 69f));
            if (sprite == _petSleep1 || sprite == _petSleep2)
            {
                DrawSleepLetters(g, ms - SleepStartMs);
            }
        }

        private void DrawLuckyCell(Graphics g, int row, int col, RectangleF destination)
        {
            if (_luckyAtlas == null)
            {
                return;
            }
            row = Math.Max(0, Math.Min(10, row));
            col = Math.Max(0, Math.Min(7, col));
            Rectangle source = new Rectangle(col * 192, row * 208, 192, 208);
            g.DrawImage(_luckyAtlas, destination, source, GraphicsUnit.Pixel);
        }

        private void DrawLuckyCat(Graphics g, double ms)
        {
            int row = 0;
            int col = 0;
            bool sleeping = false;

            if (_dragging)
            {
                int elapsed = Math.Max(0, (int)(DateTime.UtcNow - _dragStartedAt).TotalMilliseconds);
                if (_dragDirection > 0)
                {
                    row = 1; // running-right
                    col = (elapsed / 105) % 8;
                }
                else if (_dragDirection < 0)
                {
                    row = 2; // running-left
                    col = (elapsed / 105) % 8;
                }
                else
                {
                    row = 4; // jumping anticipation frame
                    col = 1;
                }
            }
            else if (_hover)
            {
                if (ms < 100)
                {
                    row = 0;
                    col = 0;
                }
                else
                {
                    row = 3; // waving
                    col = (int)(((ms - 100) / 115) % 4);
                }
            }
            else if (ms < 0 || _pressed)
            {
                row = 4;
                col = 1;
            }
            else if (ms < 10000)
            {
                if ((ms >= 1100 && ms < 1260) || (ms >= 4730 && ms < 4870) || (ms >= 8950 && ms < 9170))
                {
                    row = 0;
                    col = 4;
                }
                else if ((ms >= 2760 && ms < 3150) || (ms >= 6740 && ms < 7030) || (ms >= 7270 && ms < 7530))
                {
                    row = 3;
                    col = (int)(ms / 115) % 4;
                }
                else if ((ms >= 2100 && ms < 3590) || (ms >= 6290 && ms < 8050))
                {
                    int frame = (int)(ms / 180) % 16;
                    if (frame < 8)
                    {
                        row = 9;
                        col = frame;
                    }
                    else
                    {
                        row = 10;
                        col = frame - 8;
                    }
                }
                else
                {
                    row = 0;
                    col = (int)(ms / 450) % 6;
                }
            }
            else if (ms < 12500)
            {
                row = 6; // waiting / drowsy
                col = (int)((ms - 10000) / 230) % 6;
            }
            else if (ms < SleepStartMs)
            {
                row = 8; // review settling
                col = Math.Min(2, (int)((ms - 12500) / 270));
            }
            else
            {
                row = 8; // eyes-closed review frames for sleep
                col = ((int)((ms - SleepStartMs) / 1300) % 2 == 0) ? 3 : 4;
                sleeping = true;
            }

            float cx = PetLogicalWidth / 2f;
            float baseY = PetLogicalHeight - 10f;
            for (int i = 4; i >= 1; i--)
            {
                float r = i / 4f;
                float sw = 48f + 20f * r;
                float sh = 6.5f + 7.5f * r;
                int alpha = i == 1 ? 30 : (int)Math.Round(16 * (1f - r) + 4);
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(alpha, 56, 38, 24)))
                {
                    g.FillEllipse(sb, cx - sw / 2f, baseY - sh / 2f - 1.5f, sw, sh);
                }
            }

            float height = 69f;
            float width = height * 192f / 208f;
            DrawLuckyCell(g, row, col, new RectangleF(cx - width / 2f, baseY - height, width, height));
            if (sleeping)
            {
                DrawSleepLetters(g, ms - SleepStartMs);
            }
        }

        private static void DrawSleepLetters(Graphics g, double sleepMs)
        {
            // 大小两枚 z 错开半个周期，只有字母上升，浅色描边兼顾深色桌面。
            for (int i = 0; i < 2; i++)
            {
                double age = sleepMs - i * 1050;
                if (age < 0) continue;
                float t = (float)(age % 2100 / 2100);
                int alpha = (int)(190 * Math.Sin(t * Math.PI));
                float x = 38f + 12f * t + 2f * (float)Math.Sin(t * Math.PI * 2);
                float y = 28f - 23f * t;
                float size = i == 0 ? 4f : 6f;
                PointF[] z = { new PointF(x, y), new PointF(x + size, y),
                    new PointF(x, y + size), new PointF(x + size, y + size) };
                using (Pen rim = new Pen(Color.FromArgb(alpha, 255, 246, 224), 2.8f))
                using (Pen ink = new Pen(Color.FromArgb(alpha, 97, 65, 48), 1.35f))
                {
                    rim.LineJoin = ink.LineJoin = LineJoin.Round;
                    g.DrawLines(rim, z);
                    g.DrawLines(ink, z);
                }
            }
        }

        private static float EaseInBack(float t)
        {
            return t * t * (2.70158f * t - 1.70158f);
        }

        private static float EaseOutBack(float t)
        {
            return 1f - EaseInBack(1f - t);
        }

        private void DrawPeekingCat(Graphics g, RectangleF bounds)
        {
            bool side = _edge == DockStyle.Left || _edge == DockStyle.Right;
            if (_mode == FloatingBallMode.Lucky)
            {
                DrawLuckyPeeking(g, bounds);
                return;
            }
            Bitmap sprite = side ? _petPeek : _petPeekBottom;
            if (sprite == null) return;

            float amount = 0f;
            float tilt = 0f;
            if (_peeking)
            {
                double elapsed = (DateTime.UtcNow - _peekStarted).TotalMilliseconds;
                if (elapsed < PeekInMs)
                {
                    amount = EaseOutBack((float)(elapsed / PeekInMs));
                }
                else if (elapsed < PeekInMs + PeekHoldMs)
                {
                    amount = 1f;
                    // 每拍先竖耳再歪头，换向前回正，爪子不随竖耳动作上下跳动。
                    float t = (float)((elapsed - PeekInMs) / PeekHoldMs);
                    float beat = t < 0.45f ? t / 0.45f : (t - 0.45f) / 0.55f;
                    float arc = (float)Math.Sin(Math.PI * beat);
                    tilt = (t < 0.45f ? -8f : 6f) * arc * arc;
                    if (beat < 0.18f) sprite = (side ? _petPeekPerk : _petPeekBottomPerk) ?? sprite;
                }
                else if (elapsed < PeekInMs + PeekHoldMs + PeekOutMs)
                {
                    amount = 1f - EaseInBack((float)((elapsed - PeekInMs - PeekHoldMs) / PeekOutMs));
                }
            }

            // 侧面原图的前 56 列透明，需多露出一些才能看全耳朵。上下探头共用正面图。
            float size = side ? 70f : 74f;
            float minReveal = side ? SideReveal : VerticalReveal;
            // 留出回弹和歪头的余量，防止侧面图的爪子脱离屏幕边缘。
            float reveal = minReveal + ((side ? 62f : 64f) - minReveal) * amount;
            float half = size / 2f;
            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(bounds.Left + bounds.Width / 2f, bounds.Top + bounds.Height / 2f);
                // 仅按停靠方向镜像，探头全程保持固定尺寸。
                if (_edge == DockStyle.Left) g.ScaleTransform(-1f, 1f);
                if (_edge == DockStyle.Top) g.ScaleTransform(1f, -1f);
                if (side) g.TranslateTransform(bounds.Width / 2f - reveal + half, 0f);
                else g.TranslateTransform(0f, bounds.Height / 2f - reveal + half);
                g.RotateTransform(tilt);
                // 竖耳帧左右各有 32 像素透明留白，取中间的正方形与原图逐像素对齐。
                RectangleF source = new RectangleF((sprite.Width - sprite.Height) / 2f, 0, sprite.Height, sprite.Height);
                g.DrawImage(sprite, new RectangleF(-half, -half, size, size), source, GraphicsUnit.Pixel);
            }
            finally
            {
                g.Restore(state);
            }
        }

        private void DrawLuckyPeeking(Graphics g, RectangleF bounds)
        {
            bool side = _edge == DockStyle.Left || _edge == DockStyle.Right;
            float amount = 0f;
            float tilt = 0f;
            bool perk = false;
            if (_peeking)
            {
                double elapsed = (DateTime.UtcNow - _peekStarted).TotalMilliseconds;
                if (elapsed < PeekInMs)
                {
                    amount = EaseOutBack((float)(elapsed / PeekInMs));
                }
                else if (elapsed < PeekInMs + PeekHoldMs)
                {
                    amount = 1f;
                    float t = (float)((elapsed - PeekInMs) / PeekHoldMs);
                    float beat = t < 0.45f ? t / 0.45f : (t - 0.45f) / 0.55f;
                    float arc = (float)Math.Sin(Math.PI * beat);
                    tilt = (t < 0.45f ? -8f : 6f) * arc * arc;
                    perk = beat < 0.18f;
                }
                else if (elapsed < PeekInMs + PeekHoldMs + PeekOutMs)
                {
                    amount = 1f - EaseInBack((float)((elapsed - PeekInMs - PeekHoldMs) / PeekOutMs));
                }
            }

            int row;
            int col;
            if (side)
            {
                row = _edge == DockStyle.Left ? 1 : 2;
                col = perk ? 1 : 0;
            }
            else
            {
                row = 0;
                col = perk ? 1 : 0;
            }

            float height = 69f;
            float width = side ? 64f : 68f;
            float minReveal = side ? SideReveal : VerticalReveal;
            float reveal = minReveal + ((side ? 62f : 64f) - minReveal) * amount;
            GraphicsState state = g.Save();
            try
            {
                if (side)
                {
                    bool left = _edge == DockStyle.Left;
                    float ax = left ? bounds.Left + reveal - width / 2f : bounds.Right - reveal + width / 2f;
                    float ay = bounds.Top + bounds.Height / 2f;
                    g.TranslateTransform(ax, ay);
                    if (!left)
                    {
                        g.ScaleTransform(-1f, 1f);
                    }
                    g.RotateTransform(tilt);
                }
                else
                {
                    bool top = _edge == DockStyle.Top;
                    float ax = bounds.Left + bounds.Width / 2f;
                    float ay = top ? bounds.Top + reveal - height / 2f : bounds.Bottom - reveal + height / 2f;
                    g.TranslateTransform(ax, ay);
                    if (top)
                    {
                        g.ScaleTransform(1f, -1f);
                    }
                    g.RotateTransform(tilt);
                }
                DrawLuckyCell(g, row, col, new RectangleF(-width / 2f, -height / 2f, width, height));
            }
            finally
            {
                g.Restore(state);
            }
        }

        private RectangleF VisualBounds()
        {
            // Tight extents of the scaled cat head plus one pixel for its outline.
            // Keeping margins small preserves a full 12px hover strip when docked.
            return _mode == FloatingBallMode.CatHead
                ? new RectangleF(12f, 13f, 38f, 34f)
                : new RectangleF(LogicalMargin, LogicalMargin, LogicalBall, LogicalBall);
        }

        private void DrawBall(Graphics g)
        {
            if (_mode == FloatingBallMode.CatHead)
            {
                DrawCat(g);
                return;
            }
            float center = LogicalSize / 2f;
            float radius = LogicalBall / 2f;

            if (_pressed && !_dragging) radius -= 1f;
            // Geometric multi-layer shadow (contact + diffuse penumbra)
            const int shadowLayers = 7;
            for (int i = shadowLayers; i >= 1; i--)
            {
                float t = (float)i / shadowLayers;
                float extra = 0.6f + 6.8f * (float)Math.Pow(t, 1.8);
                float dy = 0.6f + 2.8f * (float)Math.Pow(t, 1.5);
                int alpha = Math.Max(2, (int)Math.Round(i == 1 ? 22 : 12 * Math.Pow(1f - t, 1.35) + 2));
                Ui.FillCircle(g, Color.FromArgb(alpha, 20, 54, 112), center, center + dy, radius + extra);
            }

            RectangleF ball = new RectangleF(center - radius, center - radius, radius * 2f, radius * 2f);
            using (LinearGradientBrush glass = new LinearGradientBrush(ball,
                Color.FromArgb(118, 249, 253, 255), Color.FromArgb(44, 172, 212, 255), 65f))
            using (Pen rim = new Pen(Color.FromArgb(182, Color.White), 1.25f))
            {
                g.FillEllipse(glass, ball);
                g.DrawEllipse(rim, ball);
            }
            ball.Inflate(_hover ? -2f : -3f, _hover ? -2f : -3f);
            using (LinearGradientBrush fill = new LinearGradientBrush(ball,
                Color.FromArgb(_hover ? 185 : 112, Theme.BlueTop), Color.FromArgb(_hover ? 216 : 168, Theme.BlueBottom), 65f))
            {
                g.FillEllipse(fill, ball);
            }
            AppIcon.DrawGlyph(g, center, 1.15f);
            Color status = _status == 1 ? Theme.Accent : _status == 2 ? Theme.Danger : Theme.TextTertiary;
            float dot = center + radius * .68f;
            Ui.FillCircle(g, Theme.OrbRing, dot, dot, 6f);
            Ui.FillCircle(g, status, dot, dot, 4.2f);
        }

        private void DrawCat(Graphics g)
        {
            float scale = _pressed && !_dragging ? 1.24f : 1.30f;
            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(LogicalSize / 2f, LogicalSize / 2f);
                g.ScaleTransform(scale, scale);
                g.TranslateTransform(-LogicalSize / 2f, -LogicalSize / 2f);
                using (GraphicsPath face = new GraphicsPath())
                using (GraphicsPath patch = new GraphicsPath())
                using (LinearGradientBrush fur = new LinearGradientBrush(
                    new RectangleF(14f, 12f, 34f, 42f), Color.FromArgb(255, 252, 243),
                    Color.FromArgb(255, 224, 190), 90f))
                using (SolidBrush ginger = new SolidBrush(Color.FromArgb(245, 170, 89)))
                using (Pen ink = new Pen(Color.FromArgb(49, 46, 59), 1.2f))
                using (Pen outline = new Pen(Color.FromArgb(76, 110, 78, 52), 1.1f))
                {
                    face.AddBezier(18, 30, 17, 16, 18, 15, 26, 22);
                    face.AddBezier(26, 22, 29, 21, 33, 21, 36, 22);
                    face.AddBezier(36, 22, 44, 15, 45, 16, 44, 30);
                    face.AddBezier(44, 30, 50, 47, 12, 47, 18, 30);
                    g.FillPath(fur, face);
                    g.DrawPath(outline, face);
                    patch.AddBezier(18, 30, 17, 16, 18, 15, 26, 22);
                    patch.AddBezier(26, 22, 27, 21.6f, 29, 21.4f, 30, 21.3f);
                    patch.AddBezier(30, 21.3f, 28, 29, 22, 27, 18, 30);
                    g.FillPath(ginger, patch);
                    ink.StartCap = ink.EndCap = LineCap.Round;
                    for (float x = 25.5f; x <= 36.5f; x += 11f)
                    {
                        if (_hover) g.DrawArc(ink, x - 1.7f, 30f, 3.4f, 3.2f, 195, 150);
                        else Ui.FillRounded(g, ink.Color, new RectangleF(x - 1.1f, 29.3f, 2.2f, 3.5f), 1.1f);
                        Ui.FillCircle(g, Color.FromArgb(255, 183, 160), x < 31 ? 22f : 40f, 34f, 1.65f);
                    }
                    g.DrawBezier(ink, 28, 35, 29, 36.5f, 30.5f, 35.5f, 31, 34);
                    g.DrawBezier(ink, 31, 34, 31.5f, 35.5f, 33, 36.5f, 34, 35);
                    using (SolidBrush nose = new SolidBrush(Color.FromArgb(235, 143, 136)))
                    {
                        g.FillEllipse(nose, 30.1f, 33.1f, 1.8f, 1.3f);
                    }
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (PopupMenu != null) PopupMenu.Dispose();
                if (_hideTimer != null) _hideTimer.Dispose();
                if (_animTimer != null) _animTimer.Dispose();
                if (_petTimer != null) _petTimer.Dispose();
                if (_hoverTimer != null) _hoverTimer.Dispose();
                if (_tip != null) _tip.Dispose();
                if (_bubble != null) _bubble.Dispose();
                DisposePetSprites();
            }
            base.Dispose(disposing);
        }
    }
}
