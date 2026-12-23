using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace PhoneInput
{
    internal static class AppIcon
    {
        // White paper-wing glyph used inside the frosted Glass Orb floating ball.
        public static void DrawGlyph(Graphics g, float center, float scale)
        {
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float s = scale * 0.78f;
                g.TranslateTransform(center - 16f * s, center - 16f * s);

                using (GraphicsPath upper = new GraphicsPath())
                {
                    upper.AddBezier(3.4f * s, 14.8f * s, 9.8f * s, 11.2f * s, 18.2f * s, 7.6f * s, 27.6f * s, 5.4f * s);
                    upper.AddBezier(27.6f * s, 5.4f * s, 21.2f * s, 11.2f * s, 15.8f * s, 15.2f * s, 11.4f * s, 18.2f * s);
                    upper.AddBezier(11.4f * s, 18.2f * s, 8.2f * s, 16.9f * s, 5.6f * s, 15.9f * s, 3.4f * s, 14.8f * s);
                    upper.CloseFigure();
                    using (SolidBrush b = new SolidBrush(Color.White)) g.FillPath(b, upper);
                }
                using (GraphicsPath right = new GraphicsPath())
                {
                    right.AddBezier(15.2f * s, 21.6f * s, 19.6f * s, 16.2f * s, 23.6f * s, 11.0f * s, 27.6f * s, 5.4f * s);
                    right.AddBezier(27.6f * s, 5.4f * s, 24.4f * s, 14.6f * s, 21.0f * s, 21.2f * s, 17.8f * s, 26.8f * s);
                    right.AddLine(17.8f * s, 26.8f * s, 15.2f * s, 21.6f * s);
                    right.CloseFigure();
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(225, Color.White))) g.FillPath(b, right);
                }
                using (GraphicsPath crease = new GraphicsPath())
                {
                    crease.AddLine(11.4f * s, 18.2f * s, 27.6f * s, 5.4f * s);
                    crease.AddLine(27.6f * s, 5.4f * s, 15.2f * s, 21.6f * s);
                    crease.AddLine(15.2f * s, 21.6f * s, 11.4f * s, 24.8f * s);
                    crease.CloseFigure();
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(145, Color.White))) g.FillPath(b, crease);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        // Background-free architectural origami "AirType" emblem (no rounded-square box).
        public static Bitmap Render(int size)
        {
            int ss = size < 64 ? 4 : 2;
            int w = size * ss;
            using (Bitmap hi = new Bitmap(w, w, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(hi))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float s = w / 32f;

                    using (GraphicsPath crease = new GraphicsPath())
                    {
                        crease.AddLine(11.4f * s, 18.2f * s, 27.6f * s, 5.4f * s);
                        crease.AddLine(27.6f * s, 5.4f * s, 15.2f * s, 21.6f * s);
                        crease.AddLine(15.2f * s, 21.6f * s, 11.4f * s, 24.8f * s);
                        crease.CloseFigure();
                        using (LinearGradientBrush bCrease = new LinearGradientBrush(
                            new PointF(11f * s, 25f * s), new PointF(27.6f * s, 5.4f * s),
                            Color.FromArgb(255, 16, 44, 122), Color.FromArgb(255, 37, 74, 194)))
                        {
                            g.FillPath(bCrease, crease);
                        }
                    }

                    using (GraphicsPath upper = new GraphicsPath())
                    {
                        upper.AddBezier(3.4f * s, 14.8f * s, 9.8f * s, 11.2f * s, 18.2f * s, 7.6f * s, 27.6f * s, 5.4f * s);
                        upper.AddBezier(27.6f * s, 5.4f * s, 21.2f * s, 11.2f * s, 15.8f * s, 15.2f * s, 11.4f * s, 18.2f * s);
                        upper.AddBezier(11.4f * s, 18.2f * s, 8.2f * s, 16.9f * s, 5.6f * s, 15.9f * s, 3.4f * s, 14.8f * s);
                        upper.CloseFigure();
                        using (LinearGradientBrush bUpper = new LinearGradientBrush(
                            new PointF(3.4f * s, 17f * s), new PointF(27.6f * s, 5.4f * s),
                            Color.FromArgb(255, 0, 113, 227), Color.FromArgb(255, 56, 189, 248)))
                        {
                            g.FillPath(bUpper, upper);
                        }
                    }

                    using (GraphicsPath right = new GraphicsPath())
                    {
                        right.AddBezier(15.2f * s, 21.6f * s, 19.6f * s, 16.2f * s, 23.6f * s, 11.0f * s, 27.6f * s, 5.4f * s);
                        right.AddBezier(27.6f * s, 5.4f * s, 24.4f * s, 14.6f * s, 21.0f * s, 21.2f * s, 17.8f * s, 26.8f * s);
                        right.AddLine(17.8f * s, 26.8f * s, 15.2f * s, 21.6f * s);
                        right.CloseFigure();
                        using (LinearGradientBrush bRight = new LinearGradientBrush(
                            new PointF(15.2f * s, 26.8f * s), new PointF(27.6f * s, 5.4f * s),
                            Color.FromArgb(255, 37, 99, 235), Color.FromArgb(255, 125, 211, 252)))
                        {
                            g.FillPath(bRight, right);
                        }
                    }

                    using (Pen spine = new Pen(Color.FromArgb(135, 255, 255, 255), 0.55f * s))
                    {
                        spine.StartCap = spine.EndCap = LineCap.Round;
                        g.DrawLine(spine, 11.8f * s, 17.9f * s, 26.9f * s, 6.0f * s);
                    }
                }

                Bitmap dst = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (Graphics dg = Graphics.FromImage(dst))
                {
                    dg.Clear(Color.Transparent);
                    dg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    dg.SmoothingMode = SmoothingMode.HighQuality;
                    dg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    dg.DrawImage(hi, 0, 0, size, size);
                }
                return dst;
            }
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
