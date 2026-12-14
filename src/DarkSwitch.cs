using System;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class DarkSwitch : Control
    {
        const int SwitchWidth = 36;
        const int SwitchHeight = 20;
        const int Gap = 10;
        const int ThumbInset = 3;

        bool hover;
        bool focused;
        bool isChecked;

        public event EventHandler CheckedChanged;

        public DarkSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Cursor = Cursors.Hand;
            TabStop = true;
            Height = 30;
            AccessibleRole = AccessibleRole.CheckButton;
        }

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                Invalidate();
                EventHandler handler = CheckedChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size text = TextRenderer.MeasureText(Text, Font);
            return new Size(text.Width + Dpi.Scale(this, Gap) + Dpi.Scale(this, SwitchWidth),
                Dpi.Scale(this, 30));
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            int switchWidth = Dpi.Scale(this, SwitchWidth);
            int switchHeight = Dpi.Scale(this, SwitchHeight);
            int gap = Dpi.Scale(this, Gap);
            int inset = Dpi.Scale(this, ThumbInset);

            Rectangle textRect = new Rectangle(0, 0, Math.Max(0, Width - switchWidth - gap), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            float trackX = Width - switchWidth;
            float trackY = (Height - switchHeight) / 2f;
            RectangleF track = new RectangleF(trackX + 0.5f, trackY + 0.5f, switchWidth - 1f, switchHeight - 1f);
            Color fill = isChecked ? Theme.Accent : Theme.Surface;
            Color border = isChecked ? Theme.Accent : (hover || focused ? Theme.BorderHover : Theme.Border);

            Theme.FillRoundRect(g, track, (switchHeight - 1f) / 2f, fill);
            Theme.StrokeRoundRect(g, track, (switchHeight - 2f) / 2f, border);

            float thumbSize = switchHeight - inset * 2;
            float thumbX = isChecked
                ? trackX + switchWidth - inset - thumbSize
                : trackX + inset;
            float thumbY = trackY + inset;
            Color thumbColor = isChecked ? Theme.AccentText : (hover || focused ? Theme.Text : Theme.Muted);

            using (SolidBrush brush = new SolidBrush(thumbColor))
            {
                g.FillEllipse(brush, thumbX, thumbY, thumbSize, thumbSize);
            }

            if (focused && ShowFocusCues)
            {
                int textWidth = Math.Max(0, Width - switchWidth - gap);
                Rectangle focus = new Rectangle(1, 1, Math.Max(0, textWidth - 1), Height - 3);
                ControlPaint.DrawFocusRectangle(g, focus, Theme.Text, Theme.Background);
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            // Windows сообщает об изменении подсказок фокуса отдельным сообщением.
            if (m.Msg == 0x0128) Invalidate();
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
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Focus();
            Checked = !Checked;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space)
            {
                Checked = !Checked;
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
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

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new CheckAccessibleObject(this,
                delegate { return Checked; },
                delegate { Checked = !Checked; });
        }
    }
}
