using System;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class DarkButton : Control
    {
        bool hover;
        bool pressed;

        public bool Primary;
        public bool DrawRefresh;

        public DarkButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Cursor = Cursors.Hand;
            Height = 30;
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size text = TextRenderer.MeasureText(Text, Font);
            return new Size(text.Width + 30, 30);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                pressed = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Color fill;
            Color border;
            Color text;

            if (Primary)
            {
                fill = pressed ? Theme.AccentPressed : Theme.Accent;
                border = fill;
                text = Theme.AccentText;
                if (!Enabled) { fill = Theme.Surface; border = Theme.Border; text = Theme.Muted; }
            }
            else
            {
                fill = pressed ? Theme.SurfaceHover : (hover ? Theme.SurfaceHover : Theme.Surface);
                border = hover || pressed ? Theme.BorderHover : Theme.Border;
                text = Enabled ? Theme.Text : Theme.Muted;
            }

            Theme.FillRoundRect(g, rect, 7f, fill);
            if (!Primary) Theme.StrokeRoundRect(g, rect, 6.5f, border);

            if (DrawRefresh)
            {
                DrawRefreshGlyph(g, text);
                return;
            }

            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(rect), text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        void DrawRefreshGlyph(Graphics g, Color color)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float cx = Width / 2f;
            float cy = Height / 2f;
            float radius = 6.5f;
            RectangleF arc = new RectangleF(cx - radius, cy - radius, radius * 2, radius * 2);
            using (Pen pen = new Pen(color, 1.6f))
            {
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                g.DrawArc(pen, arc, 30f, 300f);

                double angle = 30.0 * Math.PI / 180.0;
                float x = cx + radius * (float)Math.Cos(angle);
                float y = cy - radius * (float)Math.Sin(angle);
                g.DrawLine(pen, x - 3.6f, y - 0.6f, x, y);
                g.DrawLine(pen, x, y, x - 0.6f, y + 3.6f);
            }
        }
    }
}
