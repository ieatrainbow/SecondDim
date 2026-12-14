using System;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class DarkButton : Control
    {
        const int TextPadding = 8;

        bool hover;
        bool pressed;
        bool focused;

        public bool DrawRefresh;
        public bool DrawInfo;

        public DarkButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Cursor = Cursors.Hand;
            Height = 30;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size text = TextRenderer.MeasureText(Text, Font);
            return new Size(text.Width + Dpi.Scale(this, 30), Dpi.Scale(this, 30));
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
                Focus();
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

        protected override void OnGotFocus(EventArgs e)
        {
            focused = true;
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            focused = false;
            Invalidate();
            base.OnLostFocus(e);
        }

        public void PerformClick()
        {
            if (Enabled) OnClick(EventArgs.Empty);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                PerformClick();
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new ButtonAccessibleObject(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Color fill = (pressed || hover) ? Theme.SurfaceHover : Theme.Surface;
            Color border = (focused && ShowFocusCues)
                ? Theme.Accent
                : (hover || pressed ? Theme.BorderHover : Theme.Border);
            Color text = Enabled ? Theme.Text : Theme.Muted;

            Theme.FillRoundRect(g, rect, Dpi.Scale(this, 7f), fill);
            Theme.StrokeRoundRect(g, rect, Dpi.Scale(this, 6.5f), border);

            if (DrawRefresh)
            {
                DrawRefreshGlyph(g, text);
                return;
            }

            if (DrawInfo)
            {
                DrawInfoGlyph(g, text);
                return;
            }

            Rectangle textRect = Rectangle.Round(rect);
            textRect.Inflate(-Dpi.Scale(this, TextPadding), 0);
            TextRenderer.DrawText(g, Text, Font, textRect, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        void DrawInfoGlyph(Graphics g, Color color)
        {
            float scale = DeviceDpi / 96f;
            float cx = Width / 2f;
            float cy = Height / 2f;

            using (Pen pen = new Pen(color, 1.4f * scale))
            {
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                g.DrawEllipse(pen, cx - 7f * scale, cy - 7f * scale, 14f * scale, 14f * scale);
                g.DrawLine(pen, cx, cy - 1f * scale, cx, cy + 4.5f * scale);
            }

            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillEllipse(brush, cx - 1.1f * scale, cy - 5.2f * scale, 2.2f * scale, 2.2f * scale);
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            // Windows сообщает об изменении подсказок фокуса отдельным сообщением.
            if (m.Msg == 0x0128) Invalidate();
        }

        void DrawRefreshGlyph(Graphics g, Color color)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float scale = DeviceDpi / 96f;
            float cx = Width / 2f;
            float cy = Height / 2f;
            float radius = 6.5f * scale;
            RectangleF arc = new RectangleF(cx - radius, cy - radius, radius * 2, radius * 2);
            using (Pen pen = new Pen(color, 1.6f * scale))
            {
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                g.DrawArc(pen, arc, 30f, 300f);

                double angle = 30.0 * Math.PI / 180.0;
                float x = cx + radius * (float)Math.Cos(angle);
                float y = cy - radius * (float)Math.Sin(angle);
                g.DrawLine(pen, x - 3.6f * scale, y - 0.6f * scale, x, y);
                g.DrawLine(pen, x, y, x - 0.6f * scale, y + 3.6f * scale);
            }
        }
    }

    internal sealed class ButtonAccessibleObject : Control.ControlAccessibleObject
    {
        readonly DarkButton button;

        public ButtonAccessibleObject(DarkButton owner) : base(owner)
        {
            button = owner;
        }

        public override void DoDefaultAction()
        {
            button.PerformClick();
        }
    }
}
