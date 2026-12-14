using System;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class DarkSlider : Control
    {
        const int Pad = 11;
        const float ThumbRadius = 7.5f;

        int min;
        int max = 100;
        int val;
        int step = 1;
        bool dragging;
        bool hover;
        bool focused;

        public event EventHandler ValueChanged;

        public DarkSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Font = Theme.Body;
            TabStop = true;
            Height = 26;
            AccessibleRole = AccessibleRole.Slider;
        }

        public int Minimum
        {
            get { return min; }
            set { min = value; if (max < min) max = min; ClampValue(); Invalidate(); }
        }

        public int Maximum
        {
            get { return max; }
            set { max = value; if (min > max) min = max; ClampValue(); Invalidate(); }
        }

        public int SmallChange
        {
            get { return step; }
            set { if (value > 0) step = value; }
        }

        // Квадратичная шкала: удобнее для больших диапазонов (секунды задержки).
        public bool SoftScale;

        // Шаг невидимых якорей при выборе значения мышью. 0 — без привязки.
        public int SnapStep;

        public int Value
        {
            get { return val; }
            set
            {
                int clamped = value;
                if (clamped < min) clamped = min;
                if (clamped > max) clamped = max;
                if (clamped == val) return;
                val = clamped;
                Invalidate();
                EventHandler handler = ValueChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        void ClampValue()
        {
            int clamped = val;
            if (clamped < min) clamped = min;
            if (clamped > max) clamped = max;
            if (clamped != val)
            {
                val = clamped;
                EventHandler handler = ValueChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        float PositionOf(int value)
        {
            float pad = Dpi.Scale(this, Pad);
            if (max <= min) return pad;
            float ratio = (float)(value - min) / (max - min);
            if (SoftScale) ratio = (float)Math.Sqrt(ratio);
            return pad + ratio * (Width - pad * 2);
        }

        int ValueAt(float x)
        {
            float pad = Dpi.Scale(this, Pad);
            float usable = Width - pad * 2;
            if (usable <= 0) return min;
            float ratio = (x - pad) / usable;
            if (ratio < 0f) ratio = 0f;
            if (ratio > 1f) ratio = 1f;
            if (SoftScale) ratio = ratio * ratio;
            int value = min + (int)Math.Round(ratio * (max - min));
            if (SnapStep > 0)
            {
                value = (int)Math.Round((double)value / SnapStep) * SnapStep;
                if (value < min) value = min;
                if (value > max) value = max;
            }
            return value;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            float scale = DeviceDpi / 96f;
            float pad = Dpi.Scale(this, Pad);
            float y = Height / 2f;
            float x1 = pad;
            float x2 = Width - pad;
            float thumbX = PositionOf(val);

            using (Pen track = new Pen(Theme.Border, 4f * scale))
            {
                track.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                track.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                g.DrawLine(track, x1, y, x2, y);
            }

            if (thumbX > x1)
            {
                using (Pen filled = new Pen(Theme.Accent, 4f * scale))
                {
                    filled.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    filled.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    g.DrawLine(filled, x1, y, thumbX, y);
                }
            }

            float radius = Dpi.Scale(this, ThumbRadius) + (hover || dragging ? scale : 0f);
            RectangleF thumb = new RectangleF(thumbX - radius, y - radius, radius * 2, radius * 2);
            using (SolidBrush brush = new SolidBrush(Theme.Accent))
            {
                g.FillEllipse(brush, thumb);
            }
            using (Pen ring = new Pen(dragging || focused ? Theme.Text : Theme.AccentPressed, 1.4f * scale))
            {
                g.DrawEllipse(ring, thumb);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                float thumbX = PositionOf(val);
                if (Math.Abs(e.X - thumbX) > Dpi.Scale(this, ThumbRadius) + Dpi.Scale(this, 3))
                {
                    Value = ValueAt(e.X);
                }
                dragging = true;
                Capture = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging)
            {
                Value = ValueAt(e.X);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragging)
            {
                dragging = false;
                Capture = false;
                Value = ValueAt(e.X);
                Invalidate();
            }
            base.OnMouseUp(e);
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
            return new ValueAccessibleObject(this,
                delegate { return Value.ToString(); },
                delegate(string text)
                {
                    int parsed;
                    if (int.TryParse(text, out parsed)) Value = parsed;
                });
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Value = val + (e.Delta > 0 ? step : -step);
            base.OnMouseWheel(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Left:
                case Keys.Down:
                    Value = val - step;
                    e.Handled = true;
                    break;
                case Keys.Right:
                case Keys.Up:
                    Value = val + step;
                    e.Handled = true;
                    break;
                case Keys.Home:
                    Value = min;
                    e.Handled = true;
                    break;
                case Keys.End:
                    Value = max;
                    e.Handled = true;
                    break;
            }
            base.OnKeyDown(e);
        }
    }

    internal sealed class ValueAccessibleObject : Control.ControlAccessibleObject
    {
        readonly Func<string> read;
        readonly Action<string> write;

        public ValueAccessibleObject(Control owner, Func<string> read, Action<string> write)
            : base(owner)
        {
            this.read = read;
            this.write = write;
        }

        public override string Value
        {
            get { return read(); }
            set { if (write != null) write(value); }
        }
    }
}
