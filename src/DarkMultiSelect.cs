using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class DarkMultiSelect : Control
    {
        sealed class CheckListRenderer : DarkMenuRenderer
        {
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                // Флажки рисуются как изображения пунктов списка.
            }
        }

        readonly ContextMenuStrip drop = new ContextMenuStrip();
        readonly List<string> items = new List<string>();
        readonly List<bool> states = new List<bool>();
        Bitmap checkedImage;
        Bitmap uncheckedImage;
        int imageDpi;
        string summary = "";
        bool hover;
        bool opened;
        bool focused;
        bool closeRequested;
        // Один клик не должен одновременно закрывать и снова открывать список.
        int suppressOpenUntil;

        public event EventHandler SelectionChanged;

        public DarkMultiSelect()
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
            drop.Renderer = new CheckListRenderer();
            drop.ShowCheckMargin = true;
            drop.ShowImageMargin = true;
            drop.AutoClose = true;
            drop.Closing += DropClosing;
            drop.Closed += DropClosed;
        }

        public string Summary
        {
            get { return summary; }
        }

        public void SetItems(List<string> labels, List<bool> checkedStates)
        {
            if (opened) drop.Close();
            items.Clear();
            states.Clear();
            for (int i = 0; i < labels.Count; i++)
            {
                items.Add(labels[i] ?? "");
                states.Add(checkedStates != null && i < checkedStates.Count && checkedStates[i]);
            }
            UpdateSummary();
            Invalidate();
        }

        public List<bool> GetChecked()
        {
            return new List<bool>(states);
        }

        void UpdateSummary()
        {
            int count = 0;
            int first = -1;
            for (int i = 0; i < states.Count; i++)
            {
                if (!states[i]) continue;
                count++;
                if (first < 0) first = i;
            }

            if (count == 0)
            {
                summary = Loc.T("monitor.none");
            }
            else if (count == 1 && first >= 0)
            {
                summary = items[first];
            }
            else
            {
                summary = string.Format(Loc.T("monitor.selected"), count, items.Count);
            }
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
            TextRenderer.DrawText(g, summary, Font, textRect, on ? Theme.Text : Theme.Muted,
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
            if (!opened && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Down))
            {
                ShowDropDown();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        void DropClosing(object sender, ToolStripDropDownClosingEventArgs e)
        {
            // Переключение флажка не закрывает список.
            if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked)
            {
                e.Cancel = true;
            }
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
            if (!Enabled && opened) drop.Close();
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new ValueAccessibleObject(this, delegate { return summary; }, null);
        }

        void EnsureCheckImages()
        {
            if (checkedImage != null && imageDpi == DeviceDpi) return;
            if (checkedImage != null) checkedImage.Dispose();
            if (uncheckedImage != null) uncheckedImage.Dispose();
            imageDpi = DeviceDpi;
            int size = Math.Max(12, Dpi.Scale(this, 18));
            checkedImage = MakeCheckImage(size, true);
            uncheckedImage = MakeCheckImage(size, false);
        }

        static Bitmap MakeCheckImage(int size, bool isChecked)
        {
            Bitmap bitmap = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float scale = size / 18f;
                RectangleF box = new RectangleF(0.5f, 0.5f, size - 1f, size - 1f);
                Theme.FillRoundRect(g, box, 4.5f * scale,
                    isChecked ? Theme.Accent : Theme.Surface);
                Theme.StrokeRoundRect(g, box, 4f * scale,
                    isChecked ? Theme.Accent : Theme.BorderHover);
                if (!isChecked) return bitmap;

                using (Pen pen = new Pen(Theme.AccentText, 1.8f * scale))
                {
                    pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    float left = box.Left;
                    float top = box.Top;
                    PointF[] points = new PointF[]
                    {
                        new PointF(left + 4f * scale, top + 8f * scale),
                        new PointF(left + 6.7f * scale, top + 10.8f * scale),
                        new PointF(left + 12f * scale, top + 5f * scale)
                    };
                    g.DrawLines(pen, points);
                }
            }
            return bitmap;
        }

        void ShowDropDown()
        {
            if (!Enabled || opened) return;
            EnsureCheckImages();
            drop.Items.Clear();

            int width = Width;
            int maxWidth = Dpi.Scale(this, 620);
            for (int i = 0; i < items.Count; i++)
            {
                ToolStripMenuItem item = new ToolStripMenuItem(items[i]);
                item.Tag = i;
                item.Checked = states[i];
                item.Image = states[i] ? checkedImage : uncheckedImage;
                item.Click += ItemClick;
                drop.Items.Add(item);
                int preferred = item.GetPreferredSize(Size.Empty).Width + Dpi.Scale(this, 44);
                width = Math.Max(width, preferred);
            }
            if (width > maxWidth) width = maxWidth;

            drop.Padding = new Padding(Dpi.Scale(this, 4));
            drop.MinimumSize = new Size(width, 0);
            drop.MaximumSize = new Size(width, Dpi.Scale(this, 420));
            drop.Show(this, new Point(0, Height + Dpi.Scale(this, 4)));
            opened = true;
            Invalidate();
        }

        void ItemClick(object sender, EventArgs e)
        {
            ToolStripMenuItem item = sender as ToolStripMenuItem;
            if (item == null) return;
            int index = (int)item.Tag;
            if (index < 0 || index >= states.Count) return;
            states[index] = !states[index];
            item.Checked = states[index];
            item.Image = states[index] ? checkedImage : uncheckedImage;
            UpdateSummary();
            Invalidate();
            EventHandler handler = SelectionChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                drop.Dispose();
                if (checkedImage != null) checkedImage.Dispose();
                if (uncheckedImage != null) uncheckedImage.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
