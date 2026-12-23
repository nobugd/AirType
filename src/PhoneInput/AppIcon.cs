using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace PhoneInput
{
    internal static class AppIcon
    {
        public static void DrawGlyph(Graphics g, float center, float scale)
        {
            float left = center - 9f * scale;
            float radius = 1.5f * scale;
            Ui.FillRounded(g, Color.White, new RectangleF(left, center - 5f * scale, 11f * scale, 3f * scale), radius);
            Ui.FillRounded(g, Color.FromArgb(175, Color.White), new RectangleF(left, center + scale, 11f * scale, 3f * scale), radius);
            Ui.FillRounded(g, Color.White, new RectangleF(center + 6f * scale, center - 8f * scale, 3f * scale, 16f * scale), radius);
        }

        public static Bitmap Render(int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                float s = size / 32f;
                RectangleF body = new RectangleF(0f, 0f, size, size);
                using (GraphicsPath path = Ui.RoundRect(body, 10f * s))
                using (LinearGradientBrush fill = new LinearGradientBrush(body, Theme.BlueTop, Theme.BlueBottom, 65f))
                {
                    g.FillPath(fill, path);
                }
                Ui.StrokeRounded(g, Color.FromArgb(64, Color.White), s,
                    new RectangleF(s / 2f, s / 2f, size - s, size - s), 9.5f * s);
                DrawGlyph(g, size / 2f, s);
            }
            return bmp;
        }

        public static Icon CreateIcon(int size)
        {
            using (Bitmap bmp = Render(size))
            {
                IntPtr handle = bmp.GetHicon();
                try
                {
                    using (Icon borrowed = Icon.FromHandle(handle))
                    {
                        return (Icon)borrowed.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(handle);
                }
            }
        }
    }
}
