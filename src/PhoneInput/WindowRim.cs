using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace PhoneInput
{
    internal static class LayeredWindow
    {
        public static void Present(Form form, Bitmap bitmap)
        {
            IntPtr screen = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr dc = NativeMethods.CreateCompatibleDC(screen);
            IntPtr image = bitmap.GetHbitmap(Color.FromArgb(0));
            IntPtr previous = NativeMethods.SelectObject(dc, image);
            try
            {
                var dst = new NativeMethods.POINT { X = form.Left, Y = form.Top };
                var size = new NativeMethods.SIZE { cx = bitmap.Width, cy = bitmap.Height };
                var src = new NativeMethods.POINT();
                var blend = new NativeMethods.BLENDFUNCTION { SourceConstantAlpha = 255, AlphaFormat = 1 };
                if (!NativeMethods.UpdateLayeredWindow(form.Handle, screen, ref dst, ref size,
                    dc, ref src, 0, ref blend, 2))
                {
                    throw new System.ComponentModel.Win32Exception();
                }
            }
            finally
            {
                NativeMethods.SelectObject(dc, previous);
                NativeMethods.DeleteObject(image);
                NativeMethods.DeleteDC(dc);
                NativeMethods.ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }

    // The WebView remains an ordinary HWND. Only its perimeter needs per-pixel alpha.
    internal sealed class WindowRim : Form
    {
        private int _margin;

        public WindowRim()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                const int Layered = 0x80000, Transparent = 0x20, NoActivate = 0x8000000, ToolWindow = 0x80;
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Layered | Transparent | NoActivate | ToolWindow;
                return cp;
            }
        }

        public void Follow(Form host)
        {
            Location = new Point(host.Left - _margin, host.Top - _margin);
        }

        private bool _appleTheme;

        public void SetTheme(bool appleTheme)
        {
            _appleTheme = appleTheme;
        }

        public void Draw(Form host, float scale)
        {
            // One continuous rounded surface unified across both themes.
            const float outerRadius = 36f;
            float radius = outerRadius * scale;
            _margin = (int)Math.Ceiling(28f * scale);
            Follow(host);
            int width = host.Width + 2 * _margin;
            int height = host.Height + 2 * _margin;
            const int samples = 4;
            using (Bitmap surface = new Bitmap(width * samples, height * samples, PixelFormat.Format32bppPArgb))
            using (Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(surface))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    RectangleF box = new RectangleF(_margin, _margin, host.Width, host.Height);
                    using (Matrix normalTransform = new Matrix(samples, 0f, 0f, samples, 0f, 0f))
                    using (GraphicsPath edge = Ui.RoundRect(box, radius))
                    {
                        // Physically-inspired multi-layer shadow:
                        // contact umbra + exponential ambient penumbra with tinted slate/charcoal.
                        Color shadowRgb = _appleTheme ? Color.FromArgb(18, 22, 28) : Color.FromArgb(16, 40, 78);
                        float maxSpread = (_appleTheme ? 22f : 24f) * scale;
                        float maxOffsetY = (_appleTheme ? 9f : 7f) * scale;
                        const int layers = 14;
                        for (int i = layers; i >= 1; i--)
                        {
                            float t = (float)i / layers;
                            float penWidth = (1.5f + maxSpread * (float)Math.Pow(t, 1.85)) * 2f;
                            float offsetY = (0.8f + maxOffsetY * (float)Math.Pow(t, 1.65)) * samples;
                            // Contact layer (i=1) stays crisp; outer layers decay smoothly.
                            double alphaWeight = i == 1 ? 1.0 : Math.Pow(1.0 - t, 1.45) * 0.85 + 0.12;
                            int alpha = Math.Max(1, Math.Min(36, (int)Math.Round((_appleTheme ? 15.0 : 14.0) * alphaWeight)));
                            using (Matrix layerTransform = new Matrix(samples, 0f, 0f, samples, 0f, offsetY))
                            using (Pen shadow = new Pen(Color.FromArgb(alpha, shadowRgb), penWidth))
                            {
                                shadow.LineJoin = LineJoin.Round;
                                g.Transform = layerTransform;
                                g.DrawPath(shadow, edge);
                            }
                        }

                        g.Transform = normalTransform;
                        Color rimTop = _appleTheme ? Color.FromArgb(252, 252, 254) : Color.FromArgb(248, 252, 255);
                        Color rimBottom = _appleTheme ? Color.FromArgb(232, 233, 238) : Color.FromArgb(227, 237, 249);
                        using (LinearGradientBrush rim = new LinearGradientBrush(box, rimTop, rimBottom, 65f))
                        {
                            g.FillPath(rim, edge);
                        }
                        if (_appleTheme)
                        {
                            using (Pen hairline = new Pen(Color.FromArgb(28, 0, 0, 0), 1f * scale))
                            {
                                g.DrawPath(hairline, edge);
                            }
                        }
                    }
                    // Hide the binary HWND region cut beneath the antialiased rim.
                    float band = 4f * scale;
                    box.Inflate(-band, -band);
                    g.CompositingMode = CompositingMode.SourceCopy;
                    using (GraphicsPath hole = Ui.RoundRect(box, radius - band, radius))
                        g.FillPath(Brushes.Transparent, hole);
                }
                using (Graphics output = Graphics.FromImage(bitmap))
                {
                    output.PixelOffsetMode = PixelOffsetMode.Half;
                    output.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    output.CompositingMode = CompositingMode.SourceCopy;
                    output.DrawImage(surface, new Rectangle(0, 0, width, height),
                        0, 0, surface.Width, surface.Height, GraphicsUnit.Pixel);
                }
                LayeredWindow.Present(this, bitmap);
            }
            float inset = 2f * scale;
            using (GraphicsPath clip = Ui.RoundRect(new RectangleF(inset, inset, host.Width - 2 * inset, host.Height - 2 * inset), radius - inset, radius))
            {
                Region old = host.Region;
                host.Region = new Region(clip);
                if (old != null) old.Dispose();
            }
        }
    }
}
