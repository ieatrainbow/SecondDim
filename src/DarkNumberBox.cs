using System;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class DarkNumberBox : Control
    {
        const int ChevronWidth = 20;

        readonly TextBox box = new TextBox();
        int minimum;
        int maximum = 100;
        int increment = 1;
        int val;
        bool hoverUp;
        bool hoverDown;
        bool suppressText;

        public event EventHandler ValueChanged;

        public DarkNumberBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 30;

            box.BorderStyle = BorderStyle.None;
            box.BackColor = Theme.Surface;
            box.ForeColor = Theme.Text;
            box.Font = Theme.Body;
            box.TextAlign = HorizontalAlignment.Left;
            box.KeyDown += BoxKeyDown;
            box.LostFocus += BoxLostFocus;
            box.TextChanged += delegate { if (!suppressText) Invalidate(); };
            Controls.Add(box);
        }

        public int Minimum
        {
            get { return minimum; }
            set { minimum = value; if (maximum < minimum) maximum = minimum; Value = val; }
        }

        public int Maximum
        {
            get { return maximum; }
            set { maximum = value; if (minimum > maximum) minimum = maximum; Value = val; }
        }

        public int Increment
        {
            get { return increment; }
            set { if (value > 0) increment = value; }
        }

        public int Value
        {
            get { return val; }
            set
            {
                int clamped = Clamp(value);
                bool changed = clamped != val;
                val = clamped;
                ShowValue();
                if (changed)
                {
                    EventHandler handler = ValueChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
        }

        int Clamp(int value)
        {
            if (value < minimum) return minimum;
            if (value > maximum) return maximum;
            return value;
        }

        void ShowValue()
        {
            suppressText = true;
            try
            {
                box.Text = val.ToString();
            }
            finally
            {
                suppressText = false;
            }
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int left = 10;
            int width = Width - left - ChevronWidth;
            int height = box.PreferredHeight;
            box.Bounds = new Rectangle(left, (Height - height) / 2 - 1, Math.Max(12, width), height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Color border = (hoverUp || hoverDown || box.Focused) ? Theme.BorderHover : Theme.Border;
            Theme.DrawField(g, rect, Theme.Surface, border);

            float cx = Width - ChevronWidth / 2f;
            float cy = Height / 2f;
            DrawChevron(g, cx, cy - 5f, true, hoverUp);
            DrawChevron(g, cx, cy + 5f, false, hoverDown);
        }

        static void DrawChevron(Graphics g, float cx, float cy, bool up, bool highlighted)
        {
            Color color = highlighted ? Theme.Text : Theme.Muted;
            using (Pen pen = new Pen(color, 1.6f))
            {
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                if (up)
                {
                    g.DrawLines(pen, new PointF[] { new PointF(cx - 3.5f, cy + 2f), new PointF(cx, cy - 1.5f), new PointF(cx + 3.5f, cy + 2f) });
                }
                else
                {
                    g.DrawLines(pen, new PointF[] { new PointF(cx - 3.5f, cy - 2f), new PointF(cx, cy + 1.5f), new PointF(cx + 3.5f, cy - 2f) });
                }
            }
        }

        bool InChevronArea(int x)
        {
            return x >= Width - ChevronWidth;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool up = InChevronArea(e.X) && e.Y < Height / 2;
            bool down = InChevronArea(e.X) && e.Y >= Height / 2;
            if (up != hoverUp || down != hoverDown)
            {
                hoverUp = up;
                hoverDown = down;
                Cursor = InChevronArea(e.X) ? Cursors.Hand : Cursors.IBeam;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hoverUp = false;
            hoverDown = false;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && InChevronArea(e.X))
            {
                Step(e.Y < Height / 2 ? +1 : -1);
            }
            else
            {
                box.Focus();
                box.SelectAll();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (box.Focused) Step(e.Delta > 0 ? +1 : -1);
            base.OnMouseWheel(e);
        }

        void Step(int direction)
        {
            Value = val + direction * increment;
            box.Focus();
            box.SelectAll();
        }

        void Commit()
        {
            int parsed;
            if (int.TryParse(box.Text.Trim(), out parsed))
            {
                Value = parsed;
                ShowValue();
            }
            else
            {
                ShowValue();
            }
        }

        void BoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                Commit();
                box.SelectAll();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                ShowValue();
                box.SelectAll();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Up)
            {
                Step(+1);
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Down)
            {
                Step(-1);
                e.SuppressKeyPress = true;
            }
        }

        void BoxLostFocus(object sender, EventArgs e)
        {
            Commit();
        }
    }
}
