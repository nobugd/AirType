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
        private const int FadeOutMs = 240;

        private readonly Timer _animTimer;
        private readonly string _fontFamily;
        private string _message = string.Empty;
        private bool _isError;
        private bool _appleTheme;
        private float _scale = 1f;
        private DateTime _started;
        private int _holdDuration = HoldMs;
        private Point _anchorPos;
        private Size _anchorSize;
        private float _lastOpacity = -1f;
        private float _lastOffsetY = -999f;
        private Bitmap _cachedBase;
        private int _pad;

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

        public void ShowMessage(Form anchor, string message, bool isError, float scale, int holdMs)
        {
            if (anchor == null || anchor.IsDisposed || string.IsNullOrEmpty(message))
            {
                return;
            }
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
        }

        public void DismissImmediate()
        {
            _animTimer.Stop();
            if (Visible)
            {
                Hide();
            }
        }

        private void RebuildBaseBitmap()
        {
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

            Point anchorCenter = new Point(_anchorPos.X + _anchorSize.Width / 2, _anchorPos.Y + _anchorSize.Height / 2);
            Rectangle area = Screen.FromPoint(anchorCenter).WorkingArea;
            float fixedWidth = padX + dotSize + dotGap + padX + 6f * _scale;
            float maxPillWidth = Math.Max(220f * _scale, Math.Min(520f * _scale, area.Width - 40f * _scale));
            float maxTextWidth = Math.Max(120f * _scale, maxPillWidth - fixedWidth);

            SizeF textSize;
            bool wrapText;
            using (Font font = new Font(_fontFamily, fontSize, FontStyle.Regular, GraphicsUnit.Point))
            using (Bitmap probe = new Bitmap(1, 1))
            using (Graphics pg = Graphics.FromImage(probe))
            {
                pg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                textSize = pg.MeasureString(_message, font, new PointF(0f, 0f), StringFormat.GenericTypographic);
                wrapText = textSize.Width > maxTextWidth;
                if (wrapText)
                {
                    textSize = pg.MeasureString(_message, font, new SizeF(maxTextWidth, 4000f), StringFormat.GenericTypographic);
                }
            }

            float pillW = (float)Math.Ceiling(padX + dotSize + dotGap + textSize.Width + padX + 7f * _scale);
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
                        if (_appleTheme)
                        {
                            using (LinearGradientBrush bg = new LinearGradientBrush(pill,
                                Color.FromArgb(246, 255, 255, 255), Color.FromArgb(242, 246, 247, 250), 90f))
                            {
                                g.FillPath(bg, path);
                            }
                            using (Pen border = new Pen(Color.FromArgb(28, 0, 0, 0), 1f * _scale))
                            {
                                g.DrawPath(border, path);
                            }
                        }
                        else
                        {
                            using (LinearGradientBrush bg = new LinearGradientBrush(pill,
                                Color.FromArgb(240, 28, 42, 62), Color.FromArgb(244, 18, 28, 44), 90f))
                            {
                                g.FillPath(bg, path);
                            }
                            using (Pen border = new Pen(Color.FromArgb(38, 255, 255, 255), 1f * _scale))
                            {
                                g.DrawPath(border, path);
                            }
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
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                    Color dotColor = _isError
                        ? Color.FromArgb(239, 83, 80)
                        : (_appleTheme ? Color.FromArgb(48, 209, 88) : Color.FromArgb(35, 198, 128));
                    float dotCx = (float)Math.Round(pill.X + padX + dotSize / 2f);
                    float dotCy = (float)Math.Round(pill.Y + pill.Height / 2f);
                    Ui.FillCircle(g, Color.FromArgb(45, dotColor), dotCx, dotCy, dotSize * 0.85f);
                    Ui.FillCircle(g, dotColor, dotCx, dotCy, dotSize * 0.5f);

                    Color textColor = _appleTheme ? Color.FromArgb(29, 29, 31) : Color.FromArgb(244, 249, 255);
                    using (Font font = new Font(_fontFamily, fontSize, FontStyle.Regular, GraphicsUnit.Point))
                    using (SolidBrush tb = new SolidBrush(textColor))
                    using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
                    {
                        float textX = (float)Math.Round(pill.X + padX + dotSize + dotGap);
                        float textY = (float)Math.Round(pill.Y + (pill.Height - textSize.Height) / 2f);
                        if (wrapText)
                        {
                            sf.Trimming = StringTrimming.None;
                            g.DrawString(_message, font, tb,
                                new RectangleF(textX, textY, (float)Math.Ceiling(textSize.Width) + 1f, textSize.Height + 2f * _scale),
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
            Rectangle area = Screen.FromPoint(center).WorkingArea;
            int gap = (int)Math.Round(6f * _scale);

            int pillW = Width - _pad * 2;
            int pillH = Height - _pad * 2;

            // Center the pill over the icon and pop it out above it; flip below
            // only when the working area has no room above the anchor.
            int x = center.X - pillW / 2 - _pad;
            x = Math.Max(area.Left + 8 - _pad, Math.Min(x, area.Right - 8 - pillW - _pad));

            int aboveY = _anchorPos.Y - gap - pillH - _pad;
            int belowY = _anchorPos.Y + _anchorSize.Height + gap - _pad;
            int y;
            if (aboveY >= area.Top + 6 - _pad)
            {
                y = aboveY;
            }
            else if (belowY + pillH <= area.Bottom - 6)
            {
                y = belowY;
            }
            else
            {
                int minY = area.Top + 6 - _pad;
                int maxY = area.Bottom - 6 - pillH - _pad;
                y = Math.Max(minY, Math.Min(aboveY, maxY));
            }

            Location = new Point(x, y);
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            if (_cachedBase == null || IsDisposed || !IsHandleCreated)
            {
                _animTimer.Stop();
                return;
            }

            double elapsed = (DateTime.UtcNow - _started).TotalMilliseconds;
            float alpha;
            float offsetY;

            if (elapsed < FadeInMs)
            {
                float t = (float)(elapsed / FadeInMs);
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                alpha = eased;
                offsetY = (1f - eased) * 7f * _scale;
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
                offsetY = -eased * 4f * _scale;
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
