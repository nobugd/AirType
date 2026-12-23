using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PhoneInput
{
    // Always-on-top frosted-glass floating ball rendered as a per-pixel alpha layered window.
    internal sealed class FloatingBallForm : Form
    {
        private const float LogicalSize = 62f;
        private const float LogicalBall = 44f;
        private const float LogicalMargin = 9f;
        private const float Peek = 12f;
        private const int TuckDelay = 320;
        private const int TuckDuration = 210;
        private const int RevealDuration = 150;
        private const int WsExLayered = 0x00080000;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExNoActivate = 0x08000000;

        private float _scale;
        private readonly Action _openAction;
        private bool _cat;
        private readonly Timer _hoverTimer;
        private readonly Timer _hideTimer;
        private readonly Timer _animTimer;
        private DockStyle _edge;
        private float _tuckProgress;
        private float _animFrom;
        private float _animTo;
        private DateTime _animStarted;
        private int _animDuration;
        private readonly ToolTip _tip;
        private bool _hover;
        private bool _pressed;
        private bool _dragging;
        private Point _dragStartCursor;
        private Point _dragStartLocation;
        private int _status;

        public ContextMenuStrip PopupMenu { get; set; }

        public FloatingBallForm(Action openAction, bool cat)
        {
            _openAction = openAction;
            _cat = cat;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            MaximizeBox = false;
            MinimizeBox = false;
            Text = "轻打悬浮球";
            BackColor = Color.Black;

            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
            {
                _scale = Math.Max(1f, screen.DpiX / 96f);
            }

            ClientSize = new Size((int)Math.Round(LogicalSize * _scale), (int)Math.Round(LogicalSize * _scale));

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
                }
                Render();
            };
            _tip = new ToolTip();
            _tip.InitialDelay = 350;
            _tip.ShowAlways = true;
            _hoverTimer = new Timer();
            _hoverTimer.Interval = 900;
            _hoverTimer.Tick += delegate
            {
                _hoverTimer.Stop();
                if (_hover && Visible)
                {
                    _tip.Show("轻打 · 单击打开窗口，拖动可移动，右键更多", this, 6, Height - 4, 2600);
                }
            };
        }

        public void SetAppearance(bool cat)
        {
            _cat = cat;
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
            _hideTimer.Stop();
            if (_tuckProgress > 0f) AnimateTuck(false);
            Render();
            _hoverTimer.Stop();
            _hoverTimer.Start();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            _hoverTimer.Stop();
            _tip.Hide(this);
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
            if (e.Button == MouseButtons.Right)
            {
                _hover = false;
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
            _pressed = true;
            _dragging = false;
            _dragStartCursor = Cursor.Position;
            _dragStartLocation = Location;
            Capture = true;
            Render();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_pressed)
            {
                return;
            }
            Point cursor = Cursor.Position;
            int dx = cursor.X - _dragStartCursor.X;
            int dy = cursor.Y - _dragStartCursor.Y;
            if (!_dragging && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4))
            {
                _dragging = true;
            }
            if (!_dragging)
            {
                return;
            }
            _edge = DockStyle.None;
            Point target = new Point(_dragStartLocation.X + dx, _dragStartLocation.Y + dy);
            Rectangle area = Screen.FromPoint(cursor).WorkingArea;
            int margin = (int)Math.Round(LogicalMargin * _scale);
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
            _pressed = false;
            _dragging = false;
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
            int margin = (int)Math.Round(LogicalMargin * _scale);
            int left = Left + margin - area.Left;
            int top = Top + margin - area.Top;
            int right = area.Right - Right + margin;
            int bottom = area.Bottom - Bottom + margin;
            int nearest = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
            _edge = DockStyle.None;
            if (nearest > 12f * _scale) return;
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
            _tuckProgress = 0f;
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

            int size = (int)Math.Round(LogicalSize * _scale);
            if (size <= 0)
            {
                return;
            }

            // Downsample premultiplied alpha so translucent edges keep their color.
            const int samples = 4;
            const System.Drawing.Imaging.PixelFormat format = System.Drawing.Imaging.PixelFormat.Format32bppPArgb;
            using (Bitmap surface = new Bitmap(size * samples, size * samples, format))
            using (Bitmap bmp = new Bitmap(size, size, format))
            {
                using (Graphics g = Graphics.FromImage(surface))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    float factor = surface.Width / LogicalSize;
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
                    output.DrawImage(surface, new Rectangle(0, 0, size, size),
                        0, 0, surface.Width, surface.Height, GraphicsUnit.Pixel);
                }
                LayeredWindow.Present(this, bmp);
            }
        }

        private RectangleF VisualBounds()
        {
            // Tight extents of the scaled cat head plus one pixel for its outline.
            // Keeping margins small preserves a full 12px hover strip when docked.
            return _cat
                ? new RectangleF(12f, 13f, 38f, 34f)
                : new RectangleF(LogicalMargin, LogicalMargin, LogicalBall, LogicalBall);
        }

        private void DrawBall(Graphics g)
        {
            if (_cat)
            {
                DrawCat(g);
                return;
            }
            float center = LogicalSize / 2f;
            float radius = LogicalBall / 2f;

            if (_pressed && !_dragging) radius -= 1f;
            for (int i = 7; i > 0; i--)
            {
                Ui.FillCircle(g, Color.FromArgb(11 - i, 24, 63, 124), center, center + 2f, radius + i * .85f);
            }

            RectangleF ball = new RectangleF(center - radius, center - radius, radius * 2f, radius * 2f);
            using (LinearGradientBrush glass = new LinearGradientBrush(ball,
                Color.FromArgb(110, 249, 253, 255), Color.FromArgb(40, 172, 212, 255), 65f))
            using (Pen rim = new Pen(Color.FromArgb(175, Color.White), 1.25f))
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
                if (_hoverTimer != null)
                {
                    _hoverTimer.Dispose();
                }
                if (_tip != null)
                {
                    _tip.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}
