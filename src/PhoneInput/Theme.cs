using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PhoneInput
{
    internal static class Theme
    {
        public static readonly Color Backdrop = Color.FromArgb(232, 243, 255);
        public static readonly Color TextPrimary = Color.FromArgb(23, 37, 56);
        public static readonly Color TextTertiary = Color.FromArgb(104, 123, 145);
        public static readonly Color Stroke = Color.FromArgb(218, 228, 241);
        public static readonly Color StrokeStrong = Color.FromArgb(194, 210, 231);
        public static readonly Color Accent = Color.FromArgb(23, 170, 105);
        public static readonly Color Danger = Color.FromArgb(207, 56, 54);
        public static readonly Color BlueTop = Color.FromArgb(82, 191, 255);
        public static readonly Color BlueBottom = Color.FromArgb(16, 84, 204);
        public static readonly Color QrDark = Color.FromArgb(13, 24, 41);
        public static readonly Color QrLight = Color.White;
        public static readonly Color OrbRing = Color.FromArgb(247, 251, 255);
        public static readonly Color MenuGlassTop = Color.FromArgb(38, 44, 54);
        public static readonly Color MenuGlassBottom = Color.FromArgb(25, 30, 39);
        public static readonly Color MenuText = Color.FromArgb(238, 243, 249);
        public static readonly Color MenuTextMuted = Color.FromArgb(137, 149, 166);
        public static readonly Color MenuHighlight = Color.FromArgb(51, 60, 75);
        public static readonly Color MenuBorder = Color.FromArgb(61, 72, 87);
        public static readonly Color MenuSeparator = Color.FromArgb(48, 57, 70);
        public static readonly Color MenuDanger = Color.FromArgb(220, 142, 140);
        public static readonly Color MenuDangerHighlight = Color.FromArgb(75, 54, 60);
    }

    internal static class Ui
    {
        // Return pixel coordinates relative to the source rectangle. Ignore faint shadows.
        internal static Rectangle VisiblePixels(Bitmap bitmap, Rectangle source, byte threshold)
        {
            source.Intersect(new Rectangle(Point.Empty, bitmap.Size));
            if (source.Width <= 0 || source.Height <= 0) return Rectangle.Empty;
            PixelFormat format = bitmap.PixelFormat == PixelFormat.Format32bppPArgb
                ? PixelFormat.Format32bppPArgb : PixelFormat.Format32bppArgb;
            BitmapData data = bitmap.LockBits(source, ImageLockMode.ReadOnly, format);
            try
            {
                int left = source.Width, top = source.Height, right = -1, bottom = -1;
                for (int y = 0; y < source.Height; y++)
                {
                    IntPtr row = IntPtr.Add(data.Scan0, y * data.Stride);
                    for (int x = 0; x < source.Width; x++)
                    {
                        if (Marshal.ReadByte(row, x * 4 + 3) < threshold) continue;
                        left = Math.Min(left, x);
                        top = Math.Min(top, y);
                        right = Math.Max(right, x);
                        bottom = y;
                    }
                }
                return right < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
            }
            finally { bitmap.UnlockBits(data); }
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            return RoundRect(r, radius, radius);
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius, float reachRadius)
        {
            GraphicsPath path = new GraphicsPath();
            if (r.Width <= 0f || r.Height <= 0f)
            {
                return path;
            }

            // Two zero-curvature entries and a constant-radius middle arc.
            // Coefficients and angles match corners.js, including the arc center.
            // reachRadius keeps an inset copy on the same transition profile as
            // the source outer curve instead of scaling its reach with the radius.
            float half = Math.Min(r.Width, r.Height) / 2f;
            float rad = Math.Min(radius, half);
            float source = Math.Max(rad, reachRadius);
            float reach = Math.Max(0f, Math.Min(source * 1.5f, half) - source);
            float a = rad * .04964148f, b = rad * .24007876f;
            float x = rad * .4539905f, y = rad * .89100652f;
            for (int i = 0; i < 4; i++)
            {
                float cx = i < 2 ? r.Right - rad : r.Left + rad;
                float cy = i == 0 || i == 3 ? r.Top + rad : r.Bottom - rad;
                using (GraphicsPath corner = new GraphicsPath())
                using (Matrix transform = new Matrix())
                {
                    corner.AddBezier(-reach, -rad, a, -rad, b, -rad, x, -y);
                    corner.AddArc(-rad, -rad, 2f * rad, 2f * rad, -63f, 36f);
                    corner.AddBezier(y, -x, rad, -b, rad, -a, rad, reach);
                    transform.Translate(cx, cy);
                    transform.Rotate(i * 90f);
                    corner.Transform(transform);
                    path.AddPath(corner, i != 0);
                }
            }
            path.CloseFigure();
            return path;
        }

        public static void FillRounded(Graphics g, Color color, RectangleF rect, float radius)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void StrokeRounded(Graphics g, Color color, float width, RectangleF rect, float radius)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (Pen pen = new Pen(color, width))
            {
                pen.LineJoin = LineJoin.Round;
                g.DrawPath(pen, path);
            }
        }

        public static void FillCircle(Graphics g, Color color, float cx, float cy, float radius)
        {
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillEllipse(brush, cx - radius, cy - radius, radius * 2f, radius * 2f);
            }
        }

    }
}
