using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PhoneInput
{
    // Keep the main window's exact module grid, including QRCoder's quiet zone.
    // QRCodeData is disposed as soon as the main image has been generated.
    internal sealed class PairingPreview
    {
        private readonly BitArray[] _rows;

        public PairingPreview(IList<BitArray> matrix)
        {
            _rows = new BitArray[matrix.Count];
            for (int i = 0; i < matrix.Count; i++) _rows[i] = new BitArray(matrix[i]);
        }

        // Position the white card relative to the visible pet, not the layered HWND.
        internal static Point Place(Rectangle area, Rectangle anchor, Size size, int gap, DockStyle edge)
        {
            int x = anchor.Left + (anchor.Width - size.Width) / 2;
            int y = anchor.Top + (anchor.Height - size.Height) / 2;
            int above = anchor.Top - gap - size.Height;
            int below = anchor.Bottom + gap;
            int left = anchor.Left - gap - size.Width;
            int right = anchor.Right + gap;
            if (edge == DockStyle.Left && right + size.Width <= area.Right) x = right;
            else if (edge == DockStyle.Right && left >= area.Left) x = left;
            else if (edge == DockStyle.Top && below + size.Height <= area.Bottom) y = below;
            else if (above >= area.Top) y = above;
            else if (below + size.Height <= area.Bottom) y = below;
            else x = area.Right - anchor.Right > anchor.Left - area.Left ? right : left;

            return new Point(Math.Max(area.Left, Math.Min(area.Right - size.Width, x)),
                Math.Max(area.Top, Math.Min(area.Bottom - size.Height, y)));
        }

        public Bitmap Render(string family, float dpi, bool apple, Rectangle area, Rectangle anchor,
            DockStyle edge, out Point location, out int pad)
        {
            float scale = Math.Min(dpi, Math.Min(area.Width / 260f, area.Height / 318f));
            int gap = (int)Math.Ceiling(8 * scale);
            // Keep the shadow inside the gap so it cannot intercept a click on the cat.
            pad = gap;
            int unit = Math.Max(1, (int)Math.Round(194 * scale / _rows.Length));
            int side = unit * _rows.Length;
            int width = Math.Max(side + gap, (int)Math.Round(216 * scale));
            int header = (int)Math.Round(40 * scale);
            int footer = (int)Math.Round(34 * scale);
            Rectangle card = new Rectangle(pad, pad, width, header + side + footer);
            Rectangle safeArea = Rectangle.Inflate(area, -pad, -pad);
            location = Place(safeArea, anchor, card.Size, gap, edge);
            location.Offset(-pad, -pad);
            Bitmap result = new Bitmap(card.Width + 2 * pad, card.Height + 2 * pad, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(result))
            using (Font title = new Font(family, 15 * scale, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font hint = new Font(family, 12 * scale, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush ink = new SolidBrush(Theme.QrDark))
            using (SolidBrush muted = new SolidBrush(Color.FromArgb(83, 96, 115)))
            using (StringFormat center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                for (int i = 6; i > 0; i--)
                {
                    RectangleF shadow = card;
                    shadow.Inflate(i * scale, i * scale);
                    shadow.Offset(0, 2 * scale);
                    Ui.FillRounded(g, Color.FromArgb(16 - 2 * i, 14, 32, 60), shadow, (18 + i) * scale);
                }
                Ui.FillRounded(g, Color.White, card, 18 * scale);
                Ui.StrokeRounded(g, apple ? Theme.Stroke : Theme.StrokeStrong, scale, card, 18 * scale);
                g.DrawString("手机扫码连接", title, ink, new Rectangle(pad, pad, width, header), center);
                g.DrawString("手机与电脑需在同一局域网", hint, muted,
                    new Rectangle(pad, card.Bottom - footer, width, footer), center);
                // Integer pixel modules on opaque white: no image resizing or interpolation.
                g.SmoothingMode = SmoothingMode.None;
                int left = pad + (width - side) / 2;
                for (int y = 0; y < _rows.Length; y++)
                    for (int x = 0; x < _rows.Length; x++)
                        if (_rows[y][x]) g.FillRectangle(ink, left + unit * x, pad + header + unit * y, unit, unit);
            }
            return result;
        }
    }
}
