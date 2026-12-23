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

        public void Draw(Form host, float scale)
        {
            // The inner glass starts 16 DIP in and has radius 26, sharing all four centers.
            float radius = (16f + 26f) * scale;
            _margin = (int)Math.Ceiling(24 * scale);
            Follow(host);
            RectangleF box = new RectangleF(_margin, _margin, host.Width, host.Height);
            using (Bitmap bitmap = new Bitmap(host.Width + 2 * _margin, host.Height + 2 * _margin, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                using (GraphicsPath edge = Ui.RoundRect(box, radius))
                {
                    g.TranslateTransform(0, 5f * scale);
                    for (int i = 18; i > 0; i--)
                    {
                        using (Pen shadow = new Pen(Color.FromArgb(2 + (18 - i) / 4, 14, 37, 73), 2 * i * scale))
                            g.DrawPath(shadow, edge);
                    }
                    g.ResetTransform();
                    using (LinearGradientBrush rim = new LinearGradientBrush(box, Color.FromArgb(250, 253, 255),
                        Color.FromArgb(201, 222, 247), 65f))
                        g.FillPath(rim, edge);
                }
                // Keep at least two physical pixels of overlap on either side of
                // the binary HWND cut. Otherwise subpixel rounding exposes wallpaper.
                const float band = 4f;
                box.Inflate(-band, -band);
                g.CompositingMode = CompositingMode.SourceCopy;
                using (GraphicsPath hole = Ui.RoundRect(box, radius - band))
                    g.FillPath(Brushes.Transparent, hole);
                LayeredWindow.Present(this, bitmap);
            }
            const float inset = 2f;
            using (GraphicsPath clip = Ui.RoundRect(new RectangleF(inset, inset, host.Width - 2 * inset, host.Height - 2 * inset), radius - inset))
                host.Region = new Region(clip);
        }
    }
}
