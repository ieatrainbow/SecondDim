using System;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class DarkCheckBox : Control
    {
        bool hover;
        bool focused;
        bool isChecked;

        public event EventHandler CheckedChanged;

        public DarkCheckBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            Cursor = Cursors.Hand;
            TabStop = true;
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
            return new Size(text.Width + Dpi.Scale(this, 32), Dpi.Scale(this, 22));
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

            float scale = DeviceDpi / 96f;
            int size = Dpi.Scale(this, 18);
            float y = (Height - size) / 2f;
            RectangleF box = new RectangleF(0.5f, y + 0.5f, size - 1f, size - 1f);

            Color fill = isChecked ? Theme.Accent : Theme.Surface;
            Color border = isChecked ? Theme.Accent : (hover ? Theme.BorderHover : Theme.Border);
            if (focused && !isChecked) border = Theme.BorderHover;

            Theme.FillRoundRect(g, box, Dpi.Scale(this, 5f), fill);
            Theme.StrokeRoundRect(g, box, Dpi.Scale(this, 4.5f), border);

            if (isChecked)
            {
                using (Pen pen = new Pen(Theme.AccentText, 2f * scale))
                {
                    pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    PointF[] points = new PointF[]
                    {
                        new PointF(5f * scale, y + 9.5f * scale),
                        new PointF(8f * scale, y + 12.5f * scale),
                        new PointF(13.5f * scale, y + 6f * scale)
                    };
                    g.DrawLines(pen, points);
                }
            }

            int textLeft = Dpi.Scale(this, 26);
            Rectangle textRect = new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            if (focused && ShowFocusCues)
            {
                Rectangle focus = new Rectangle(textLeft, 1, Math.Max(0, Width - textLeft - 1), Height - 2);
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

    internal sealed class CheckAccessibleObject : Control.ControlAccessibleObject
    {
        readonly Func<bool> read;
        readonly Action toggle;

        public CheckAccessibleObject(Control owner, Func<bool> read, Action toggle)
            : base(owner)
        {
            this.read = read;
            this.toggle = toggle;
        }

        public override AccessibleStates State
        {
            get
            {
                AccessibleStates state = base.State;
                if (read()) state |= AccessibleStates.Checked;
                return state;
            }
        }

        public override void DoDefaultAction()
        {
            toggle();
        }
    }
}
