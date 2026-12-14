using System;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Surface; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Theme.SurfaceHover; } }
        public override Color MenuItemSelected { get { return Theme.SurfaceHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.SurfaceHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.SurfaceHover; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Surface; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Surface; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Surface; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Surface; } }
        public override Color CheckBackground { get { return Theme.Surface; } }
        public override Color CheckSelectedBackground { get { return Theme.SurfaceHover; } }
        public override Color CheckPressedBackground { get { return Theme.SurfaceHover; } }
        public override Color ButtonSelectedHighlight { get { return Theme.SurfaceHover; } }
    }

    internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush brush = new SolidBrush(Theme.Surface))
            {
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is ToolStripDropDown)
            {
                using (Pen pen = new Pen(Theme.Border, e.Graphics.DpiX / 96f))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
                }
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Selected || e.Item.Pressed)
            {
                int insetX = Dpi.Scale(e.ToolStrip, 3);
                int insetY = Dpi.Scale(e.ToolStrip, 1);
                Rectangle rect = new Rectangle(insetX, insetY,
                    Math.Max(0, e.Item.Width - insetX * 2), Math.Max(0, e.Item.Height - insetY * 2));
                Theme.FillRoundRect(e.Graphics, rect, Dpi.Scale(e.ToolStrip, 5f), Theme.SurfaceHover);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle bounds = e.ImageRectangle;
            float size = Dpi.Scale(e.ToolStrip, 6f);
            float x = bounds.Left + (bounds.Width - size) / 2f;
            float y = bounds.Top + (bounds.Height - size) / 2f;
            using (SolidBrush brush = new SolidBrush(Theme.Accent))
            {
                e.Graphics.FillEllipse(brush, x, y, size, size);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            int pad = Dpi.Scale(e.ToolStrip, 8);
            using (Pen pen = new Pen(Theme.Border))
            {
                e.Graphics.DrawLine(pen, pad, y, e.Item.Width - pad, y);
            }
        }
    }
}
