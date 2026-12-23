using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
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
            BgTop = Color.FromArgb(252, 254, 255),
            BgBottom = Color.FromArgb(242, 248, 255),
            Border = Color.FromArgb(206, 222, 242),
            TopSheen = Color.FromArgb(220, 255, 255, 255),
            Text = Color.FromArgb(23, 37, 56),
            TextMuted = Color.FromArgb(128, 146, 168),
            HoverBg = Color.FromArgb(224, 238, 255),
            HoverText = Color.FromArgb(7, 86, 194),
            Separator = Color.FromArgb(224, 234, 246),
            CheckColor = Color.FromArgb(7, 94, 203),
            HoverCheckColor = Color.FromArgb(7, 86, 194),
            DangerText = Color.FromArgb(196, 48, 46),
            DangerHoverBg = Color.FromArgb(253, 232, 232),
            DangerHoverText = Color.FromArgb(176, 32, 30),
            ItemRadius = 8f
        };

        public static readonly MenuPalette Apple = new MenuPalette
        {
            BgTop = Color.FromArgb(255, 255, 255),
            BgBottom = Color.FromArgb(250, 250, 252),
            Border = Color.FromArgb(222, 222, 228),
            TopSheen = Color.FromArgb(240, 255, 255, 255),
            Text = Color.FromArgb(29, 29, 31),
            TextMuted = Color.FromArgb(142, 142, 147),
            HoverBg = Color.FromArgb(0, 113, 227),
            HoverText = Color.White,
            Separator = Color.FromArgb(232, 232, 236),
            CheckColor = Color.FromArgb(29, 29, 31),
            HoverCheckColor = Color.White,
            DangerText = Color.FromArgb(215, 0, 21),
            DangerHoverBg = Color.FromArgb(255, 59, 48),
            DangerHoverText = Color.White,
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
            bool danger = IsDanger(e.Item);
            if (!e.Item.Enabled)
            {
                e.TextColor = p.TextMuted;
            }
            else if (danger)
            {
                e.TextColor = selected ? p.DangerHoverText : p.DangerText;
            }
            else
            {
                e.TextColor = selected ? p.HoverText : p.Text;
            }
            Color backColor = selected ? (danger ? p.DangerHoverBg : p.HoverBg) : p.BgTop;
            Rectangle text = e.TextRectangle;
            Rectangle drawRect = new Rectangle(text.Left, 0, Math.Max(0, text.Width + 2), e.Item.Height);
            TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                TextFormatFlags.PreserveGraphicsClipping;
            // Native GDI ClearType on a light surface is pixel-crisp at every DPI (no GDI+ blur).
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, drawRect, e.TextColor, backColor, flags);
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
                // The arrow Graphics is item-local; center on the full row so the
                // chevron sits exactly midway between the hover pill's top and bottom.
                float cy = e.Item.Height / 2f;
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
                float uiScale = e.ImageRectangle.Width > 0 ? Math.Max(1f, e.ImageRectangle.Width / 16f) : 1f;
                float size = 11f * uiScale;
                // At 100% the menu border is at local x=0 and item text starts at
                // x=36; this puts the tick's center at x=18, exactly midway between
                // the border line and the label. Scale with the check column at high DPI.
                float x = 13.5f * uiScale;
                // ImageRectangle is offset inside the row; center on the full item
                // height so the tick matches the hover pill and text center line.
                float cy = e.Item.Height / 2f;
                float top = cy - size / 2f;
                using (Pen pen = new Pen(selected ? p.HoverCheckColor : p.CheckColor, 1.8f * uiScale))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(x, top + size * 0.52f),
                        new PointF(x + size * 0.34f, top + size * 0.84f),
                        new PointF(x + size, top + size * 0.16f)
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
        private static readonly Timer DismissTimer = new Timer { Interval = 90 };
        private static readonly List<GlassContextMenuStrip> LiveMenus = new List<GlassContextMenuStrip>();
        private static readonly Dictionary<ContextMenuStrip, int> OutsideTicks = new Dictionary<ContextMenuStrip, int>();
        private static readonly HashSet<ContextMenuStrip> EnteredRoots = new HashSet<ContextMenuStrip>();

        static GlassContextMenuStrip()
        {
            DismissTimer.Tick += delegate { CheckAutoDismiss(); };
        }

        private static ContextMenuStrip RootOf(ToolStripDropDown menu)
        {
            ToolStripItem ownerItem = menu.OwnerItem;
            if (ownerItem != null)
            {
                ToolStripDropDown parent = ownerItem.Owner as ToolStripDropDown;
                if (parent != null)
                {
                    ContextMenuStrip parentRoot = RootOf(parent);
                    if (parentRoot != null)
                    {
                        return parentRoot;
                    }
                }
            }
            return menu as ContextMenuStrip;
        }

        private void RegisterDismiss()
        {
            if (!LiveMenus.Contains(this))
            {
                LiveMenus.Add(this);
            }
            ContextMenuStrip root = RootOf(this);
            if (root != null)
            {
                if (OwnerItem == null)
                {
                    EnteredRoots.Remove(root);
                    OutsideTicks[root] = 0;
                }
                if (!DismissTimer.Enabled)
                {
                    DismissTimer.Start();
                }
            }
        }

        private void UnregisterDismiss()
        {
            LiveMenus.Remove(this);
            if (LiveMenus.Count == 0)
            {
                DismissTimer.Stop();
                OutsideTicks.Clear();
                EnteredRoots.Clear();
            }
        }

        private void MarkPointerInside()
        {
            ContextMenuStrip root = RootOf(this);
            if (root != null)
            {
                EnteredRoots.Add(root);
                OutsideTicks[root] = 0;
            }
        }

        private static void CheckAutoDismiss()
        {
            for (int i = LiveMenus.Count - 1; i >= 0; i--)
            {
                if (LiveMenus[i].IsDisposed || !LiveMenus[i].Visible)
                {
                    LiveMenus.RemoveAt(i);
                }
            }
            if (LiveMenus.Count == 0)
            {
                DismissTimer.Stop();
                OutsideTicks.Clear();
                EnteredRoots.Clear();
                return;
            }

            Point cursor = Cursor.Position;
            Dictionary<ContextMenuStrip, bool> roots = new Dictionary<ContextMenuStrip, bool>();
            for (int i = 0; i < LiveMenus.Count; i++)
            {
                ContextMenuStrip root = RootOf(LiveMenus[i]);
                if (root != null && !root.IsDisposed)
                {
                    roots[root] = true;
                }
            }

            List<ContextMenuStrip> toClose = null;
            foreach (ContextMenuStrip root in roots.Keys)
            {
                if (!EnteredRoots.Contains(root))
                {
                    continue;
                }
                bool inside = false;
                for (int i = 0; i < LiveMenus.Count; i++)
                {
                    GlassContextMenuStrip menu = LiveMenus[i];
                    if (!menu.Visible || RootOf(menu) != root)
                    {
                        continue;
                    }
                    Rectangle bounds = menu.Bounds;
                    bounds.Inflate(3, 3);
                    if (bounds.Contains(cursor))
                    {
                        inside = true;
                        break;
                    }
                }
                if (inside)
                {
                    OutsideTicks[root] = 0;
                    continue;
                }

                int ticks;
                OutsideTicks.TryGetValue(root, out ticks);
                ticks++;
                if (ticks >= 3)
                {
                    if (toClose == null)
                    {
                        toClose = new List<ContextMenuStrip>();
                    }
                    toClose.Add(root);
                    OutsideTicks[root] = 0;
                    EnteredRoots.Remove(root);
                }
                else
                {
                    OutsideTicks[root] = ticks;
                }
            }

            if (toClose != null)
            {
                for (int i = 0; i < toClose.Count; i++)
                {
                    CloseMenuTree(toClose[i]);
                }
            }
        }

        internal static void CloseMenuTree(ContextMenuStrip menu)
        {
            if (menu == null || menu.IsDisposed)
            {
                return;
            }
            for (int i = 0; i < menu.Items.Count; i++)
            {
                ToolStripDropDownItem dropDownItem = menu.Items[i] as ToolStripDropDownItem;
                if (dropDownItem != null && dropDownItem.HasDropDownItems && dropDownItem.DropDown != null && dropDownItem.DropDown.Visible)
                {
                    ContextMenuStrip child = dropDownItem.DropDown as ContextMenuStrip;
                    if (child != null)
                    {
                        CloseMenuTree(child);
                    }
                    else
                    {
                        try { dropDownItem.DropDown.Close(); } catch (Exception) { }
                    }
                }
            }
            if (menu.Visible)
            {
                try { menu.Close(ToolStripDropDownCloseReason.AppClicked); } catch (Exception) { }
            }
        }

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
            Opened += delegate { ApplyWindowShape(); RegisterDismiss(); };
            Closed += delegate { UnregisterDismiss(); };
            MouseEnter += delegate { MarkPointerInside(); };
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
