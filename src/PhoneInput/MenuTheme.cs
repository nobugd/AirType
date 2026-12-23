using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PhoneInput
{
    internal sealed class MenuPalette
    {
        public Color BgTop;
        public Color BgBottom;
        public Color Border;
        public Color TopSheen;
        public Color Text;
        public Color TextMuted;
        public Color HoverBg;
        public Color HoverText;
        public Color Separator;
        public Color CheckColor;
        public Color HoverCheckColor;
        public Color DangerText;
        public Color DangerHoverBg;
        public Color DangerHoverText;
        public float ItemRadius;

        public static readonly MenuPalette Aurora = new MenuPalette
        {
            BgTop = Color.FromArgb(38, 45, 58),
            BgBottom = Color.FromArgb(23, 29, 40),
            Border = Color.FromArgb(64, 78, 98),
            TopSheen = Color.FromArgb(26, 255, 255, 255),
            Text = Color.FromArgb(238, 243, 249),
            TextMuted = Color.FromArgb(138, 152, 170),
            HoverBg = Color.FromArgb(49, 61, 80),
            HoverText = Color.FromArgb(245, 249, 255),
            Separator = Color.FromArgb(49, 61, 76),
            CheckColor = Color.FromArgb(230, 238, 248),
            HoverCheckColor = Color.FromArgb(255, 255, 255),
            DangerText = Color.FromArgb(218, 142, 140),
            DangerHoverBg = Color.FromArgb(70, 53, 59),
            DangerHoverText = Color.FromArgb(242, 170, 167),
            ItemRadius = 8f
        };

        public static readonly MenuPalette Apple = new MenuPalette
        {
            BgTop = Color.FromArgb(43, 43, 46),
            BgBottom = Color.FromArgb(28, 28, 30),
            Border = Color.FromArgb(72, 72, 78),
            TopSheen = Color.FromArgb(24, 255, 255, 255),
            Text = Color.FromArgb(245, 245, 247),
            TextMuted = Color.FromArgb(152, 152, 159),
            HoverBg = Color.FromArgb(58, 58, 62),
            HoverText = Color.FromArgb(255, 255, 255),
            Separator = Color.FromArgb(54, 54, 58),
            CheckColor = Color.FromArgb(240, 240, 242),
            HoverCheckColor = Color.FromArgb(255, 255, 255),
            DangerText = Color.FromArgb(222, 144, 142),
            DangerHoverBg = Color.FromArgb(70, 49, 53),
            DangerHoverText = Color.FromArgb(245, 170, 168),
            ItemRadius = 6f
        };
    }

    internal sealed class AppColorTable : ProfessionalColorTable
    {
        private static MenuPalette P { get { return AppMenuRenderer.ActivePalette; } }

        public override Color ToolStripDropDownBackground { get { return P.BgBottom; } }
        public override Color MenuBorder { get { return P.Border; } }
        public override Color MenuItemBorder { get { return P.HoverBg; } }
        public override Color MenuItemSelected { get { return P.HoverBg; } }
        public override Color MenuItemSelectedGradientBegin { get { return P.HoverBg; } }
        public override Color MenuItemSelectedGradientEnd { get { return P.HoverBg; } }
        public override Color ImageMarginGradientBegin { get { return P.BgBottom; } }
        public override Color ImageMarginGradientMiddle { get { return P.BgBottom; } }
        public override Color ImageMarginGradientEnd { get { return P.BgBottom; } }
        public override Color SeparatorDark { get { return P.Separator; } }
        public override Color SeparatorLight { get { return P.BgBottom; } }
    }

    internal sealed class AppMenuRenderer : ToolStripProfessionalRenderer
    {
        internal const string DangerTag = "danger";
        private static bool _appleTheme;

        public static bool AppleTheme
        {
            get { return _appleTheme; }
            set { _appleTheme = value; }
        }

        internal static MenuPalette ActivePalette
        {
            get { return _appleTheme ? MenuPalette.Apple : MenuPalette.Aurora; }
        }

        public AppMenuRenderer() : base(new AppColorTable())
        {
            RoundedEdges = false;
        }

        internal static bool IsDanger(ToolStripItem item)
        {
            return item != null && string.Equals(item.Tag as string, DangerTag, StringComparison.Ordinal);
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            MenuPalette p = ActivePalette;
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                RectangleF bounds = new RectangleF(0f, 0f, e.ToolStrip.Width, e.ToolStrip.Height);
                using (LinearGradientBrush glass = new LinearGradientBrush(bounds, p.BgTop, p.BgBottom, 90f))
                {
                    g.FillRectangle(glass, bounds);
                }

                // The Windows 11 popup clip uses an 8px outer radius. Draw a concentric
                // 1px inner stroke (7px radius) so the hairline follows the rounded edge
                // instead of being cut off at the corners.
                float dpi = 1f;
                try { dpi = Math.Max(1f, e.ToolStrip.DeviceDpi / 96f); } catch (Exception) { }
                float inset = 1f * dpi;
                RectangleF borderRect = new RectangleF(inset, inset,
                    Math.Max(0f, bounds.Width - inset * 2f), Math.Max(0f, bounds.Height - inset * 2f));
                using (GraphicsPath borderPath = Ui.RoundRect(borderRect, 8f * dpi, 8f * dpi))
                using (Pen border = new Pen(p.Border, 1f * dpi))
                {
                    border.LineJoin = LineJoin.Round;
                    g.DrawPath(border, borderPath);
                }
                using (Pen sheen = new Pen(p.TopSheen, 1f * dpi))
                {
                    sheen.StartCap = sheen.EndCap = LineCap.Round;
                    float sheenStart = 14f * dpi;
                    g.DrawLine(sheen, sheenStart, 2f * dpi, Math.Max(sheenStart + 6f, bounds.Width - sheenStart), 2f * dpi);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // Surface and hairline border are rendered in OnRenderToolStripBackground.
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled)
            {
                return;
            }
            MenuPalette p = ActivePalette;
            bool danger = IsDanger(e.Item);
            RectangleF bounds = new RectangleF(5f, 1.5f,
                Math.Max(0f, e.Item.Width - 10f), Math.Max(0f, e.Item.Height - 3f));
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = Ui.RoundRect(bounds, p.ItemRadius))
                using (SolidBrush brush = new SolidBrush(danger ? p.DangerHoverBg : p.HoverBg))
                {
                    g.FillPath(brush, path);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            MenuPalette p = ActivePalette;
            bool selected = e.Item.Selected && e.Item.Enabled;
            if (!e.Item.Enabled)
            {
                e.TextColor = p.TextMuted;
            }
            else if (IsDanger(e.Item))
            {
                e.TextColor = selected ? p.DangerHoverText : p.DangerText;
            }
            else
            {
                e.TextColor = selected ? p.HoverText : p.Text;
            }
            Rectangle text = e.TextRectangle;
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            try
            {
                // GDI ClearType produces visible RGB fringes on a dark glass surface.
                // Grayscale GridFit keeps the menu typography clean and Apple-like.
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                using (SolidBrush brush = new SolidBrush(e.TextColor))
                using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
                {
                    sf.FormatFlags |= StringFormatFlags.NoWrap;
                    sf.Trimming = StringTrimming.EllipsisCharacter;
                    sf.Alignment = StringAlignment.Near;
                    sf.LineAlignment = StringAlignment.Center;
                    RectangleF textRect = new RectangleF(text.Left, 0f,
                        Math.Max(0f, text.Width + 2f), e.Item.Height);
                    g.DrawString(e.Text, e.TextFont, brush, textRect, sf);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            MenuPalette p = ActivePalette;
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(p.Separator, 1f))
            {
                e.Graphics.DrawLine(pen, 12, y, Math.Max(12, e.Item.Width - 12), y);
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            if (e.Item == null)
            {
                return;
            }
            MenuPalette p = ActivePalette;
            bool selected = e.Item.Selected && e.Item.Enabled;
            Color color = !e.Item.Enabled ? p.TextMuted : (selected ? p.HoverText : p.TextMuted);
            Rectangle arrow = e.ArrowRectangle;
            if (arrow.Width <= 0 || arrow.Height <= 0)
            {
                return;
            }
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float cx = arrow.Left + arrow.Width * 0.46f;
                float cy = arrow.Top + arrow.Height / 2f;
                float halfHeight = 4.2f;
                float width = 3.6f;
                using (Pen pen = new Pen(color, 1.35f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(cx - width * 0.35f, cy - halfHeight),
                        new PointF(cx + width * 0.55f, cy),
                        new PointF(cx - width * 0.35f, cy + halfHeight)
                    });
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            ToolStripMenuItem item = e.Item as ToolStripMenuItem;
            if (item == null || !item.Checked)
            {
                return;
            }
            MenuPalette p = ActivePalette;
            bool selected = item.Selected && item.Enabled;
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle checkArea = e.ImageRectangle;
                float size = Math.Max(10f, Math.Min(12.5f, checkArea.Height > 0 ? checkArea.Height * 0.40f : 11.5f));
                float x = checkArea.Width > 0 ? checkArea.Left + (checkArea.Width - size) / 2f : 9f;
                float y = checkArea.Height > 0 ? checkArea.Top + (checkArea.Height - size) / 2f : e.Item.Height / 2f - size / 2f;
                using (Pen pen = new Pen(selected ? p.HoverCheckColor : p.CheckColor, 1.8f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(x, y + size * 0.52f),
                        new PointF(x + size * 0.34f, y + size * 0.84f),
                        new PointF(x + size, y + size * 0.16f)
                    });
                }
            }
            finally
            {
                g.Restore(state);
            }
        }
    }

    internal sealed class GlassContextMenuStrip : ContextMenuStrip
    {
        private const float CornerRadius = 11f;

        public GlassContextMenuStrip()
        {
            AutoSize = true;
            SyncPalette();
            RenderMode = ToolStripRenderMode.Professional;
            Renderer = new AppMenuRenderer();
            ShowImageMargin = false;
            ShowCheckMargin = false;
            Padding = new Padding(5);
            DropShadowEnabled = true;
            HandleCreated += delegate { NativeMethods.RoundWindow(Handle); };
            Opening += delegate { SyncPalette(); };
            Opened += delegate { ApplyWindowShape(); };
            SizeChanged += delegate { ApplyWindowShape(); };
            ItemAdded += delegate(object sender, ToolStripItemEventArgs e)
            {
                if (e.Item is ToolStripSeparator)
                {
                    e.Item.AutoSize = false;
                    e.Item.Height = 9;
                }
                else if (e.Item is ToolStripMenuItem)
                {
                    e.Item.Padding = new Padding(9, 6, 11, 6);
                }
            };
        }

        public void SyncPalette()
        {
            MenuPalette p = AppMenuRenderer.ActivePalette;
            BackColor = p.BgBottom;
            ForeColor = p.Text;
            Invalidate(true);
        }

        private void ApplyWindowShape()
        {
            if (!IsHandleCreated || IsDisposed || Width <= 0 || Height <= 0)
            {
                return;
            }
            NativeMethods.RoundWindow(Handle);
            NativeMethods.RemoveWindowBorder(Handle);
            if (NativeMethods.WindowsBuild < 22000)
            {
                using (GraphicsPath path = Ui.RoundRect(new RectangleF(0f, 0f, Width, Height), CornerRadius))
                {
                    Region = new Region(path);
                }
            }
            else
            {
                Region = null;
            }
        }
    }
}
