using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PhoneInput
{
    // Lightweight, click-through layered bubble tooltip anchored beside the floating ball.
    internal sealed class FloatingBubbleForm : Form
    {
        private const int WsExLayered = 0x00080000;
        private const int WsExTransparent = 0x00000020;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExNoActivate = 0x08000000;

        private const int FadeInMs = 180;
        private const int HoldMs = 2400;
        private const int FadeOutMs = 180;

        private readonly Timer _animTimer;
        private readonly string _fontFamily;
        private string _message = string.Empty;
        private bool _isError;
        private bool _appleTheme;
        private float _scale = 1f;
        private bool _qr;
        private PairingPreview _preview;
        private DateTime _started;
        private int _holdDuration = HoldMs;
        private Point _anchorPos;
        private Size _anchorSize;
        private float _lastOpacity = -1f;
        private float _lastOffsetY = -999f;
        private Bitmap _cachedBase;
        private int _pad;
        private IntPtr _previousForeground = IntPtr.Zero;

        public FloatingBubbleForm(string fontFamily)
        {
            _fontFamily = fontFamily;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            MaximizeBox = false;
            MinimizeBox = false;

            _animTimer = new Timer { Interval = 16 };
            _animTimer.Tick += OnAnimTick;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0021) // WM_MOUSEACTIVATE: consume clicks without activating this overlay.
            {
                m.Result = (IntPtr)3; // MA_NOACTIVATE
                return;
            }
            base.WndProc(ref m);
            if (m.Msg == 0x0201 || m.Msg == 0x0204) RestoreForegroundIfStolen();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WsExLayered | WsExTransparent | WsExToolWindow | WsExNoActivate;
                return cp;
            }
        }

        public void SetTheme(bool appleTheme)
        {
            _appleTheme = appleTheme;
        }

        internal bool OwnsWindow(IntPtr handle)
        {
            return handle != IntPtr.Zero && !IsDisposed && IsHandleCreated && Handle == handle;
        }

        private void CapturePreviousForeground()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg != IntPtr.Zero && (!IsHandleCreated || fg != Handle))
            {
                _previousForeground = fg;
            }
            else
            {
                _previousForeground = IntPtr.Zero;
            }
        }

        private void RestoreForegroundIfStolen()
        {
            IntPtr previous = _previousForeground;
            if (previous == IntPtr.Zero || IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (NativeMethods.GetForegroundWindow() == Handle)
            {
                // A click-through tooltip must never keep keyboard focus; hand it back
                // to whatever window owned the foreground before the bubble appeared.
                NativeMethods.ForceForegroundWindow(previous);
            }
        }

        public void ShowMessage(Form anchor, string message, bool isError, float scale, int holdMs)
        {
            if (anchor == null || anchor.IsDisposed || string.IsNullOrEmpty(message))
            {
                return;
            }
            ClickThrough(true);
            CapturePreviousForeground();
            _qr = false;
            _scale = Math.Max(1f, scale);
            _message = message;
            _isError = isError;
            _holdDuration = Math.Max(1200, holdMs);
            _anchorPos = anchor.Location;
            _anchorSize = anchor.Size;

            RebuildBaseBitmap();
            PositionBesideAnchor();

            _started = DateTime.UtcNow;
            _lastOpacity = -1f;
            _lastOffsetY = -999f;
            if (!Visible)
            {
                Show();
            }
            _animTimer.Stop();
            _animTimer.Start();
            OnAnimTick(this, EventArgs.Empty);
            RestoreForegroundIfStolen();
        }

        public bool IsPairing { get { return Visible && _qr && !IsDisposed; } }

        public Rectangle CardBounds
        {
            get { return _cachedBase == null ? Rectangle.Empty : new Rectangle(Left + _pad, Top + _pad, _cachedBase.Width - _pad * 2, _cachedBase.Height - _pad * 2); }
        }

        public void ShowPairing(Form anchor, PairingPreview preview, float scale)
        {
            if (anchor == null || anchor.IsDisposed || preview == null) return;
            CapturePreviousForeground();
            _scale = Math.Max(1f, scale);
            _qr = true;
            _preview = preview;
            _anchorPos = anchor.Location;
            _anchorSize = anchor.Size;
            RebuildBaseBitmap();
            _started = DateTime.UtcNow;
            _lastOpacity = -1f;
            _lastOffsetY = -999f;
            if (!Visible) Show();
            ClickThrough(false);
            _animTimer.Stop();
            _animTimer.Start();
            OnAnimTick(this, EventArgs.Empty);
            RestoreForegroundIfStolen();
        }

        public void DismissImmediate()
        {
            _animTimer.Stop();
            ClickThrough(true);
            _qr = false;
            if (Visible)
            {
                Hide();
            }
        }

        private void ClickThrough(bool enabled)
        {
            if (!IsHandleCreated || IsDisposed) return;
            int style = NativeMethods.GetWindowLong(Handle, -20);
            NativeMethods.SetWindowLong(Handle, -20, enabled ? (style | WsExTransparent) : (style & ~WsExTransparent));
        }

        private void RebuildBaseBitmap()
        {
            if (_qr)
            {
                if (_cachedBase != null) { _cachedBase.Dispose(); _cachedBase = null; }
                Rectangle cardArea = Screen.FromRectangle(new Rectangle(_anchorPos, _anchorSize)).WorkingArea;
                Point location;
                _cachedBase = _preview.Render(_fontFamily, _scale, _appleTheme, cardArea,
                    new Rectangle(_anchorPos, _anchorSize), out location);
                _pad = 0;
                ClientSize = _cachedBase.Size;
                Location = location;
                return;
            }
            if (_cachedBase != null)
            {
                _cachedBase.Dispose();
                _cachedBase = null;
            }

            const int samples = 4;
            float fontSize = 10.5f * _scale;
            _pad = (int)Math.Ceiling(18f * _scale);
            float padX = 14f * _scale;
            float padY = 9f * _scale;
            float dotSize = 7f * _scale;
            float dotGap = 8f * _scale;

            Rectangle anchorRect = new Rectangle(_anchorPos, _anchorSize);
            Rectangle area = Screen.FromRectangle(anchorRect).WorkingArea;
            float fixedWidth = padX + dotSize + dotGap + padX + 7f * _scale;
            float margin = 8f * _scale;
            // Keep the bubble (including its shadow padding) inside the work area.
            float maxPillWidth = Math.Max(160f * _scale,
                Math.Min(520f * _scale, area.Width - margin * 2f - _pad * 2f));
            float maxTextWidth = Math.Max(90f * _scale, maxPillWidth - fixedWidth);

            SizeF textSize;
            bool wrapText;
            using (Font font = new Font(_fontFamily, fontSize, FontStyle.Regular, GraphicsUnit.Point))
            using (Bitmap probe = new Bitmap(1, 1))
            using (Graphics pg = Graphics.FromImage(probe))
            {
                pg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
                {
                    SizeF natural = pg.MeasureString(_message, font, new PointF(0f, 0f), format);
                    wrapText = natural.Width > maxTextWidth + 0.5f || _message.IndexOf('\n') >= 0;
                    if (wrapText)
                    {
                        textSize = pg.MeasureString(_message, font, new SizeF(maxTextWidth, 4000f), format);
                    }
                    else
                    {
                        textSize = natural;
                    }
                }
                if (textSize.Width > maxTextWidth)
                {
                    textSize.Width = maxTextWidth;
                }
            }

            float textWidth = Math.Min(textSize.Width, maxTextWidth);
            float pillW = (float)Math.Ceiling(Math.Min(maxPillWidth,
                padX + dotSize + dotGap + textWidth + padX + 7f * _scale));
            float pillH = (float)Math.Ceiling(Math.Max(36f * _scale, textSize.Height + padY * 2f));
            int bmpW = (int)Math.Ceiling(pillW + _pad * 2f);
            int bmpH = (int)Math.Ceiling(pillH + _pad * 2f);
            ClientSize = new Size(bmpW, bmpH);

            RectangleF pill = new RectangleF(_pad, _pad, pillW, pillH);
            float radius = pillH / 2f;

            // The glass surface and its shadow are supersampled so the pill edge stays smooth at every DPI.
            Bitmap bmp = new Bitmap(bmpW, bmpH, PixelFormat.Format32bppPArgb);
            using (Bitmap surface = new Bitmap(bmpW * samples, bmpH * samples, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(surface))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.ScaleTransform(samples, samples);

                    // Multi-layer shadow (contact + ambient penumbra)
                    Color shadowColor = _appleTheme ? Color.FromArgb(16, 20, 28) : Color.FromArgb(12, 28, 56);
                    for (int i = 7; i >= 1; i--)
                    {
                        float t = i / 7f;
                        float spread = (1f + 11f * (float)Math.Pow(t, 1.85)) * _scale;
                        float dy = (0.8f + 5.5f * (float)Math.Pow(t, 1.6)) * _scale;
                        int alpha = Math.Max(2, (int)Math.Round((i == 1 ? 26 : 16 * Math.Pow(1f - t, 1.35) + 3)));
                        RectangleF sr = new RectangleF(pill.X - spread * 0.35f, pill.Y + dy - spread * 0.2f,
                            pill.Width + spread * 0.7f, pill.Height + spread * 0.4f);
                        using (GraphicsPath sp = Ui.RoundRect(sr, Math.Min(sr.Height / 2f, radius + spread * 0.25f)))
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(alpha, shadowColor)))
                        {
                            g.FillPath(sb, sp);
                        }
                    }

                    using (GraphicsPath path = Ui.RoundRect(pill, radius))
                    {
                        Color topBg = _appleTheme ? Color.FromArgb(250, 255, 255, 255) : Color.FromArgb(248, 252, 254, 255);
                        Color botBg = _appleTheme ? Color.FromArgb(246, 248, 248, 250) : Color.FromArgb(246, 240, 247, 255);
                        Color rimColor = _appleTheme ? Color.FromArgb(30, 0, 0, 0) : Color.FromArgb(52, 74, 128, 196);
                        using (LinearGradientBrush bg = new LinearGradientBrush(pill, topBg, botBg, 90f))
                        {
                            g.FillPath(bg, path);
                        }
                        using (Pen border = new Pen(rimColor, 1f * _scale))
                        {
                            g.DrawPath(border, path);
                        }
                    }
                }

                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(surface, new Rectangle(0, 0, bmpW, bmpH),
                        0, 0, surface.Width, surface.Height, GraphicsUnit.Pixel);

                    // Text and dot are painted at native resolution, snapped to whole pixels for crisp edges.
                    g.CompositingMode = CompositingMode.SourceOver;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                    Color dotColor = _isError
                        ? Color.FromArgb(215, 42, 40)
                        : (_appleTheme ? Color.FromArgb(40, 198, 78) : Color.FromArgb(23, 170, 105));
                    float dotCx = (float)Math.Round(pill.X + padX + dotSize / 2f);
                    float dotCy = (float)Math.Round(pill.Y + pill.Height / 2f);
                    Ui.FillCircle(g, Color.FromArgb(42, dotColor), dotCx, dotCy, dotSize * 0.85f);
                    Ui.FillCircle(g, dotColor, dotCx, dotCy, dotSize * 0.5f);

                    Color textColor = _appleTheme ? Color.FromArgb(29, 29, 31) : Color.FromArgb(23, 37, 56);
                    using (Font font = new Font(_fontFamily, fontSize, FontStyle.Regular, GraphicsUnit.Point))
                    using (SolidBrush tb = new SolidBrush(textColor))
                    using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
                    {
                        float textX = (float)Math.Round(pill.X + padX + dotSize + dotGap);
                        float textY = (float)Math.Round(pill.Y + (pill.Height - textSize.Height) / 2f);
                        if (wrapText)
                        {
                            sf.Trimming = StringTrimming.None;
                            float wrapWidth = Math.Min((float)Math.Ceiling(textSize.Width) + 1f, maxTextWidth);
                            g.DrawString(_message, font, tb,
                                new RectangleF(textX, textY, Math.Max(1f, wrapWidth), textSize.Height + 2f * _scale),
                                sf);
                        }
                        else
                        {
                            sf.FormatFlags |= StringFormatFlags.NoWrap;
                            g.DrawString(_message, font, tb, textX, textY, sf);
                        }
                    }
                }
            }

            _cachedBase = bmp;
        }

        private void PositionBesideAnchor()
        {
            Point center = new Point(_anchorPos.X + _anchorSize.Width / 2, _anchorPos.Y + _anchorSize.Height / 2);
            Rectangle anchorRect = new Rectangle(_anchorPos, _anchorSize);
            Rectangle area = Screen.FromRectangle(anchorRect).WorkingArea;
            int gap = (int)Math.Round(6f * _scale);
            int margin = Math.Max(4, (int)Math.Round(8f * _scale));

            int pillW = Width - _pad * 2;
            int pillH = Height - _pad * 2;

            // Center the pill over the icon and pop it out above it; flip below
            // only when the working area has no room above the anchor.
            int minX = area.Left + margin - _pad;
            int maxX = area.Right - margin - pillW - _pad;
            int x = center.X - pillW / 2 - _pad;
            x = maxX < minX ? minX : Math.Max(minX, Math.Min(x, maxX));

            int aboveY = _anchorPos.Y - gap - pillH - _pad;
            int belowY = _anchorPos.Y + _anchorSize.Height + gap - _pad;
            int minY = area.Top + margin - _pad;
            int maxY = area.Bottom - margin - pillH - _pad;
            int y;
            if (aboveY >= minY)
            {
                y = aboveY;
            }
            else if (belowY <= maxY)
            {
                y = belowY;
            }
            else
            {
                y = aboveY;
            }
            y = maxY < minY ? minY : Math.Max(minY, Math.Min(y, maxY));

            Location = new Point(x, y);
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            if (_cachedBase == null || IsDisposed || !IsHandleCreated)
            {
                _animTimer.Stop();
                return;
            }
            RestoreForegroundIfStolen();

            double elapsed = (DateTime.UtcNow - _started).TotalMilliseconds;
            if (elapsed < 0.0)
            {
                elapsed = 0.0;
            }
            float alpha;
            float offsetY;
            bool reduceMotion = !NativeMethods.AnimationsEnabled;

            if (_qr)
            {
                float t = (float)Math.Min(1.0, elapsed / FadeInMs);
                float eased = 1f - (float)Math.Pow(1f - t, 3);
                PresentWithAlpha(eased, NativeMethods.AnimationsEnabled ? (int)Math.Round((1f - t) * 6f * _scale) : 0);
                if (t >= 1f) _animTimer.Stop();
                return;
            }
            if (elapsed < FadeInMs)
            {
                float t = (float)(elapsed / FadeInMs);
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                // A small overshoot on the rise gives the pill a soft spring settle
                // while the opacity fades cleanly over the same 180 ms.
                const float c1 = 1.25f;
                const float c3 = c1 + 1f;
                float u = t - 1f;
                float rise = 1f + c3 * u * u * u + c1 * u * u;
                alpha = eased;
                offsetY = reduceMotion ? 0f : (1f - rise) * 7f * _scale;
            }
            else if (elapsed < FadeInMs + _holdDuration)
            {
                alpha = 1f;
                offsetY = 0f;
            }
            else if (elapsed < FadeInMs + _holdDuration + FadeOutMs)
            {
                float t = (float)((elapsed - FadeInMs - _holdDuration) / FadeOutMs);
                float eased = t * t;
                alpha = 1f - eased;
                offsetY = reduceMotion ? 0f : -eased * 4f * _scale;
            }
            else
            {
                _animTimer.Stop();
                Hide();
                return;
            }

            if (Math.Abs(alpha - _lastOpacity) < 0.005f && Math.Abs(offsetY - _lastOffsetY) < 0.25f)
            {
                return;
            }
            _lastOpacity = alpha;
            _lastOffsetY = offsetY;

            PresentWithAlpha(alpha, (int)Math.Round(offsetY));
        }

        private void PresentWithAlpha(float opacity, int dy)
        {
            IntPtr screen = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr dc = NativeMethods.CreateCompatibleDC(screen);
            IntPtr image = _cachedBase.GetHbitmap(Color.FromArgb(0));
            IntPtr previous = NativeMethods.SelectObject(dc, image);
            try
            {
                byte alphaByte = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(opacity * 255f)));
                var dst = new NativeMethods.POINT { X = Left, Y = Top + dy };
                var size = new NativeMethods.SIZE { cx = _cachedBase.Width, cy = _cachedBase.Height };
                var src = new NativeMethods.POINT();
                var blend = new NativeMethods.BLENDFUNCTION { SourceConstantAlpha = alphaByte, AlphaFormat = 1 };
                NativeMethods.UpdateLayeredWindow(Handle, screen, ref dst, ref size,
                    dc, ref src, 0, ref blend, 2);
            }
            finally
            {
                NativeMethods.SelectObject(dc, previous);
                NativeMethods.DeleteObject(image);
                NativeMethods.DeleteDC(dc);
                NativeMethods.ReleaseDC(IntPtr.Zero, screen);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_animTimer != null) _animTimer.Dispose();
                if (_cachedBase != null) _cachedBase.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
