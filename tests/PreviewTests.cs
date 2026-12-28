using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace PhoneInput
{
    internal static class PreviewTests
    {
        private static void Expect(bool value, string label)
        {
            if (!value) throw new InvalidOperationException(label);
        }

        [STAThread]
        public static void Main(string[] args)
        {
            // Alternating cells prevent confusing a black module with the white quiet zone.
            var rows = new List<BitArray>();
            for (int y = 0; y < 53; y++)
            {
                BitArray row = new BitArray(53);
                for (int x = 0; x < 53; x++) row[x] = x == 0 && y == 0 || (x < 53 && y < 53 && (x ^ y) == 0);
                rows.Add(row);
            }
            PairingPreview p = new PairingPreview(rows);
            Rectangle screen = new Rectangle(0, 0, 1920, 1040);
            foreach (Rectangle anchor in new[] { new Rectangle(20, 20, 88, 88), new Rectangle(1800, 300, 88, 88),
                new Rectangle(900, 920, 88, 88), new Rectangle(4, 500, 88, 88), new Rectangle(1730, 0, 88, 88) })
            {
                Point loc;
                int pad;
                using (Bitmap image = p.Render("Segoe UI", 1f, true, screen, anchor, DockStyle.None, out loc, out pad))
                {
                    Expect(loc.X >= screen.Left && loc.Y >= screen.Top && loc.X + image.Width <= screen.Right && loc.Y + image.Height <= screen.Bottom, "inside work area");
                    Rectangle card = Rectangle.Inflate(new Rectangle(loc, image.Size), -pad, -pad);
                    Expect(!card.IntersectsWith(anchor), "does not cover trigger");
                    if (args.Length == 1 && anchor.X == 20) image.Save(args[0], ImageFormat.Png);
                    // Find dark pixels at expected grid centers and white gaps.
                    int unit = (int)Math.Round(194.0 / 53);
                    int left = pad + (card.Width - 53 * unit) / 2;
                    int top = pad + 40;
                    for (int y = 0; y < 53; y++) for (int x = 0; x < 53; x++)
                    {
                        Color c = image.GetPixel(left + x * unit + 1, top + y * unit + 1);
                        bool dark = c.R < 80;
                        if (dark != (x == y || (x == 0 && y == 0))) throw new InvalidOperationException("module color");
                    }
                }
            }
            using (var frame = new Bitmap(134, 106, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(frame))
                using (var shadow = new SolidBrush(Color.FromArgb(32, Color.Black)))
                {
                    g.FillRectangle(shadow, 0, 0, 134, 106);
                    g.FillRectangle(Brushes.White, 46, 60, 42, 34);
                }
                Rectangle head = Ui.VisiblePixels(frame, new Rectangle(Point.Empty, frame.Size), 64);
                Expect(head == new Rectangle(46, 60, 42, 34), "tucked cat without window padding or shadow");
                head.Offset(80, 946);
                Point loc;
                int pad;
                using (Bitmap image = p.Render("Segoe UI", 1, true, screen, head, DockStyle.Bottom, out loc, out pad))
                    Expect(head.Top - (loc.Y + image.Height - pad) == 8, "bottom ear-to-card gap");
            }

            int cases = 0;
            foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
            foreach (DockStyle edge in new[] { DockStyle.Left, DockStyle.Right, DockStyle.Top, DockStyle.Bottom })
            foreach (int position in new[] { 0, 1, 2 })
            {
                var area = new Rectangle(-1920, -340, 1920, 1040);
                bool side = edge == DockStyle.Left || edge == DockStyle.Right;
                var pet = new Rectangle(area.Left, area.Top, 46, 34);
                if (side) pet.Y += (area.Height - pet.Height) * position / 2;
                else pet.X += (area.Width - pet.Width) * position / 2;
                if (edge == DockStyle.Right) pet.X = area.Right - pet.Width;
                if (edge == DockStyle.Bottom) pet.Y = area.Bottom - pet.Height;
                Point loc;
                int pad;
                using (var bmp = p.Render("Segoe UI", dpi, false, area, pet, edge, out loc, out pad))
                {
                    var panel = new Rectangle(loc, bmp.Size);
                    Expect(area.Contains(panel), "full preview inside work area");
                    var card = Rectangle.Inflate(panel, -pad, -pad);
                    int gap = edge == DockStyle.Left ? card.Left - pet.Right :
                        edge == DockStyle.Right ? pet.Left - card.Right :
                        edge == DockStyle.Top ? card.Top - pet.Bottom : pet.Top - card.Bottom;
                    Expect(gap == (int)Math.Ceiling(8 * dpi), "visible card gap on " + edge);
                    cases++;
                }
            }
            Console.WriteLine("Passed 5 original preview checks, 2 visible bounds checks and {0} edge placement cases", cases);
        }
    }
}
