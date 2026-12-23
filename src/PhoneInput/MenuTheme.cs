using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PhoneInput
{
    internal sealed class MenuPalette
    {
        public Color BgTop;
        public Color BgBottom;
        public Color Border;
        public Color TopSheen;
        public Color Text;
        public Color TextMuted;
        public Color HoverBg;
        public Color HoverText;
        public Color Separator;
        public Color CheckColor;
        public Color HoverCheckColor;
        public Color DangerText;
        public Color DangerHoverBg;
        public Color DangerHoverText;
        public float ItemRadius;

        public static readonly MenuPalette Aurora = new MenuPalette
        {
            BgTop = Color.FromArgb(252, 254, 255),
            BgBottom = Color.FromArgb(242, 248, 255),
            Border = Color.FromArgb(206, 222, 242),
            TopSheen = Color.FromArgb(220, 255, 255, 255),
            Text = Color.FromArgb(23, 37, 56),
            TextMuted = Color.FromArgb(128, 146, 168),
            HoverBg = Color.FromArgb(224, 238, 255),
            HoverText = Color.FromArgb(7, 86, 194),
            Separator = Color.FromArgb(224, 234, 246),
            CheckColor = Color.FromArgb(7, 94, 203),
            HoverCheckColor = Color.FromArgb(7, 86, 194),
            DangerText = Color.FromArgb(196, 48, 46),
            DangerHoverBg = Color.FromArgb(253, 232, 232),
            DangerHoverText = Color.FromArgb(176, 32, 30),
            ItemRadius = 8f
        };

        public static readonly MenuPalette Apple = new MenuPalette
        {
            BgTop = Color.FromArgb(254, 254, 255),
            BgBottom = Color.FromArgb(248, 248, 251),
            Border = Color.FromArgb(216, 216, 223),
            TopSheen = Color.FromArgb(240, 255, 255, 255),
            Text = Color.FromArgb(29, 29, 31),
            TextMuted = Color.FromArgb(142, 142, 147),
            HoverBg = Color.FromArgb(0, 113, 227),
            HoverText = Color.White,
            Separator = Color.FromArgb(230, 230, 235),
            CheckColor = Color.FromArgb(29, 29, 31),
            HoverCheckColor = Color.White,
            DangerText = Color.FromArgb(215, 0, 21),
            DangerHoverBg = Color.FromArgb(255, 59, 48),
            DangerHoverText = Color.White,
            ItemRadius = 7f
        };

        public Color SurfaceAt(int y, int height)
        {
            if (height <= 1)
            {
                return BgTop;
            }
            float t = Math.Max(0f, Math.Min(1f, y / (float)(height - 1)));
            return Color.FromArgb(
                (int)Math.Round(BgTop.R + (BgBottom.R - BgTop.R) * t),
                (int)Math.Round(BgTop.G + (BgBottom.G - BgTop.G) * t),
                (int)Math.Round(BgTop.B + (BgBottom.B - BgTop.B) * t));
        }
    }

    internal sealed class AppColorTable : ProfessionalColorTable
    {
        private static MenuPalette P { get { return AppMenuRenderer.ActivePalette; } }

        public override Color ToolStripDropDownBackground { get { return P.BgBottom; } }
        public override Color MenuBorder { get { return P.Border; } }
        public override Color MenuItemBorder { get { return P.HoverBg; } }
        public override Color MenuItemSelected { get { return P.HoverBg; } }
        public override Color MenuItemSelectedGradientBegin { get { return P.HoverBg; } }
        public override Color MenuItemSelectedGradientEnd { get { return P.HoverBg; } }
        public override Color ImageMarginGradientBegin { get { return P.BgBottom; } }
        public override Color ImageMarginGradientMiddle { get { return P.BgBottom; } }
        public override Color ImageMarginGradientEnd { get { return P.BgBottom; } }
        public override Color SeparatorDark { get { return P.Separator; } }
        public override Color SeparatorLight { get { return P.BgBottom; } }
    }

    internal sealed class AppMenuRenderer : ToolStripProfessionalRenderer
    {
        internal const string DangerTag = "danger";
        private const int HighlightMotionMs = 140;
        private const float PillInset = 4f;

        private static bool _appleTheme;
        private static readonly Dictionary<ToolStripItem, DateTime> SelectionStarts = new Dictionary<ToolStripItem, DateTime>();
        private static readonly Dictionary<ToolStrip, DateTime> AnimatedStrips = new Dictionary<ToolStrip, DateTime>();
        private static Timer _highlightTimer;

        public static bool AppleTheme
        {
            get { return _appleTheme; }
            set { _appleTheme = value; }
        }

        internal static MenuPalette ActivePalette
        {
            get { return _appleTheme ? MenuPalette.Apple : MenuPalette.Aurora; }
        }

        public AppMenuRenderer() : base(new AppColorTable())
        {
            RoundedEdges = false;
        }

        internal static bool IsDanger(ToolStripItem item)
        {
            return item != null && string.Equals(item.Tag as string, DangerTag, StringComparison.Ordinal);
        }

        private static float DpiScale(Control control)
        {
            try { return Math.Max(1f, control.DeviceDpi / 96f); } catch (Exception) { return 1f; }
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.25f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static void EnsureHighlightTimer()
        {
            if (_highlightTimer == null)
            {
                _highlightTimer = new Timer { Interval = 15 };
                _highlightTimer.Tick += delegate { OnHighlightTick(); };
            }
            if (!_highlightTimer.Enabled)
            {
                _highlightTimer.Start();
            }
        }

        private static void OnHighlightTick()
        {
            if (AnimatedStrips.Count == 0)
            {
                _highlightTimer.Stop();
                return;
            }
            DateTime now = DateTime.UtcNow;
            List<ToolStrip> strips = new List<ToolStrip>(AnimatedStrips.Keys);
            bool any = false;
            for (int i = 0; i < strips.Count; i++)
            {
                ToolStrip strip = strips[i];
                DateTime until;
                if (!AnimatedStrips.TryGetValue(strip, out until))
                {
                    continue;
                }
                if (strip.IsDisposed || !strip.Visible || now > until)
                {
                    AnimatedStrips.Remove(strip);
                    continue;
                }
                any = true;
                strip.Invalidate();
            }
            if (!any)
            {
                _highlightTimer.Stop();
            }
        }

        private static float SelectionProgress(ToolStripItem item)
        {
            if (!GlassContextMenuStrip.AnimationsAllowed)
            {
                return 1f;
            }
            DateTime now = DateTime.UtcNow;
            DateTime start;
            if (!SelectionStarts.TryGetValue(item, out start))
            {
                if (SelectionStarts.Count > 128)
                {
                    SelectionStarts.Clear();
                }
                start = now;
                SelectionStarts[item] = start;
                ToolStrip strip = item.Owner;
                if (strip != null)
                {
                    AnimatedStrips[strip] = now.AddMilliseconds(HighlightMotionMs + 30);
                    EnsureHighlightTimer();
                }
            }
            float progress = (float)Math.Max(0.0, Math.Min(1.0, (now - start).TotalMilliseconds / HighlightMotionMs));
            if (progress < 1f)
            {
                ToolStrip strip = item.Owner;
                if (strip != null)
                {
                    DateTime until = start.AddMilliseconds(HighlightMotionMs + 30);
                    DateTime existing;
                    if (!AnimatedStrips.TryGetValue(strip, out existing) || existing < until)
                    {
                        AnimatedStrips[strip] = until;
                        EnsureHighlightTimer();
                    }
                }
            }
            return progress;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            MenuPalette p = ActivePalette;
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                RectangleF bounds = new RectangleF(0f, 0f, e.ToolStrip.Width, e.ToolStrip.Height);
                using (LinearGradientBrush glass = new LinearGradientBrush(bounds, p.BgTop, p.BgBottom, 90f))
                {
                    g.FillRectangle(glass, bounds);
                }

                // The Windows 11 popup clip uses an 8px outer radius. Draw a concentric
                // 1px inner stroke (8px radius, inset 1px) so the hairline follows the
                // rounded edge instead of being cut off at the corners.
                float dpi = DpiScale(e.ToolStrip);
                float inset = 1f * dpi;
                RectangleF borderRect = new RectangleF(inset, inset,
                    Math.Max(0f, bounds.Width - inset * 2f), Math.Max(0f, bounds.Height - inset * 2f));
                using (GraphicsPath borderPath = Ui.RoundRect(borderRect, 8f * dpi, 8f * dpi))
                using (Pen border = new Pen(p.Border, 1f * dpi))
                {
                    border.LineJoin = LineJoin.Round;
                    g.DrawPath(border, borderPath);
                }
                using (Pen sheen = new Pen(p.TopSheen, 1f * dpi))
                {
                    sheen.StartCap = sheen.EndCap = LineCap.Round;
                    float sheenStart = 14f * dpi;
                    g.DrawLine(sheen, sheenStart, 2f * dpi, Math.Max(sheenStart + 6f, bounds.Width - sheenStart), 2f * dpi);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // Surface and hairline border are rendered in OnRenderToolStripBackground.
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled)
            {
                SelectionStarts.Remove(e.Item);
                return;
            }
            MenuPalette p = ActivePalette;
            bool danger = IsDanger(e.Item);
            float dpi = DpiScale(e.ToolStrip);
            float progress = SelectionProgress(e.Item);
            float eased = EaseOutBack(progress);
            // Selection feedback starts immediately (no delay) and springs from 95% to 100%.
            float scale = 1f + (0.95f - 1f) * (1f - eased);
            float stripWidth = Math.Max(0f, e.ToolStrip.Width);
            RectangleF bounds = new RectangleF(PillInset * dpi, 1.5f,
                Math.Max(0f, stripWidth - PillInset * 2f * dpi), Math.Max(0f, e.Item.Height - 3f));
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (Math.Abs(scale - 1f) > 0.001f)
                {
                    float cx = bounds.X + bounds.Width / 2f;
                    float cy = bounds.Y + bounds.Height / 2f;
                    g.TranslateTransform(cx, cy);
                    g.ScaleTransform(scale, scale);
                    g.TranslateTransform(-cx, -cy);
                }
                using (GraphicsPath path = Ui.RoundRect(bounds, p.ItemRadius * dpi))
                using (SolidBrush brush = new SolidBrush(danger ? p.DangerHoverBg : p.HoverBg))
                {
                    g.FillPath(brush, path);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            MenuPalette p = ActivePalette;
            bool selected = e.Item.Selected && e.Item.Enabled;
            bool danger = IsDanger(e.Item);
            if (!e.Item.Enabled)
            {
                e.TextColor = p.TextMuted;
            }
            else if (danger)
            {
                e.TextColor = selected ? p.DangerHoverText : p.DangerText;
            }
            else
            {
                e.TextColor = selected ? p.HoverText : p.Text;
            }
            // Sample the vertical gradient at the label's row so the GDI background
            // rectangle matches the surface instead of leaving a visible patch behind
            // ClearType glyphs.
            int surfaceY = e.Item.Bounds.Top + e.Item.Height / 2;
            Color surface = p.SurfaceAt(surfaceY, Math.Max(1, e.ToolStrip.Height));
            Color backColor = selected ? (danger ? p.DangerHoverBg : p.HoverBg) : surface;
            Rectangle text = e.TextRectangle;
            float dpi = DpiScale(e.ToolStrip);
            // Root menus have no icon/check column; give the label breathing room
            // inside the rounded selection pill. Submenus keep their check column.
            ContextMenuStrip menu = e.ToolStrip as ContextMenuStrip;
            bool hasColumns = menu != null && (menu.ShowImageMargin || menu.ShowCheckMargin);
            int shift = hasColumns ? 0 : (int)Math.Round(3f * dpi);
            Rectangle drawRect = new Rectangle(text.Left + shift, 0, Math.Max(text.Width + 2, 0), e.Item.Height);
            TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                TextFormatFlags.PreserveGraphicsClipping;
            // Native GDI ClearType on a light surface is pixel-crisp at every DPI (no GDI+ blur).
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, drawRect, e.TextColor, backColor, flags);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            MenuPalette p = ActivePalette;
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(p.Separator, 1f))
            {
                e.Graphics.DrawLine(pen, 14, y, Math.Max(14, e.Item.Width - 14), y);
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            if (e.Item == null)
            {
                return;
            }
            MenuPalette p = ActivePalette;
            bool selected = e.Item.Selected && e.Item.Enabled;
            Color color = !e.Item.Enabled ? p.TextMuted : (selected ? p.HoverText : p.TextMuted);
            Rectangle arrow = e.ArrowRectangle;
            if (arrow.Width <= 0 || arrow.Height <= 0)
            {
                return;
            }
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float cx = arrow.Left + arrow.Width * 0.46f;
                // The arrow Graphics is item-local; center on the full row so the
                // chevron sits exactly midway between the hover pill's top and bottom.
                float cy = e.Item.Height / 2f;
                float halfHeight = 4.2f;
                float width = 3.6f;
                using (Pen pen = new Pen(color, 1.35f))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(cx - width * 0.35f, cy - halfHeight),
                        new PointF(cx + width * 0.55f, cy),
                        new PointF(cx - width * 0.35f, cy + halfHeight)
                    });
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            ToolStripMenuItem item = e.Item as ToolStripMenuItem;
            if (item == null || !item.Checked)
            {
                return;
            }
            MenuPalette p = ActivePalette;
            bool selected = item.Selected && item.Enabled;
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float uiScale = e.ImageRectangle.Width > 0 ? Math.Max(1f, e.ImageRectangle.Width / 16f) : 1f;
                float size = 11f * uiScale;
                // Center the tick in the check column, midway between the menu edge
                // and the label, scaling with the check column at high DPI.
                float x = 14f * uiScale;
                // ImageRectangle is offset inside the row; center on the full item
                // height so the tick matches the hover pill and text center line.
                float cy = e.Item.Height / 2f;
                float top = cy - size / 2f;
                using (Pen pen = new Pen(selected ? p.HoverCheckColor : p.CheckColor, 1.8f * uiScale))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(x, top + size * 0.52f),
                        new PointF(x + size * 0.34f, top + size * 0.84f),
                        new PointF(x + size, top + size * 0.16f)
                    });
                }
            }
            finally
            {
                g.Restore(state);
            }
        }
    }

    internal sealed class GlassContextMenuStrip : ContextMenuStrip
    {
        private const float CornerRadius = 8f;
        private const int OpenMotionMs = 140;
        private const float RootSlidePx = 5f;
        private const float SubmenuSlidePx = 5f;
        private const byte RootStartAlpha = 44;
        private const byte SubmenuStartAlpha = 132;

        private readonly Timer _motionTimer;
        private DateTime _motionStarted;
        private bool _motionActive;
        private bool _layeredStyle;
        private IntPtr _layeredHandle = IntPtr.Zero;
        private Point _restLocation;
        private float _slideFromX;
        private float _slideFromY;
        private float _submenuSlideX;
        private float _submenuSlideY;
        private byte _startAlpha;

        // Set on a root menu by the floating pet so submenus stay clear of it.
        internal Rectangle AvoidBounds { get; set; }
        // Pet bounds used to orient the root menu's open motion toward the pet.
        internal Rectangle OpenAnchor { get; set; }

        internal static bool AnimationsAllowed
        {
            get
            {
                try
                {
                    return NativeMethods.AnimationsEnabled;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        public GlassContextMenuStrip()
        {
            AutoSize = true;
            SyncPalette();
            RenderMode = ToolStripRenderMode.Professional;
            Renderer = new AppMenuRenderer();
            ShowImageMargin = false;
            ShowCheckMargin = false;
            DropShadowEnabled = true;

            _motionTimer = new Timer { Interval = 15 };
            _motionTimer.Tick += delegate { OnMotionTick(); };

            HandleCreated += delegate { NativeMethods.RoundWindow(Handle); };
            Opening += delegate { SyncPalette(); };
            Opened += delegate
            {
                ApplyWindowShape();
                BeginOpenAnimation();
            };
            Closed += delegate
            {
                CompleteOpenAnimation();
                if (OwnerItem == null)
                {
                    AvoidBounds = Rectangle.Empty;
                    OpenAnchor = Rectangle.Empty;
                }
            };
            SizeChanged += delegate { ApplyWindowShape(); };
            ItemAdded += delegate(object sender, ToolStripItemEventArgs e)
            {
                if (e.Item is ToolStripSeparator)
                {
                    e.Item.AutoSize = false;
                    e.Item.Height = 9;
                }
                else if (e.Item is ToolStripMenuItem)
                {
                    e.Item.Padding = new Padding(10, 5, 12, 5);
                }
            };
        }

        protected override Padding DefaultPadding
        {
            get
            {
                return new Padding(ShowCheckMargin ? 33 : 8, 6, 1, 6);
            }
        }

        public void SyncPalette()
        {
            MenuPalette p = AppMenuRenderer.ActivePalette;
            BackColor = p.BgBottom;
            ForeColor = p.Text;
            Invalidate(true);
        }

        internal void ActivateForKeyboard()
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            NativeMethods.ForceForegroundWindow(Handle);
            NativeMethods.SetFocus(Handle);
            try { Focus(); } catch (Exception) { }
        }

        internal void SyncRestLocation(Point location)
        {
            _restLocation = location;
            if (!_motionActive && IsHandleCreated)
            {
                NativeMethods.MoveWindowTo(Handle, _restLocation.X, _restLocation.Y);
            }
        }

        internal void CompleteOpenAnimation()
        {
            if (_motionActive)
            {
                FinishMotion();
            }
        }

        private static float DpiScale(Control control)
        {
            try { return Math.Max(1f, control.DeviceDpi / 96f); } catch (Exception) { return 1f; }
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.25f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static int ClampValue(int value, int min, int max)
        {
            if (max < min)
            {
                return min;
            }
            return value < min ? min : (value > max ? max : value);
        }

        private void BeginOpenAnimation()
        {
            _motionTimer.Stop();
            _motionActive = false;
            bool submenu = OwnerItem != null;
            _restLocation = submenu ? PositionAsSubmenu() : Location;

            if (!AnimationsAllowed)
            {
                SetMenuAlpha(255);
                Location = _restLocation;
                return;
            }

            float slideX;
            float slideY;
            byte startAlpha;
            if (submenu)
            {
                slideX = _submenuSlideX;
                slideY = _submenuSlideY;
                startAlpha = SubmenuStartAlpha;
            }
            else
            {
                slideX = 0f;
                slideY = 4f;
                if (!OpenAnchor.IsEmpty)
                {
                    float ax = OpenAnchor.Left + OpenAnchor.Width / 2f;
                    float ay = OpenAnchor.Top + OpenAnchor.Height / 2f;
                    float mx = _restLocation.X + Width / 2f;
                    float my = _restLocation.Y + Height / 2f;
                    float dx = ax - mx;
                    float dy = ay - my;
                    float len = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (len > 1f)
                    {
                        slideX = dx / len * RootSlidePx;
                        slideY = dy / len * RootSlidePx;
                    }
                    else
                    {
                        slideX = 0f;
                        slideY = 0f;
                    }
                }
                startAlpha = RootStartAlpha;
            }

            if (!EnsureLayered())
            {
                _motionActive = false;
                Location = _restLocation;
                return;
            }

            _slideFromX = slideX;
            _slideFromY = slideY;
            _startAlpha = startAlpha;
            _motionStarted = DateTime.UtcNow;
            _motionActive = true;
            ApplyMotionFrame(0f);
            if (_motionActive)
            {
                _motionTimer.Start();
            }
        }

        private void OnMotionTick()
        {
            if (!_motionActive || IsDisposed || !Visible)
            {
                FinishMotion();
                return;
            }
            double elapsed = (DateTime.UtcNow - _motionStarted).TotalMilliseconds;
            if (elapsed < 0.0)
            {
                elapsed = 0.0;
            }
            float t = (float)Math.Min(1.0, elapsed / OpenMotionMs);
            ApplyMotionFrame(t);
            if (t >= 1f)
            {
                FinishMotion();
            }
        }

        private void ApplyMotionFrame(float t)
        {
            if (IsDisposed)
            {
                return;
            }
            float spring = EaseOutBack(t);
            int dx = (int)Math.Round(_slideFromX * (1f - spring));
            int dy = (int)Math.Round(_slideFromY * (1f - spring));
            Point target = new Point(_restLocation.X + dx, _restLocation.Y + dy);
            if (IsHandleCreated)
            {
                NativeMethods.MoveWindowTo(Handle, target.X, target.Y);
            }
            if (Location != target)
            {
                Location = target;
            }
            float alphaT = 1f - (1f - t) * (1f - t) * (1f - t);
            byte alpha = (byte)Math.Round(_startAlpha + (255 - _startAlpha) * alphaT);
            if (!SetMenuAlpha(alpha))
            {
                // Layering rejected by the OS: stop motion and fall back to a plain
                // opaque menu at its resting position.
                _motionActive = false;
                if (_motionTimer != null)
                {
                    _motionTimer.Stop();
                }
                if (IsHandleCreated)
                {
                    NativeMethods.MoveWindowTo(Handle, _restLocation.X, _restLocation.Y);
                }
                if (Location != _restLocation)
                {
                    Location = _restLocation;
                }
            }
        }

        private void FinishMotion()
        {
            _motionActive = false;
            if (_motionTimer != null)
            {
                _motionTimer.Stop();
            }
            if (IsDisposed)
            {
                return;
            }
            if (IsHandleCreated)
            {
                NativeMethods.MoveWindowTo(Handle, _restLocation.X, _restLocation.Y);
            }
            if (Location != _restLocation)
            {
                Location = _restLocation;
            }
            SetMenuAlpha(255);
        }

        private bool EnsureLayered()
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return false;
            }
            IntPtr handle = Handle;
            if (_layeredHandle != handle)
            {
                _layeredHandle = handle;
                _layeredStyle = false;
            }
            int ex = NativeMethods.GetWindowLong(handle, NativeMethods.GWL_EXSTYLE);
            if ((ex & NativeMethods.WS_EX_LAYERED) == 0)
            {
                NativeMethods.SetWindowLong(handle, NativeMethods.GWL_EXSTYLE, ex | NativeMethods.WS_EX_LAYERED);
                ex = NativeMethods.GetWindowLong(handle, NativeMethods.GWL_EXSTYLE);
                if ((ex & NativeMethods.WS_EX_LAYERED) == 0)
                {
                    _layeredStyle = false;
                    return false;
                }
            }
            _layeredStyle = true;
            return true;
        }

        private bool SetMenuAlpha(byte alpha)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return false;
            }
            if (!_layeredStyle)
            {
                if (alpha == 255)
                {
                    return true;
                }
                if (!EnsureLayered())
                {
                    return false;
                }
            }
            if (!NativeMethods.SetLayeredWindowAttributes(Handle, 0, alpha, NativeMethods.LWA_ALPHA))
            {
                _layeredStyle = false;
                return false;
            }
            return true;
        }

        protected override bool ProcessCmdKey(ref Message m, Keys keyData)
        {
            // Keyboard navigation must never wait for the open motion.
            CompleteOpenAnimation();
            return base.ProcessCmdKey(ref m, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _motionTimer != null)
            {
                _motionTimer.Stop();
                _motionTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        private Point PositionAsSubmenu()
        {
            ToolStripItem owner = OwnerItem;
            ToolStripDropDown parent = owner != null ? owner.Owner as ToolStripDropDown : null;
            if (parent == null || parent.IsDisposed)
            {
                _submenuSlideX = 0f;
                _submenuSlideY = 0f;
                return Location;
            }
            Rectangle parentVisual = VisualScreenBounds(parent);
            Rectangle itemScreen = parent.RectangleToScreen(owner.Bounds);
            Rectangle childClient = RectangleToScreen(ClientRectangle);
            int borderX = childClient.Left - Left;
            int borderY = childClient.Top - Top;
            int w = Math.Max(1, ClientRectangle.Width);
            int h = Math.Max(1, ClientRectangle.Height);

            Rectangle area = Screen.FromRectangle(parentVisual).WorkingArea;
            float dpi = DpiScale(this);
            int pad = Math.Max(2, (int)Math.Round(4f * dpi));
            Rectangle pet = Rectangle.Empty;
            GlassContextMenuStrip root = RootMenuOf(this);
            if (root != null && !root.AvoidBounds.IsEmpty)
            {
                pet = root.AvoidBounds;
            }

            int top = ClampValue(itemScreen.Top, area.Top + pad, area.Bottom - pad - h);
            Rectangle chosen = Rectangle.Empty;
            float slideX = 0f;
            float slideY = 0f;
            bool placed = false;

            // Touch the visual card edge of the parent (1px overlap hides the seam
            // and any shadow padding the window bounds may carry).
            int xRight = parentVisual.Right - 1;
            if (xRight + w <= area.Right - pad)
            {
                Rectangle c = new Rectangle(xRight, top, w, h);
                if (!CoversPet(c, pet, pad))
                {
                    chosen = c;
                    slideX = -SubmenuSlidePx;
                    placed = true;
                }
            }
            if (!placed)
            {
                int xLeft = parentVisual.Left + 1 - w;
                if (xLeft >= area.Left + pad)
                {
                    Rectangle c = new Rectangle(xLeft, top, w, h);
                    if (!CoversPet(c, pet, pad))
                    {
                        chosen = c;
                        slideX = SubmenuSlidePx;
                        placed = true;
                    }
                }
            }
            if (!placed)
            {
                int yBelow = parentVisual.Bottom - 1;
                if (yBelow + h <= area.Bottom - pad)
                {
                    int x = AlignBesidePet(parentVisual.Left, w, area, pet, pad);
                    Rectangle c = new Rectangle(x, yBelow, w, h);
                    if (!CoversPet(c, pet, pad))
                    {
                        chosen = c;
                        slideY = -SubmenuSlidePx;
                        placed = true;
                    }
                }
            }
            if (!placed)
            {
                int yAbove = parentVisual.Top + 1 - h;
                if (yAbove >= area.Top + pad)
                {
                    int x = AlignBesidePet(parentVisual.Left, w, area, pet, pad);
                    Rectangle c = new Rectangle(x, yAbove, w, h);
                    if (!CoversPet(c, pet, pad))
                    {
                        chosen = c;
                        slideY = SubmenuSlidePx;
                        placed = true;
                    }
                }
            }
            if (!placed)
            {
                // Cramped work area: use the roomiest side and clamp on-screen.
                int spaceRight = area.Right - pad - xRight;
                int spaceLeft = (parentVisual.Left + 1) - (area.Left + pad);
                int spaceBelow = area.Bottom - pad - (parentVisual.Bottom - 1);
                int spaceAbove = (parentVisual.Top + 1) - (area.Top + pad);
                int x;
                int y;
                if (spaceRight >= w && spaceRight >= spaceLeft)
                {
                    x = xRight;
                    y = top;
                    slideX = -SubmenuSlidePx;
                }
                else if (spaceLeft >= w)
                {
                    x = parentVisual.Left + 1 - w;
                    y = top;
                    slideX = SubmenuSlidePx;
                }
                else if (spaceBelow >= spaceAbove)
                {
                    x = AlignBesidePet(parentVisual.Left, w, area, pet, pad);
                    y = parentVisual.Bottom - 1;
                    slideY = -SubmenuSlidePx;
                }
                else
                {
                    x = AlignBesidePet(parentVisual.Left, w, area, pet, pad);
                    y = parentVisual.Top + 1 - h;
                    slideY = SubmenuSlidePx;
                }
                x = ClampValue(x, area.Left + pad, area.Right - pad - w);
                y = ClampValue(y, area.Top + pad, area.Bottom - pad - h);
                chosen = new Rectangle(x, y, w, h);
            }

            _submenuSlideX = slideX;
            _submenuSlideY = slideY;
            Point targetLocation = new Point(chosen.X - borderX, chosen.Y - borderY);
            NativeMethods.MoveWindowTo(Handle, targetLocation.X, targetLocation.Y);
            Location = targetLocation;
            return targetLocation;
        }

        private static bool CoversPet(Rectangle candidate, Rectangle pet, int pad)
        {
            if (pet.IsEmpty)
            {
                return false;
            }
            Rectangle inflated = pet;
            inflated.Inflate(pad, pad);
            return candidate.IntersectsWith(inflated);
        }

        private static int AlignBesidePet(int desiredX, int width, Rectangle area, Rectangle pet, int pad)
        {
            int minX = area.Left + pad;
            int maxX = area.Right - pad - width;
            if (maxX < minX)
            {
                return minX;
            }
            int x = ClampValue(desiredX, minX, maxX);
            if (pet.IsEmpty)
            {
                return x;
            }
            if (x + width <= pet.Left - pad || x >= pet.Right + pad)
            {
                return x;
            }
            int rightX = pet.Right + pad;
            if (rightX + width <= maxX)
            {
                return rightX;
            }
            int leftX = pet.Left - pad - width;
            if (leftX >= minX)
            {
                return leftX;
            }
            return x;
        }

        private static Rectangle VisualScreenBounds(Control control)
        {
            try
            {
                Rectangle client = control.RectangleToScreen(control.ClientRectangle);
                if (client.Width > 0 && client.Height > 0)
                {
                    return client;
                }
            }
            catch (Exception) { }
            return control.Bounds;
        }

        private static GlassContextMenuStrip RootMenuOf(GlassContextMenuStrip menu)
        {
            GlassContextMenuStrip current = menu;
            for (int guard = 0; guard < 4 && current != null && current.OwnerItem != null; guard++)
            {
                ToolStripDropDown parent = current.OwnerItem.Owner as ToolStripDropDown;
                GlassContextMenuStrip glassParent = parent as GlassContextMenuStrip;
                if (glassParent == null)
                {
                    break;
                }
                current = glassParent;
            }
            return current;
        }

        internal static void CloseMenuTree(ContextMenuStrip menu)
        {
            if (menu == null || menu.IsDisposed)
            {
                return;
            }
            for (int i = 0; i < menu.Items.Count; i++)
            {
                ToolStripDropDownItem dropDownItem = menu.Items[i] as ToolStripDropDownItem;
                if (dropDownItem != null && dropDownItem.HasDropDownItems && dropDownItem.DropDown != null && dropDownItem.DropDown.Visible)
                {
                    ContextMenuStrip child = dropDownItem.DropDown as ContextMenuStrip;
                    if (child != null)
                    {
                        CloseMenuTree(child);
                    }
                    else
                    {
                        try { dropDownItem.DropDown.Close(); } catch (Exception) { }
                    }
                }
            }
            if (menu.Visible)
            {
                try { menu.Close(ToolStripDropDownCloseReason.AppClicked); } catch (Exception) { }
            }
        }

        private void ApplyWindowShape()
        {
            if (!IsHandleCreated || IsDisposed || Width <= 0 || Height <= 0)
            {
                return;
            }
            NativeMethods.RoundWindow(Handle);
            NativeMethods.RemoveWindowBorder(Handle);
            if (NativeMethods.WindowsBuild < 22000)
            {
                float dpi = DpiScale(this);
                using (GraphicsPath path = Ui.RoundRect(new RectangleF(0f, 0f, Width, Height), CornerRadius * dpi))
                {
                    Region = new Region(path);
                }
            }
            else
            {
                Region = null;
            }
        }
    }
}
