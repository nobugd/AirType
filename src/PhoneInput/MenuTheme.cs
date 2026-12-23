using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PhoneInput
{
    internal sealed class AppColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.MenuGlassBottom; } }
        public override Color MenuBorder { get { return Theme.MenuBorder; } }
        public override Color MenuItemBorder { get { return Theme.MenuHighlight; } }
        public override Color MenuItemSelected { get { return Theme.MenuHighlight; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.MenuHighlight; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.MenuHighlight; } }
        public override Color ImageMarginGradientBegin { get { return Theme.MenuGlassBottom; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.MenuGlassBottom; } }
        public override Color ImageMarginGradientEnd { get { return Theme.MenuGlassBottom; } }
        public override Color SeparatorDark { get { return Theme.MenuSeparator; } }
        public override Color SeparatorLight { get { return Theme.MenuGlassBottom; } }
    }

    internal sealed class AppMenuRenderer : ToolStripProfessionalRenderer
    {
        internal const string DangerTag = "danger";
        private const float MenuRadius = 14f;
        private const float ItemRadius = 8f;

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
            Graphics g = e.Graphics;
            g.Clear(Theme.MenuGlassBottom);
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                // Short corner arcs keep the native window-edge antialiasing on
                // the same neutral hue as the fill instead of a long colored fade.
                RectangleF bounds = new RectangleF(0.5f, 0.5f,
                    Math.Max(1f, e.ToolStrip.Width - 1f), Math.Max(1f, e.ToolStrip.Height - 1f));
                using (GraphicsPath path = Ui.RoundRect(bounds, 11f))
                using (LinearGradientBrush glass = new LinearGradientBrush(
                    new RectangleF(0f, 0f, e.ToolStrip.Width, e.ToolStrip.Height),
                    Theme.MenuGlassTop, Theme.MenuGlassBottom, LinearGradientMode.Vertical))
                {
                    g.FillPath(glass, path);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // The glass surface and border are drawn in OnRenderToolStripBackground.
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled)
            {
                return;
            }
            bool danger = IsDanger(e.Item);
            RectangleF bounds = new RectangleF(5f, 1.5f,
                Math.Max(0f, e.Item.Width - 10f), Math.Max(0f, e.Item.Height - 3f));
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = Ui.RoundRect(bounds, ItemRadius))
                using (SolidBrush brush = new SolidBrush(danger ? Theme.MenuDangerHighlight : Theme.MenuHighlight))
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
            if (!e.Item.Enabled)
            {
                e.TextColor = Theme.MenuTextMuted;
            }
            else if (IsDanger(e.Item))
            {
                e.TextColor = Theme.MenuDanger;
            }
            else
            {
                e.TextColor = Theme.MenuText;
            }
            // ClearType tints glyph edges on dark surfaces; grayscale stays neutral.
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            // ToolStrip's default text rectangle sits against the top edge once
            // image and check margins are removed, so center it on the item.
            Rectangle text = e.TextRectangle;
            Size measured = TextRenderer.MeasureText(e.Graphics, e.Text, e.TextFont, new Size(text.Width, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int top = Math.Max(0, (e.Item.Height - measured.Height) / 2);
            TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont,
                new Rectangle(text.Left, top, text.Width, measured.Height), e.TextColor, flags);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(Theme.MenuSeparator, 1f))
            {
                e.Graphics.DrawLine(pen, 14, y, Math.Max(14, e.Item.Width - 14), y);
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.MenuTextMuted;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            ToolStripMenuItem item = e.Item as ToolStripMenuItem;
            if (item == null || !item.Checked)
            {
                return;
            }
            Graphics g = e.Graphics;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle checkArea = e.ImageRectangle;
                float size = Math.Max(10f, Math.Min(13f, checkArea.Height > 0 ? checkArea.Height * 0.42f : 12f));
                float x = checkArea.Width > 0 ? checkArea.Left + (checkArea.Width - size) / 2f : 8f;
                float y = checkArea.Height > 0 ? checkArea.Top + (checkArea.Height - size) / 2f : e.Item.Height / 2f - size / 2f;
                using (Pen pen = new Pen(Theme.MenuText, 1.7f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(x, y + size * 0.52f),
                        new PointF(x + size * 0.33f, y + size * 0.84f),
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
            BackColor = Theme.MenuGlassBottom;
            ForeColor = Theme.MenuText;
            RenderMode = ToolStripRenderMode.Professional;
            Renderer = new AppMenuRenderer();
            ShowImageMargin = false;
            ShowCheckMargin = false;
            Padding = new Padding(6);
            DropShadowEnabled = true;
            HandleCreated += delegate { NativeMethods.RoundWindow(Handle); };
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
                    e.Item.Padding = new Padding(6, 5, 6, 5);
                }
            };
        }

        private void ApplyWindowShape()
        {
            if (!IsHandleCreated || IsDisposed || Width <= 0 || Height <= 0)
            {
                return;
            }
            NativeMethods.RoundWindow(Handle);
            NativeMethods.RemoveWindowBorder(Handle);
            // Windows 11 rounds top-level popups with DWM anti-aliasing. Keep a
            // continuous rounded region only as the Windows 10 fallback.
            if (Environment.OSVersion.Version.Build < 22000)
            {
                using (GraphicsPath path = Ui.RoundRect(new RectangleF(0f, 0f, Width, Height), CornerRadius))
                {
                    Region = new Region(path);
                }
            }
        }
    }
}
