using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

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
                using (Bitmap image = p.Render("Segoe UI", 1f, true, screen, anchor, out loc))
                {
                    Expect(loc.X >= screen.Left && loc.Y >= screen.Top && loc.X + image.Width <= screen.Right && loc.Y + image.Height <= screen.Bottom, "inside work area");
                    Rectangle card = new Rectangle(loc.X + 14, loc.Y + 14, image.Width - 28, image.Height - 28);
                    Expect(!card.IntersectsWith(anchor), "does not cover trigger");
                    if (args.Length == 1 && anchor.X == 20) image.Save(args[0], ImageFormat.Png);
                    // Find dark pixels at expected grid centers and white gaps.
                    int unit = (int)Math.Round(194.0 / 53);
                    int left = 14 + (card.Width - 53 * unit) / 2;
                    int top = 14 + 40;
                    for (int y = 0; y < 53; y++) for (int x = 0; x < 53; x++)
                    {
                        Color c = image.GetPixel(left + x * unit + 1, top + y * unit + 1);
                        bool dark = c.R < 80;
                        if (dark != (x == y || (x == 0 && y == 0))) throw new InvalidOperationException("module color");
                    }
                }
            }
            Console.WriteLine("Passed 5 layout and module color checks");
        }
    }
}
