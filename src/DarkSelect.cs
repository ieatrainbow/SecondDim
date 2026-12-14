using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class DarkSelect : Control
    {
        readonly ToolStripDropDown drop = new ToolStripDropDown();
        readonly List<string> items = new List<string>();
        int selected = -1;
        bool hover;
        bool opened;
        bool focused;
        bool closeRequested;
        // Один клик не должен одновременно закрывать и снова открывать список.
        int suppressOpenUntil;

        public event EventHandler SelectionChanged;

        public DarkSelect()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Font = Theme.Body;
            Height = 30;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.ComboBox;

            drop.AutoSize = true;
            drop.Padding = new Padding(4);
            drop.Font = Theme.Body;
            drop.Renderer = new DarkMenuRenderer();
            drop.Closed += DropClosed;
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                if (value < -1) value = -1;
                if (value >= items.Count) value = items.Count - 1;
                bool changed = selected != value;
                selected = value;
                Invalidate();
                if (changed)
                {
                    EventHandler handler = SelectionChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
        }

        public string SelectedText
        {
            get
            {
                if (selected < 0 || selected >= items.Count) return "";
                return items[selected];
            }
        }

        public void SetItems(List<string> labels)
        {
            items.Clear();
            items.AddRange(labels);
            if (selected >= items.Count) selected = items.Count - 1;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            bool on = Enabled;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Color border = !on ? Theme.Border : (hover || opened || focused ? Theme.BorderHover : Theme.Border);
            Theme.DrawField(g, rect, Theme.Surface, border);

            float scale = DeviceDpi / 96f;
            int left = Dpi.Scale(this, 10);
            int right = Dpi.Scale(this, 34);
            int vertical = Dpi.Scale(this, 2);
            Rectangle textRect = new Rectangle(left, vertical, Math.Max(0, Width - right), Math.Max(0, Height - vertical * 2));
            TextRenderer.DrawText(g, SelectedText, Font, textRect, on ? Theme.Text : Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            float cx = Width - Dpi.Scale(this, 15f);
            float cy = Height / 2f;
            Color arrow = !on || (!hover && !opened && !focused) ? Theme.Muted : Theme.Text;
            using (Pen pen = new Pen(arrow, 1.6f * scale))
            {
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(cx - 4f * scale, cy - 2f * scale),
                    new PointF(cx, cy + 2f * scale),
                    new PointF(cx + 4f * scale, cy - 2f * scale)
                });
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

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (opened)
                {
                    // Повторный клик по полю закрывает список.
                    closeRequested = true;
                    suppressOpenUntil = 0;
                    drop.Close();
                    closeRequested = false;
                    return;
                }
                if (unchecked(Environment.TickCount - suppressOpenUntil) < 0) return;
                ShowDropDown();
            }
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (opened)
            {
                if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Down)
                {
                    drop.Close();
                    e.Handled = true;
                }
            }
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Down)
            {
                ShowDropDown();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        void DropClosed(object sender, ToolStripDropDownClosedEventArgs e)
        {
            if (IsDisposed) return;

            bool overControl = IsHandleCreated && ClientRectangle.Contains(PointToClient(MousePosition));
            bool mouseClick = Control.MouseButtons == MouseButtons.Left;
            opened = false;
            if (!closeRequested && overControl && mouseClick)
            {
                // Список закрылся от этого клика. Не открывать его повторно
                // в обработчике того же нажатия.
                suppressOpenUntil = Environment.TickCount + 300;
            }
            closeRequested = false;
            Invalidate();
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

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new ValueAccessibleObject(this, delegate { return SelectedText; }, null);
        }

        void ShowDropDown()
        {
            if (!Enabled || opened) return;
            drop.Items.Clear();

            int width = Width;
            for (int i = 0; i < items.Count; i++)
            {
                ToolStripMenuItem item = new ToolStripMenuItem(items[i]);
                item.Tag = i;
                item.Checked = i == selected;
                item.Click += delegate(object sender, EventArgs e)
                {
                    ToolStripMenuItem menuItem = (ToolStripMenuItem)sender;
                    SelectedIndex = (int)menuItem.Tag;
                };
                drop.Items.Add(item);
                width = Math.Max(width, item.GetPreferredSize(Size.Empty).Width + Dpi.Scale(this, 32));
            }

            drop.Padding = new Padding(Dpi.Scale(this, 4));
            drop.MinimumSize = new Size(width, 0);
            drop.Show(this, new Point(0, Height + Dpi.Scale(this, 4)));
            opened = true;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) drop.Dispose();
            base.Dispose(disposing);
        }
    }
}
