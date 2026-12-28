using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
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
        private readonly Timer _hideTimer;
        private readonly Timer _pairingTimer;
        private PairingPreview _pairingPreview;
        private bool _pairingPending;
        private DateTime _pairingLeftAt;
        private DateTime _pairingReadyAt;
        private readonly Timer _animTimer;
        private readonly Timer _petTimer;
        private readonly Timer _scaleTimer;
        private readonly Timer _snapTimer;
        private readonly Timer _foregroundRestoreTimer;
        private readonly Random _rng = new Random();
        private IntPtr _previousForeground = IntPtr.Zero;
        private float _visualScale = 1f;
        private float _visualScaleVelocity;
        private float _visualScaleTarget = 1f;
        private DateTime _scaleTickAt;
        private bool _snapActive;
        private PointF _snapPosition;
        private PointF _snapVelocity;
        private Point _snapTarget;
        private DateTime _snapTickAt;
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
        private bool _rightPressed;
        private bool _rightDragging;
        private bool _rightCloseOnly;
        private bool _leftCloseOnly;
        private bool _suppressRightOpen;
        private DateTime _suppressRightOpenAt = DateTime.MinValue;
        private bool _preservePreviousOnOpening;
        private readonly List<IntPtr> _restoreMenuHandles = new List<IntPtr>();
        private DateTime _menuClosedAt = DateTime.MinValue;
        private Point _rightDownCursor;
        private bool _menuOpen;
        private ContextMenuStrip _popupMenu;
        private int _dragDirection;
        private DateTime _dragStartedAt = DateTime.UtcNow;
        private Point _dragStartCursor;
        private Point _dragStartLocation;
        private int _status;

        // Opaque content bounds of the last drawn pet frame, used to anchor the
        // popup menu to what the user actually sees rather than the window box.
        private Bitmap _lastPetSprite;
        private Rectangle _lastLuckyCell;
        private readonly Dictionary<Bitmap, RectangleF> _opaqueFractions = new Dictionary<Bitmap, RectangleF>();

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
        private Bitmap _petReach;
        private EdgeReach _reach;
        private Bitmap _petPeek;
        private Bitmap _petPeekBottom;
        private Bitmap _petPeekPerk;
        private Bitmap _petPeekBottomPerk;
        // 悬停时记录抬爪起点，离开时记录收爪完成、开始自玩的时刻。
        private DateTime _petPhaseStart = DateTime.UtcNow;
        private const int SleepStartMs = 13300;
        private const float SideReveal = 42f;
        private const float VerticalReveal = 34f;
        // Peek sprites are close-up art. Draw them at the same pixel scale as the
        // normal pet head, and scale the reveal distance by the same factor so
        // only half the head shows at rest.
        private const float PeekSideSize = 60f;
        private const float PeekBottomSize = 50f;
        private const float PeekSideRevealMin = 36f;
        private const float PeekSideRevealMax = 53f;
        private const float PeekBottomRevealMin = 23f;
        private const float PeekBottomRevealMax = 43f;
        private DateTime _nextPeekAt = DateTime.UtcNow.AddSeconds(4);
        private DateTime _peekStarted;
        private bool _peeking;
        private const double PeekInMs = 420.0;
        private const double PeekHoldMs = 2300.0;
        private const double PeekOutMs = 360.0;

        public ContextMenuStrip PopupMenu
        {
            get { return _popupMenu; }
            set
            {
                if (ReferenceEquals(_popupMenu, value))
                {
                    return;
                }
                ContextMenuStrip old = _popupMenu;
                bool wasOpen = old != null && !old.IsDisposed && old.Visible;
                if (wasOpen)
                {
                    try { GlassContextMenuStrip.CloseMenuTree(old); } catch (Exception) { }
                }
                if (old != null)
                {
                    old.Opening -= OnPopupMenuOpening;
                    old.Closed -= OnPopupMenuClosed;
                }
                _menuOpen = false;
                CancelForegroundRestore();
                _popupMenu = value;
                if (_popupMenu != null)
                {
                    _popupMenu.Opening += OnPopupMenuOpening;
                    _popupMenu.Closed += OnPopupMenuClosed;
                }
                if (wasOpen)
                {
                    RestoreStateAfterMenu();
                }
            }
        }

        private bool IsMenuOpen
        {
            get
            {
                if (_menuOpen)
                {
                    return true;
                }
                ContextMenuStrip menu = _popupMenu;
                return menu != null && !menu.IsDisposed && menu.Visible;
            }
        }

        private void OnPopupMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _menuOpen = true;
            if (_foregroundRestoreTimer != null)
            {
                _foregroundRestoreTimer.Stop();
            }
            if (!_preservePreviousOnOpening)
            {
                _previousForeground = IntPtr.Zero;
            }
            _restoreMenuHandles.Clear();
            CompleteSnap();
            _pairingTimer.Stop();
            _pairingPending = false;
            _hideTimer.Stop();
            _tip.Hide(this);
            DismissBubble();
            _peeking = false;
            if (_tuckProgress > 0.001f)
            {
                AnimateTuck(false);
            }
            Render();
        }

        private void OnPopupMenuClosed(object sender, ToolStripDropDownClosedEventArgs e)
        {
            if (!_menuOpen)
            {
                return;
            }
            _menuOpen = false;
            _menuClosedAt = DateTime.UtcNow;
            if ((Control.MouseButtons & MouseButtons.Right) == MouseButtons.Right)
            {
                // A right-button press on the pet can make the native menu filter
                // close the menu before our MouseDown/MouseUp pair arrives. Remember
                // that so this same click is treated as toggle-close, not reopen.
                _suppressRightOpen = true;
                _suppressRightOpenAt = DateTime.UtcNow;
            }
            _restoreMenuHandles.Clear();
            ToolStripDropDown source = sender as ToolStripDropDown;
            if (source != null)
            {
                CollectMenuHandles(source, _restoreMenuHandles, 0);
            }
            if (_popupMenu != null && !_popupMenu.IsDisposed && _popupMenu.IsHandleCreated &&
                !_restoreMenuHandles.Contains(_popupMenu.Handle))
            {
                _restoreMenuHandles.Add(_popupMenu.Handle);
            }
            RestoreStateAfterMenu();
            ScheduleForegroundRestore();
        }

        private static void CollectMenuHandles(ToolStripDropDown menu, List<IntPtr> handles, int depth)
        {
            if (menu == null || menu.IsDisposed || depth > 3)
            {
                return;
            }
            if (menu.IsHandleCreated && !handles.Contains(menu.Handle))
            {
                handles.Add(menu.Handle);
            }
            for (int i = 0; i < menu.Items.Count; i++)
            {
                ToolStripDropDownItem dropDownItem = menu.Items[i] as ToolStripDropDownItem;
                if (dropDownItem != null && dropDownItem.HasDropDownItems && dropDownItem.DropDown != null)
                {
                    CollectMenuHandles(dropDownItem.DropDown, handles, depth + 1);
                }
            }
        }

        private IntPtr FindOwnMainWindow()
        {
            uint pid = NativeMethods.GetCurrentProcessId();
            IntPtr found = IntPtr.Zero;
            try
            {
                NativeMethods.EnumWindows(delegate(IntPtr h, IntPtr l)
                {
                    if (h == Handle || !NativeMethods.IsWindowVisible(h))
                    {
                        return true;
                    }
                    uint windowPid;
                    NativeMethods.GetWindowThreadProcessId(h, out windowPid);
                    if (windowPid != pid)
                    {
                        return true;
                    }
                    int ex = NativeMethods.GetWindowLong(h, NativeMethods.GWL_EXSTYLE);
                    if ((ex & NativeMethods.WS_EX_TOOLWINDOW) != 0)
                    {
                        return true;
                    }
                    if (_bubble != null && _bubble.OwnsWindow(h))
                    {
                        return true;
                    }
                    found = h;
                    return false;
                }, IntPtr.Zero);
            }
            catch (Exception) { }
            return found;
        }

        private IntPtr CapturePreviousForeground()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }
            // Pressing our no-activate pet while our own main window is foreground
            // can hand GetForegroundWindow to the pet before MouseUp. Fall back to
            // the app's main window (if visible) instead of losing the real owner.
            if (fg == Handle || (_bubble != null && _bubble.OwnsWindow(fg)))
            {
                return FindOwnMainWindow();
            }
            if (_popupMenu != null && !_popupMenu.IsDisposed && _popupMenu.IsHandleCreated && fg == _popupMenu.Handle)
            {
                return FindOwnMainWindow();
            }
            Control control = Control.FromHandle(fg);
            if (control is GlassContextMenuStrip)
            {
                return FindOwnMainWindow();
            }
            return fg;
        }

        private bool ShouldRestoreForeground(IntPtr current)
        {
            if (current == IntPtr.Zero || current == Handle)
            {
                return true;
            }
            if (_bubble != null && _bubble.OwnsWindow(current))
            {
                return true;
            }
            if (_popupMenu != null && !_popupMenu.IsDisposed && _popupMenu.IsHandleCreated && current == _popupMenu.Handle)
            {
                return true;
            }
            return _restoreMenuHandles.Contains(current);
        }

        private void CancelForegroundRestore()
        {
            if (_foregroundRestoreTimer != null)
            {
                _foregroundRestoreTimer.Stop();
            }
            _previousForeground = IntPtr.Zero;
            if (_restoreMenuHandles != null)
            {
                _restoreMenuHandles.Clear();
            }
        }

        private void ScheduleForegroundRestore()
        {
            if (_previousForeground == IntPtr.Zero || IsDisposed)
            {
                return;
            }
            _foregroundRestoreTimer.Stop();
            _foregroundRestoreTimer.Start();
        }

        private void RestorePreviousForegroundIfNeeded()
        {
            IntPtr previous = _previousForeground;
            _previousForeground = IntPtr.Zero;
            IntPtr current = NativeMethods.GetForegroundWindow();
            bool shouldRestore = previous != IntPtr.Zero && !IsDisposed &&
                NativeMethods.IsWindow(previous) && ShouldRestoreForeground(current);
            _restoreMenuHandles.Clear();
            if (!shouldRestore)
            {
                return;
            }
            NativeMethods.ForceForegroundWindow(previous);
        }

        private void RestoreStateAfterMenu()
        {
            if (IsDisposed || !Visible)
            {
                return;
            }
            bool overPet = !IsDisposed && !IsMenuOpen && Bounds.Contains(Cursor.Position);
            if (overPet)
            {
                if (!_hover)
                {
                    _hover = true;
                    _petPhaseStart = DateTime.UtcNow;
                }
                _hideTimer.Stop();
                if (_tuckProgress > 0.001f)
                {
                    AnimateTuck(false);
                }
                Render();
                // A fresh MouseEnter re-arms the pairing preview.
            }
            else
            {
                EndPetHover();
                Render();
                ScheduleTuck();
            }
        }

        private void ClosePopupMenu()
        {
            ContextMenuStrip menu = _popupMenu;
            if (menu == null || menu.IsDisposed)
            {
                _menuOpen = false;
                CancelForegroundRestore();
                RestoreStateAfterMenu();
                return;
            }
            if (menu.Visible)
            {
                GlassContextMenuStrip.CloseMenuTree(menu);
            }
            if (_menuOpen)
            {
                _menuOpen = false;
                CancelForegroundRestore();
                RestoreStateAfterMenu();
            }
        }

        private void AbortMenuOpen()
        {
            ContextMenuStrip menu = _popupMenu;
            _menuOpen = false;
            _preservePreviousOnOpening = false;
            CancelForegroundRestore();
            if (menu != null && !menu.IsDisposed && menu.Visible)
            {
                try { GlassContextMenuStrip.CloseMenuTree(menu); } catch (Exception) { }
            }
            RestoreStateAfterMenu();
        }

        private void ShowPopupMenu()
        {
            ContextMenuStrip menu = _popupMenu;
            if (menu == null || menu.IsDisposed || IsDisposed || !Visible || IsMenuOpen)
            {
                return;
            }
            CompleteSnap();
            _pairingTimer.Stop();
            _pairingPending = false;
            _hideTimer.Stop();
            _tip.Hide(this);
            DismissBubble();
            _peeking = false;
            if (_tuckProgress > 0.001f)
            {
                AnimateTuck(false);
            }

            CancelForegroundRestore();
            _previousForeground = CapturePreviousForeground();
            Rectangle area = Screen.FromRectangle(Bounds).WorkingArea;
            Size preferred = menu.GetPreferredSize(Size.Empty);
            Rectangle target = PlacePopup(area, preferred);
            Rectangle petContent = PetVisualScreenBounds();
            GlassContextMenuStrip glass = menu as GlassContextMenuStrip;
            if (glass != null && !glass.IsDisposed)
            {
                glass.OpenAnchor = petContent;
                glass.AvoidBounds = petContent;
            }
            _preservePreviousOnOpening = true;
            try
            {
                menu.Show(new Point(target.X, target.Y));
            }
            catch (Exception)
            {
                _preservePreviousOnOpening = false;
                AbortMenuOpen();
                return;
            }
            _preservePreviousOnOpening = false;
            if (!menu.Visible || !_menuOpen)
            {
                AbortMenuOpen();
                return;
            }

            Rectangle placed = PlacePopup(area, menu.Size);
            if (glass != null && !glass.IsDisposed)
            {
                glass.SyncRestLocation(placed.Location);
                glass.ActivateForKeyboard();
            }
            else
            {
                if (menu.Location != placed.Location)
                {
                    NativeMethods.MoveWindowTo(menu.Handle, placed.X, placed.Y);
                }
                NativeMethods.ForceForegroundWindow(menu.Handle);
                NativeMethods.SetFocus(menu.Handle);
            }
        }

        private Rectangle PlacePopup(Rectangle area, Size menuSize)
        {
            Rectangle pet = PetVisualScreenBounds();
            int dpiGap = (int)Math.Round(8f * _scale);
            int edgePad = (int)Math.Round(4f * _scale);
            int w = Math.Max(1, menuSize.Width);
            int h = Math.Max(1, menuSize.Height);
            int minX = area.Left + edgePad;
            int maxX = area.Right - edgePad - w;
            int minY = area.Top + edgePad;
            int maxY = area.Bottom - edgePad - h;

            // macOS Dock style: prefer the side of the pet with room, keep an 8 DIP
            // gap, center on the perpendicular axis, then clamp to the monitor work area.
            int x;
            int y;
            int rightX = pet.Right + dpiGap;
            if (rightX <= maxX)
            {
                x = rightX;
                y = ClampValue(pet.Top + (pet.Height - h) / 2, minY, maxY);
                return new Rectangle(x, y, w, h);
            }
            int leftX = pet.Left - dpiGap - w;
            if (leftX >= minX)
            {
                x = leftX;
                y = ClampValue(pet.Top + (pet.Height - h) / 2, minY, maxY);
                return new Rectangle(x, y, w, h);
            }
            int belowY = pet.Bottom + dpiGap;
            if (belowY <= maxY)
            {
                x = ClampValue(pet.Left + (pet.Width - w) / 2, minX, maxX);
                return new Rectangle(x, belowY, w, h);
            }
            int aboveY = pet.Top - dpiGap - h;
            if (aboveY >= minY)
            {
                x = ClampValue(pet.Left + (pet.Width - w) / 2, minX, maxX);
                return new Rectangle(x, aboveY, w, h);
            }

            // No side has full room (tiny work area): pick the roomiest side and
            // clamp inside the work area.
            int rightSpace = maxX - rightX;
            int leftSpace = leftX - minX;
            int belowSpace = maxY - belowY;
            int aboveSpace = aboveY - minY;
            if (rightSpace >= leftSpace && rightSpace >= belowSpace && rightSpace >= aboveSpace)
            {
                x = rightX;
                y = pet.Top + (pet.Height - h) / 2;
            }
            else if (leftSpace >= belowSpace && leftSpace >= aboveSpace)
            {
                x = leftX;
                y = pet.Top + (pet.Height - h) / 2;
            }
            else if (belowSpace >= aboveSpace)
            {
                x = pet.Left + (pet.Width - w) / 2;
                y = belowY;
            }
            else
            {
                x = pet.Left + (pet.Width - w) / 2;
                y = aboveY;
            }
            x = ClampValue(x, minX, maxX);
            y = ClampValue(y, minY, maxY);
            return new Rectangle(x, y, w, h);
        }

        private static int ClampValue(int value, int min, int max)
        {
            if (max < min)
            {
                return min;
            }
            return value < min ? min : (value > max ? max : value);
        }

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
                if (_edge == DockStyle.None || _hover || _pressed || !Visible || IsMenuOpen) return;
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

            _scaleTimer = new Timer { Interval = 15 };
            _scaleTimer.Tick += OnScaleTick;
            _snapTimer = new Timer { Interval = 15 };
            _snapTimer.Tick += OnSnapTick;
            _foregroundRestoreTimer = new Timer { Interval = 45 };
            _foregroundRestoreTimer.Tick += delegate
            {
                _foregroundRestoreTimer.Stop();
                RestorePreviousForegroundIfNeeded();
            };

            _tip = new ToolTip();
            _tip.InitialDelay = 350;
            _tip.ShowAlways = true;
            _pairingTimer = new Timer { Interval = 70 };
            _pairingTimer.Tick += delegate
            {
                if (_pairingPreview == null) { _pairingTimer.Stop(); return; }
                if (!_bubble.IsPairing)
                {
                    if (DateTime.UtcNow < _pairingReadyAt) return;
                    if (_hover && Visible && !IsMenuOpen) ShowPairingPreview();
                    else _pairingTimer.Stop();
                    return;
                }
                Point cursor = Cursor.Position;
                if ((cursor.X >= _bubble.Left && cursor.X < _bubble.Right &&
                    cursor.Y >= _bubble.Top && cursor.Y < _bubble.Bottom) || _hover || _pressed || _dragging)
                {
                    _pairingPending = false;
                    return;
                }
                if (!_pairingPending) { _pairingPending = true; _pairingLeftAt = DateTime.UtcNow; return; }
                if ((DateTime.UtcNow - _pairingLeftAt).TotalMilliseconds < 500) return;
                _pairingPending = false;
                DismissBubble();
                if (!_hover) ScheduleTuck();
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
            CompleteSnap();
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
            _opaqueFractions.Clear();
            _lastPetSprite = null;
            _lastLuckyCell = Rectangle.Empty;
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
            if (_petReach != null) { _petReach.Dispose(); _petReach = null; }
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
            _petReach = LoadSpriteResource("PhoneInput.sprites." + prefix + "-reach.png");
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

        public bool PairingVisible { get { return _bubble != null && !_bubble.IsDisposed && _bubble.IsPairing; } }

        public void SetPairing(PairingPreview preview)
        {
            _pairingPreview = preview;
            if (preview == null && PairingVisible) DismissBubble();
            else if (preview != null && PairingVisible) _bubble.ShowPairing(this, preview, _scale);
            UpdatePetTimerState();
        }

        private void ShowPairingPreview()
        {
            if (!_hover || !Visible || IsDisposed || IsMenuOpen || _pairingPreview == null) return;
            _bubble.ShowPairing(this, _pairingPreview, _scale);
            _pairingPending = false;
            Render();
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
            CompleteSnap();
            Point center = new Point(Left + Width / 2, Top + Height / 2);
            _mode = mode;
            _reach = null;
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

            DateTime now = DateTime.UtcNow;
            if (_reach != null && !_reach.Update(now, EdgeCursor())) _reach = null;
            if (TuckedPet && _reach == null && !_hover && !_pressed && !IsMenuOpen && !PairingVisible)
            {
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

        private bool TuckedPet
        {
            get { return IsPetMode && _edge != DockStyle.None && _tuckProgress >= 0.99f; }
        }

        private PointF EdgeCursor()
        {
            return EdgeReach.Target(_edge, Bounds, Cursor.Position, EffectiveScale * _visualScale, PetLogicalMargin);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            _petPhaseStart = DateTime.UtcNow;
            _hideTimer.Stop();
            if (TuckedPet && !IsMenuOpen && !_pressed)
            {
                if (_reach == null || !_reach.Resume(_petPhaseStart))
                {
                    float lift, tilt;
                    bool perk;
                    PeekPose(_petPhaseStart, out lift, out tilt, out perk);
                    _reach = new EdgeReach(_petPhaseStart, _edge == DockStyle.Left || _edge == DockStyle.Right,
                        EdgeCursor(), lift, tilt, NativeMethods.AnimationsEnabled);
                }
            }
            else if (_tuckProgress > 0f) AnimateTuck(false);
            _peeking = false;
            Render();
            if (!IsMenuOpen)
            {
                _pairingTimer.Stop();
                _pairingReadyAt = DateTime.UtcNow.AddMilliseconds(320);
                _pairingTimer.Start();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (PairingVisible) { _pairingPending = true; _pairingLeftAt = DateTime.UtcNow; }
            EndPetHover();
            if (!PairingVisible) _pairingTimer.Stop();
            _tip.Hide(this);
            if (!PairingVisible) DismissBubble();
            if (!_pressed)
            {
                Render();
                if (!IsMenuOpen)
                {
                    ScheduleTuck();
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _pairingTimer.Stop();
            _hideTimer.Stop();
            _tip.Hide(this);
            DismissBubble();
            if (e.Button == MouseButtons.Right)
            {
                // Open on MouseUp so the menu never fights the click that summoned it.
                // If a menu was already open (or native auto-close just consumed this
                // press), this click is a toggle-close and must not reopen on release.
                CompleteSnap();
                bool suppressRightOpen = _suppressRightOpen &&
                    (DateTime.UtcNow - _suppressRightOpenAt).TotalMilliseconds < 400.0;
                bool rightMenuWasOpen = IsMenuOpen;
                if (rightMenuWasOpen)
                {
                    ClosePopupMenu();
                }
                _rightCloseOnly = rightMenuWasOpen || suppressRightOpen;
                _suppressRightOpen = false;
                _rightPressed = true;
                _rightDragging = false;
                _rightDownCursor = Cursor.Position;
                return;
            }
            if (e.Button != MouseButtons.Left)
            {
                return;
            }
            bool leftMenuWasOpen = IsMenuOpen;
            _leftCloseOnly = leftMenuWasOpen ||
                (DateTime.UtcNow - _menuClosedAt).TotalMilliseconds < 250.0;
            if (leftMenuWasOpen)
            {
                ClosePopupMenu();
                _hideTimer.Stop();
            }
            if (_leftCloseOnly)
            {
                // A click that dismisses the open menu must not also drag or open
                // the main window; the next click starts a fresh interaction.
                _hideTimer.Stop();
                _pressed = false;
                _dragging = false;
                if (Capture)
                {
                    Capture = false;
                }
                return;
            }
            CompleteSnap();
            _animTimer.Stop();
            if (!TuckedPet) _tuckProgress = 0f;
            _peeking = false;
            _pressed = true;
            _dragging = false;
            _dragDirection = 0;
            _dragStartedAt = DateTime.UtcNow;
            _dragStartCursor = Cursor.Position;
            _dragStartLocation = Location;
            Capture = true;
            UpdateVisualScaleTarget();
            Render();
        }

        private void EndPetHover()
        {
            // 右键弹出菜单也可能触发 MouseLeave，不能重复启动收爪。
            if (!_hover) return;
            _hover = false;
            if (_reach != null)
            {
                _reach.Release(DateTime.UtcNow);
                ScheduleNextPeek();
            }
            _petPhaseStart = DateTime.UtcNow.AddMilliseconds(80 + 90);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_rightPressed)
            {
                Point rightCursor = Cursor.Position;
                if (Math.Abs(rightCursor.X - _rightDownCursor.X) > 4 || Math.Abs(rightCursor.Y - _rightDownCursor.Y) > 4)
                {
                    _rightDragging = true;
                }
            }
            if (!_pressed) return;
            Point cursor = Cursor.Position;
            int dx = cursor.X - _dragStartCursor.X;
            int dy = cursor.Y - _dragStartCursor.Y;
            if (!_dragging && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4))
            {
                _reach = null;
                _tuckProgress = 0f;
                _dragging = true;
                _dragStartedAt = DateTime.UtcNow;
                _dragDirection = dx >= 0 ? 1 : -1;
                UpdateVisualScaleTarget();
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
            if (e.Button == MouseButtons.Right)
            {
                bool wasPressed = _rightPressed;
                bool wasDragging = _rightDragging;
                bool closeOnly = _rightCloseOnly;
                _rightPressed = false;
                _rightDragging = false;
                _rightCloseOnly = false;
                if (wasPressed && !wasDragging)
                {
                    Point cursor = Cursor.Position;
                    bool withinThreshold = Math.Abs(cursor.X - _rightDownCursor.X) <= 4 &&
                        Math.Abs(cursor.Y - _rightDownCursor.Y) <= 4;
                    if (withinThreshold)
                    {
                        if (closeOnly || IsMenuOpen)
                        {
                            if (IsMenuOpen)
                            {
                                ClosePopupMenu();
                            }
                        }
                        else
                        {
                            ShowPopupMenu();
                        }
                    }
                }
                return;
            }
            if (e.Button != MouseButtons.Left)
            {
                return;
            }
            if (_leftCloseOnly)
            {
                _leftCloseOnly = false;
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
            UpdateVisualScaleTarget();
            Render();
            if (!_hover && !PairingVisible) ScheduleTuck();
            if (wasClick)
            {
                if (IsMenuOpen)
                {
                    ClosePopupMenu();
                }
                if (_openAction != null)
                {
                    _openAction();
                }
            }
        }

        private void ScheduleTuck()
        {
            if (IsMenuOpen)
            {
                _hideTimer.Stop();
                return;
            }
            if (_snapActive)
            {
                _hideTimer.Stop();
                return;
            }
            if (_edge != DockStyle.None && _tuckProgress < 0.99f && !PairingVisible) _hideTimer.Start();
        }

        private void AnimateTuck(bool tucked)
        {
            _reach = null;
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
            _hideTimer.Stop();
            int margin = (int)Math.Round(CurrentLogicalMargin * EffectiveScale);
            int left = Left + margin - area.Left;
            int top = Top + margin - area.Top;
            int right = area.Right - Right + margin;
            int bottom = area.Bottom - Bottom + margin;
            int nearest = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
            DockStyle edge = DockStyle.None;
            Point target = Location;
            if (nearest <= 14f * EffectiveScale)
            {
                if (nearest == left) { edge = DockStyle.Left; target = new Point(area.Left - margin, Top); }
                else if (nearest == right) { edge = DockStyle.Right; target = new Point(area.Right - Width + margin, Top); }
                else if (nearest == top) { edge = DockStyle.Top; target = new Point(Left, area.Top - margin); }
                else { edge = DockStyle.Bottom; target = new Point(Left, area.Bottom - Height + margin); }
            }
            _edge = edge;
            if (!NativeMethods.AnimationsEnabled || (Left == target.X && Top == target.Y))
            {
                _snapActive = false;
                _snapTimer.Stop();
                Location = target;
                return;
            }
            _snapActive = true;
            _snapPosition = new PointF(Left, Top);
            _snapVelocity = new PointF(0f, 0f);
            _snapTarget = target;
            _snapTickAt = DateTime.UtcNow;
            if (!_snapTimer.Enabled)
            {
                _snapTimer.Start();
            }
        }

        private void CompleteSnap()
        {
            if (!_snapActive)
            {
                return;
            }
            _snapActive = false;
            _snapTimer.Stop();
            Location = _snapTarget;
        }

        private void OnSnapTick(object sender, EventArgs e)
        {
            if (!_snapActive || IsDisposed || !Visible)
            {
                _snapActive = false;
                _snapTimer.Stop();
                return;
            }
            DateTime now = DateTime.UtcNow;
            float dt = (float)(now - _snapTickAt).TotalSeconds;
            _snapTickAt = now;
            if (dt <= 0f)
            {
                return;
            }
            if (dt > 0.05f)
            {
                dt = 0.05f;
            }
            const float stiffness = 420f;
            const float damping = 24f;
            int steps = Math.Max(1, (int)Math.Ceiling(dt / (1f / 120f)));
            float h = dt / steps;
            float px = _snapPosition.X;
            float py = _snapPosition.Y;
            float vx = _snapVelocity.X;
            float vy = _snapVelocity.Y;
            for (int i = 0; i < steps; i++)
            {
                float ax = (_snapTarget.X - px) * stiffness - vx * damping;
                float ay = (_snapTarget.Y - py) * stiffness - vy * damping;
                vx += ax * h;
                vy += ay * h;
                px += vx * h;
                py += vy * h;
            }
            _snapPosition = new PointF(px, py);
            _snapVelocity = new PointF(vx, vy);
            bool settled = Math.Abs(_snapTarget.X - px) < 0.35f && Math.Abs(_snapTarget.Y - py) < 0.35f &&
                Math.Abs(vx) < 4f && Math.Abs(vy) < 4f;
            if (settled)
            {
                _snapActive = false;
                _snapTimer.Stop();
                _snapPosition = new PointF(_snapTarget.X, _snapTarget.Y);
                _snapVelocity = new PointF(0f, 0f);
                Location = _snapTarget;
                if (!_hover && !_pressed && !IsMenuOpen)
                {
                    ScheduleTuck();
                }
                return;
            }
            Location = new Point((int)Math.Round(px), (int)Math.Round(py));
        }

        private void UpdateVisualScaleTarget()
        {
            float target = _dragging ? 1.035f : (_pressed ? 0.96f : 1f);
            if (Math.Abs(target - _visualScaleTarget) < 0.0001f)
            {
                return;
            }
            _visualScaleTarget = target;
            if (!NativeMethods.AnimationsEnabled)
            {
                _visualScale = target;
                _visualScaleVelocity = 0f;
                _scaleTimer.Stop();
                Render();
                return;
            }
            _scaleTickAt = DateTime.UtcNow;
            if (!_scaleTimer.Enabled)
            {
                _scaleTimer.Start();
            }
        }

        private void OnScaleTick(object sender, EventArgs e)
        {
            if (IsDisposed || !Visible)
            {
                _scaleTimer.Stop();
                return;
            }
            DateTime now = DateTime.UtcNow;
            float dt = (float)(now - _scaleTickAt).TotalSeconds;
            _scaleTickAt = now;
            if (dt <= 0f)
            {
                return;
            }
            if (dt > 0.05f)
            {
                dt = 0.05f;
            }
            const float stiffness = 520f;
            const float damping = 30f;
            int steps = Math.Max(1, (int)Math.Ceiling(dt / (1f / 120f)));
            float h = dt / steps;
            float value = _visualScale;
            float velocity = _visualScaleVelocity;
            for (int i = 0; i < steps; i++)
            {
                float accel = (_visualScaleTarget - value) * stiffness - velocity * damping;
                velocity += accel * h;
                value += velocity * h;
            }
            _visualScale = value;
            _visualScaleVelocity = velocity;
            bool settled = Math.Abs(_visualScaleTarget - value) < 0.0006f && Math.Abs(velocity) < 0.02f;
            if (settled)
            {
                _visualScale = _visualScaleTarget;
                _visualScaleVelocity = 0f;
                _scaleTimer.Stop();
            }
            Render();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (_hideTimer == null) return;
            _hideTimer.Stop();
            _pairingTimer.Stop();
            _animTimer.Stop();
            _hover = false;
            _pairingPending = false;
            _reach = null;
            _peeking = false;
            _tuckProgress = 0f;
            if (!Visible)
            {
                if (IsMenuOpen)
                {
                    ClosePopupMenu();
                }
                _rightPressed = false;
                _rightDragging = false;
                _rightCloseOnly = false;
                _suppressRightOpen = false;
                _leftCloseOnly = false;
                _preservePreviousOnOpening = false;
                _snapActive = false;
                _snapTimer.Stop();
                _visualScale = 1f;
                _visualScaleTarget = 1f;
                _visualScaleVelocity = 0f;
                _scaleTimer.Stop();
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
            if (!Capture)
            {
                if (_pressed)
                {
                    bool wasDragging = _dragging;
                    _pressed = false;
                    _dragging = false;
                    _dragDirection = 0;
                    _petPhaseStart = DateTime.UtcNow;
                    UpdateVisualScaleTarget();
                    if (wasDragging)
                    {
                        SnapToEdge(Screen.FromPoint(Cursor.Position).WorkingArea);
                    }
                    Render();
                    if (!_hover)
                    {
                        ScheduleTuck();
                    }
                }
                _rightPressed = false;
                _rightDragging = false;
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
                    float visualFactor = factor * _visualScale;
                    // Scale around the pixel center of the buffer. Using logical
                    // center here left the scaled pet/ball shifted up-left and clipped.
                    g.TranslateTransform(surface.Width / 2f, surface.Height / 2f);
                    g.ScaleTransform(visualFactor, visualFactor);
                    g.TranslateTransform(-CurrentLogicalWidth / 2f, -CurrentLogicalHeight / 2f);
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
                    float visualScale = EffectiveScale * _visualScale;
                    g.TranslateTransform(width / 2f, height / 2f);
                    g.ScaleTransform(visualScale, visualScale);
                    g.TranslateTransform(-CurrentLogicalWidth / 2f, -CurrentLogicalHeight / 2f);

                    RectangleF clipBounds = new RectangleF(PetLogicalMargin, PetLogicalMargin,
                        PetLogicalWidth - PetLogicalMargin * 2f, PetLogicalHeight - PetLogicalMargin * 2f);

                    if (TuckedPet)
                    {
                        g.SetClip(clipBounds);
                        DrawPeekingCat(g, clipBounds);
                        if (_reach != null) _reach.Draw(g, _petReach, _edge, clipBounds);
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
            _lastPetSprite = sprite;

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
            _lastLuckyCell = source;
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

        private void PeekPose(DateTime now, out float amount, out float tilt, out bool perk)
        {
            perk = false;
            if (_reach != null)
            {
                amount = _reach.Lift;
                tilt = _reach.Tilt;
                return;
            }
            amount = 0f;
            tilt = 0f;
            if (_peeking)
            {
                double elapsed = (now - _peekStarted).TotalMilliseconds;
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
        }

        private void DrawPeekingCat(Graphics g, RectangleF bounds)
        {
            float amount, tilt;
            bool perk;
            PeekPose(DateTime.UtcNow, out amount, out tilt, out perk);
            if (_mode == FloatingBallMode.Lucky)
            {
                DrawLuckyPeeking(g, bounds, amount, tilt, perk);
                return;
            }
            bool side = _edge == DockStyle.Left || _edge == DockStyle.Right;
            Bitmap sprite = side ? _petPeek : _petPeekBottom;
            if (perk) sprite = (side ? _petPeekPerk : _petPeekBottomPerk) ?? sprite;
            if (sprite == null) return;

            // 探头帧是近景放大图，按与本体头部一致的像素比例绘制；露出距离
            // 同比缩放，保持未探头时只露半个脑袋的观感，且不再放大头部。
            float size = side ? PeekSideSize : PeekBottomSize;
            float minReveal = side ? PeekSideRevealMin : PeekBottomRevealMin;
            float maxReveal = side ? PeekSideRevealMax : PeekBottomRevealMax;
            float reveal = minReveal + (maxReveal - minReveal) * amount;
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

        private void DrawLuckyPeeking(Graphics g, RectangleF bounds, float amount, float tilt, bool perk)
        {
            bool side = _edge == DockStyle.Left || _edge == DockStyle.Right;
            // Use the seated face: the running cells show the hindquarters when clipped.
            int col = perk ? 1 : 0;
            float height = 69f;
            float width = height * 192f / 208f;
            float reveal = side ? 29f + 18f * amount : VerticalReveal + (64f - VerticalReveal) * amount;
            GraphicsState state = g.Save();
            try
            {
                if (side)
                {
                    bool left = _edge == DockStyle.Left;
                    float ax = left ? bounds.Left + reveal - width / 2f : bounds.Right - reveal + width / 2f;
                    float ay = bounds.Top + bounds.Height / 2f;
                    g.TranslateTransform(ax, ay);
                    g.RotateTransform((left ? 55f : -55f) + tilt);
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
                DrawLuckyCell(g, 0, col, new RectangleF(-width / 2f, -height / 2f, width, height));
            }
            finally
            {
                g.Restore(state);
            }
        }

        // Screen-space bounds of the pet's opaque pixels: the window is mostly
        // transparent margin, so menus anchored to Bounds float far from the cat.
        private Rectangle PetVisualScreenBounds()
        {
            Rectangle window = Bounds;
            if (!IsPetMode)
            {
                return window;
            }

            RectangleF destination;
            RectangleF fraction;
            if (_mode == FloatingBallMode.Lucky)
            {
                if (_luckyAtlas == null || _lastLuckyCell.Width <= 0)
                {
                    return window;
                }
                float luckyHeight = 69f;
                float luckyWidth = luckyHeight * 192f / 208f;
                destination = new RectangleF(PetLogicalWidth / 2f - luckyWidth / 2f,
                    PetLogicalHeight - 10f - luckyHeight, luckyWidth, luckyHeight);
                fraction = OpaqueFraction(_luckyAtlas, _lastLuckyCell);
            }
            else
            {
                Bitmap sprite = _lastPetSprite ?? _petIdle;
                if (sprite == null)
                {
                    return window;
                }
                destination = new RectangleF(PetLogicalWidth / 2f - 46f, PetLogicalHeight - 10f - 69f, 92f, 69f);
                fraction = OpaqueFraction(sprite, new Rectangle(0, 0, sprite.Width, sprite.Height));
            }

            RectangleF content = new RectangleF(
                destination.X + destination.Width * fraction.X,
                destination.Y + destination.Height * fraction.Y,
                destination.Width * fraction.Width,
                destination.Height * fraction.Height);

            // Mirror the draw transform in RenderPetCat: scale around the logical center.
            float scale = EffectiveScale * _visualScale;
            float cx = CurrentLogicalWidth / 2f;
            float cy = CurrentLogicalHeight / 2f;
            RectangleF screen = new RectangleF(
                window.Left + cx + (content.X - cx) * scale,
                window.Top + cy + (content.Y - cy) * scale,
                content.Width * scale,
                content.Height * scale);
            Rectangle rounded = Rectangle.Round(screen);
            return rounded.Width > 0 && rounded.Height > 0 ? rounded : window;
        }

        // Normalized bounds of pixels with meaningful alpha inside source, cached
        // per bitmap because the pet redraws many times a second.
        private RectangleF OpaqueFraction(Bitmap bitmap, Rectangle source)
        {
            RectangleF cached;
            if (_opaqueFractions.TryGetValue(bitmap, out cached))
            {
                return cached;
            }
            RectangleF result = new RectangleF(0f, 0f, 1f, 1f);
            try
            {
                source.Intersect(new Rectangle(0, 0, bitmap.Width, bitmap.Height));
                if (source.Width > 0 && source.Height > 0)
                {
                    BitmapData data = bitmap.LockBits(source, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        int minX = source.Width;
                        int minY = source.Height;
                        int maxX = -1;
                        int maxY = -1;
                        for (int y = 0; y < source.Height; y++)
                        {
                            IntPtr row = new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride);
                            for (int x = 0; x < source.Width; x++)
                            {
                                if (Marshal.ReadByte(row, x * 4 + 3) >= 16)
                                {
                                    if (x < minX) minX = x;
                                    if (x > maxX) maxX = x;
                                    if (y < minY) minY = y;
                                    if (y > maxY) maxY = y;
                                }
                            }
                        }
                        if (maxX >= minX && maxY >= minY)
                        {
                            result = new RectangleF(
                                (float)minX / source.Width,
                                (float)minY / source.Height,
                                (float)(maxX - minX + 1) / source.Width,
                                (float)(maxY - minY + 1) / source.Height);
                        }
                    }
                    finally
                    {
                        bitmap.UnlockBits(data);
                    }
                }
            }
            catch (Exception) { }
            _opaqueFractions[bitmap] = result;
            return result;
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
                ContextMenuStrip menu = _popupMenu;
                _popupMenu = null;
                _menuOpen = false;
                _preservePreviousOnOpening = false;
                if (_foregroundRestoreTimer != null)
                {
                    _foregroundRestoreTimer.Stop();
                }
                _previousForeground = IntPtr.Zero;
                _restoreMenuHandles.Clear();
                if (menu != null)
                {
                    menu.Opening -= OnPopupMenuOpening;
                    menu.Closed -= OnPopupMenuClosed;
                    if (!menu.IsDisposed)
                    {
                        try
                        {
                            if (menu.Visible)
                            {
                                GlassContextMenuStrip.CloseMenuTree(menu);
                            }
                        }
                        catch (Exception) { }
                        try { menu.Dispose(); } catch (Exception) { }
                    }
                }
                if (_hideTimer != null) _hideTimer.Dispose();
                if (_animTimer != null) _animTimer.Dispose();
                if (_petTimer != null) _petTimer.Dispose();
                if (_scaleTimer != null) _scaleTimer.Dispose();
                if (_snapTimer != null) _snapTimer.Dispose();
                if (_foregroundRestoreTimer != null) _foregroundRestoreTimer.Dispose();
                if (_pairingTimer != null) _pairingTimer.Dispose();
                if (_tip != null) _tip.Dispose();
                if (_bubble != null) _bubble.Dispose();
                DisposePetSprites();
            }
            base.Dispose(disposing);
        }
    }
}
