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
            return new Size(text.Width + Gap + SwitchWidth, 30);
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

            Rectangle textRect = new Rectangle(0, 0, Width - SwitchWidth - Gap, Height);
            TextRenderer.DrawText(g, Text, Font, textRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            float trackX = Width - SwitchWidth;
            float trackY = (Height - SwitchHeight) / 2f;
            RectangleF track = new RectangleF(trackX + 0.5f, trackY + 0.5f, SwitchWidth - 1f, SwitchHeight - 1f);
            Color fill = isChecked ? Theme.Accent : Theme.Surface;
            Color border = isChecked ? Theme.Accent : (hover || focused ? Theme.BorderHover : Theme.Border);

            Theme.FillRoundRect(g, track, (SwitchHeight - 1f) / 2f, fill);
            Theme.StrokeRoundRect(g, track, (SwitchHeight - 2f) / 2f, border);

            float thumbSize = SwitchHeight - ThumbInset * 2;
            float thumbX = isChecked
                ? trackX + SwitchWidth - ThumbInset - thumbSize
                : trackX + ThumbInset;
            float thumbY = trackY + ThumbInset;
            Color thumbColor = isChecked ? Theme.AccentText : (hover || focused ? Theme.Text : Theme.Muted);

            using (SolidBrush brush = new SolidBrush(thumbColor))
            {
                g.FillEllipse(brush, thumbX, thumbY, thumbSize, thumbSize);
            }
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
    }
}
